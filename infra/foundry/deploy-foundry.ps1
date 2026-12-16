#Requires -Version 5.1
<#
.SYNOPSIS
Provisions the Boodschap Azure AI Foundry account and project, then deploys all configured prompt agents.
.DESCRIPTION
After provisioning, deploys each JSON agent definition in the adjacent agent directory without running smoke tests.
.EXAMPLE
.\infra\foundry\deploy-foundry.ps1
.EXAMPLE
.\infra\foundry\deploy-foundry.ps1 -Preview
#>
[CmdletBinding()]
param(
    [string]$TenantId = '7eef90bf-9b5f-44df-b8fb-f797353f4ff1',
    [string]$SubscriptionId = 'a1534e5f-a909-4294-8606-eb8c96174a87',
    [string]$ProjectDir = 'D:\boodschap-foundry',
    [string]$EnvName = 'boodschap-foundry',
    [string]$Location = 'swedencentral',
    [switch]$Preview
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$deploymentConfigPath = Join-Path $PSScriptRoot 'deployments.json'
$deploymentConfigText = [IO.File]::ReadAllText($deploymentConfigPath, [Text.Encoding]::UTF8)
try {
    $deploymentConfigEnvelope = ConvertFrom-Json -InputObject ('{"value":' + $deploymentConfigText + '}') -ErrorAction Stop
} catch {
    throw "Deployment configuration file '$deploymentConfigPath' is not valid JSON: $($_.Exception.Message)"
}
$deploymentConfig = $deploymentConfigEnvelope.value
if ($deploymentConfig -isnot [System.Array] -or $deploymentConfig.Count -eq 0) {
    throw "Deployment configuration file '$deploymentConfigPath' must contain a non-empty JSON array."
}
$DeploymentsJson = ConvertTo-Json -InputObject $deploymentConfig -Depth 20 -Compress

$agentDirectoryPath = Join-Path $PSScriptRoot 'agent'
$agentDeploymentScriptPath = Join-Path $agentDirectoryPath 'New-BoodschapAgent.ps1'
if (-not (Test-Path -LiteralPath $agentDeploymentScriptPath -PathType Leaf)) {
    throw "Agent deployment script '$agentDeploymentScriptPath' was not found."
}
$agentConfigFiles = @(Get-ChildItem -LiteralPath $agentDirectoryPath -File -Filter '*.json' | Sort-Object -Property Name)
if ($agentConfigFiles.Count -eq 0) {
    throw "No agent JSON configuration files were found in '$agentDirectoryPath'."
}

function Assert-LastExitCode([string]$Step) {
    if ($LASTEXITCODE -ne 0) {
        throw "$Step failed with exit code $LASTEXITCODE."
    }
}

# Status probes write to stderr when not signed in; they must not stop the script.
$azTenantId = & { $ErrorActionPreference = 'Continue'; az account show --query tenantId --output tsv 2>$null }
if ($LASTEXITCODE -ne 0 -or $azTenantId -ne $TenantId) {
    az login --tenant $TenantId
    Assert-LastExitCode 'az login'
}

az account set --subscription $SubscriptionId
Assert-LastExitCode 'az account set'

& { $ErrorActionPreference = 'Continue'; azd auth login --check-status *> $null }
if ($LASTEXITCODE -ne 0) {
    azd auth login --tenant-id $TenantId --use-device-code
    Assert-LastExitCode 'azd auth login'
}

New-Item -ItemType Directory -Force -Path $ProjectDir | Out-Null
Push-Location -Path $ProjectDir
try {
    if (-not (Test-Path -Path 'azure.yaml' -PathType Leaf)) {
        azd init --template https://github.com/Azure-Samples/azd-ai-starter-basic --environment $EnvName --no-prompt .
        Assert-LastExitCode 'azd init'
    }

    & { $ErrorActionPreference = 'Continue'; azd env select $EnvName *> $null }
    if ($LASTEXITCODE -ne 0) {
        azd env new $EnvName --no-prompt
        Assert-LastExitCode 'azd env new'
    }

    azd config set defaults.location $Location
    Assert-LastExitCode 'azd config set defaults.location'

    $settings = [ordered]@{
        AZURE_SUBSCRIPTION_ID         = $SubscriptionId
        AZURE_LOCATION                = $Location
        AZURE_AI_DEPLOYMENTS_LOCATION = $Location
        AI_PROJECT_DEPLOYMENTS        = $DeploymentsJson
        ENABLE_HOSTED_AGENTS          = 'false'
        ENABLE_CAPABILITY_HOST        = 'false'
    }
    # Values go through a dotenv file: Windows PowerShell 5.1 strips embedded double quotes from native arguments.
    $envFile = [IO.Path]::GetTempFileName()
    try {
        $lines = foreach ($entry in $settings.GetEnumerator()) {
            $escaped = [string]$entry.Value -replace '\\', '\\' -replace '"', '\"'
            "$($entry.Key)=`"$escaped`""
        }
        [IO.File]::WriteAllText($envFile, (($lines -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))
        azd env set --file $envFile
        Assert-LastExitCode 'azd env set --file'
    }
    finally {
        Remove-Item -LiteralPath $envFile -Force -ErrorAction SilentlyContinue
    }

    $storedDeployments = azd env get-value AI_PROJECT_DEPLOYMENTS
    Assert-LastExitCode 'azd env get-value AI_PROJECT_DEPLOYMENTS'
    if ($storedDeployments -ne $DeploymentsJson) {
        throw 'AI_PROJECT_DEPLOYMENTS was stored differently than passed; check the JSON quoting.'
    }

    if ($Preview) {
        azd provision --preview
        Assert-LastExitCode 'azd provision --preview'
    } else {
        azd provision
        Assert-LastExitCode 'azd provision'

        $endpoint = azd env get-value AZURE_AI_PROJECT_ENDPOINT
        Assert-LastExitCode 'azd env get-value AZURE_AI_PROJECT_ENDPOINT'
        if ([string]::IsNullOrWhiteSpace([string]$endpoint)) {
            throw 'AZURE_AI_PROJECT_ENDPOINT was empty after provisioning.'
        }
        Write-Host "AZURE_AI_PROJECT_ENDPOINT=$endpoint"

        foreach ($agentConfigFile in $agentConfigFiles) {
            Write-Host "Deploying Foundry agent from '$($agentConfigFile.Name)'..."
            & $agentDeploymentScriptPath `
                -AgentConfigPath $agentConfigFile.FullName `
                -ProjectEndpoint $endpoint `
                -TenantId $TenantId `
                -SkipSmokeTest
        }
    }
}
finally {
    Pop-Location
}
