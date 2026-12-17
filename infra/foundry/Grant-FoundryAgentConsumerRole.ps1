#Requires -Version 5.1
<#
.SYNOPSIS
Grants a service principal permission to invoke agents in a Foundry project.
.DESCRIPTION
Uses the current Azure CLI sign-in to grant the least-privilege Foundry Agent Consumer role
to the service principal identified by ClientId. ClientId is resolved to the service
principal object ID; this script does not use or require the application's client secret.
.PARAMETER ClientId
Application (client) ID configured as AZURE_CLIENT_ID for the running host.
.PARAMETER ProjectResourceId
Azure resource ID of the Foundry project.
.EXAMPLE
.\Grant-FoundryAgentConsumerRole.ps1 `
    -ClientId '00000000-0000-0000-0000-000000000000' `
    -ProjectResourceId '/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/example-rg/providers/Microsoft.CognitiveServices/accounts/example-account/projects/example-project'
.EXAMPLE
.\Grant-FoundryAgentConsumerRole.ps1 -ClientId '00000000-0000-0000-0000-000000000000' -ProjectResourceId '/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/example-rg/providers/Microsoft.CognitiveServices/accounts/example-account/projects/example-project' -WhatIf
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory = $true)]
    [Guid]$ClientId,

    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$ProjectResourceId
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$ProjectResourceId = $ProjectResourceId.Trim().TrimEnd('/')
$projectScopePattern = '(?i)^/subscriptions/(?<SubscriptionId>[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12})/resourceGroups/[^/]+/providers/Microsoft\.CognitiveServices/accounts/[^/]+/projects/[^/]+$'
if ($ProjectResourceId -notmatch $projectScopePattern) {
    throw 'ProjectResourceId must be a Foundry project ARM resource ID ending in /providers/Microsoft.CognitiveServices/accounts/<account>/projects/<project>.'
}
$subscriptionId = $Matches.SubscriptionId

if ($ClientId -eq [Guid]::Empty) {
    throw 'ClientId must be a non-empty application (client) ID.'
}
if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    throw 'Azure CLI (az) was not found. Install Azure CLI and sign in before running this script.'
}

$accountOutput = & az account show --output json 2>&1
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace(($accountOutput -join "`n"))) {
    throw 'Azure CLI is not signed in. Run az login, select the project subscription, and retry.'
}
$account = ConvertFrom-Json -InputObject ($accountOutput -join "`n")
if ([string]$account.id -ine $subscriptionId) {
    throw "Azure CLI is using subscription '$($account.id)', but ProjectResourceId belongs to '$subscriptionId'. Run az account set --subscription '$subscriptionId' and retry."
}

$servicePrincipalOutput = & az ad sp show --id $ClientId.ToString() --output json 2>&1
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace(($servicePrincipalOutput -join "`n"))) {
    throw "Could not resolve client ID '$ClientId' to a service principal in the signed-in tenant. Verify the tenant and directory read permissions."
}
$servicePrincipal = ConvertFrom-Json -InputObject ($servicePrincipalOutput -join "`n")
$servicePrincipalObjectId = [Guid]::Empty
if (-not [Guid]::TryParse([string]$servicePrincipal.id, [ref]$servicePrincipalObjectId)) {
    throw "Azure CLI returned an invalid service principal object ID for client ID '$ClientId'."
}

$roleName = 'Foundry Agent Consumer'
$assignmentOutput = & az role assignment list `
    --assignee-object-id $servicePrincipalObjectId.ToString() `
    --scope $ProjectResourceId `
    --output json 2>&1
if ($LASTEXITCODE -ne 0) {
    throw "Could not check role assignments at '$ProjectResourceId'. Verify you can read access control for this project."
}
$assignments = @()
if (-not [string]::IsNullOrWhiteSpace(($assignmentOutput -join "`n"))) {
    $assignments = @(ConvertFrom-Json -InputObject ($assignmentOutput -join "`n"))
}
$alreadyAssigned = @($assignments | Where-Object {
    $_.roleDefinitionName -eq $roleName -and ([string]$_.scope).TrimEnd('/') -ieq $ProjectResourceId
}).Count -gt 0
if ($alreadyAssigned) {
    Write-Host "The '$roleName' role is already assigned to client ID '$ClientId' at this project scope."
    return
}

$target = "service principal '$ClientId' at '$ProjectResourceId'"
if (-not $PSCmdlet.ShouldProcess($target, "Assign the '$roleName' role")) {
    return
}

$createOutput = & az role assignment create `
    --assignee-object-id $servicePrincipalObjectId.ToString() `
    --assignee-principal-type ServicePrincipal `
    --role $roleName `
    --scope $ProjectResourceId `
    --output json 2>&1
if ($LASTEXITCODE -ne 0) {
    throw "Failed to assign '$roleName' at '$ProjectResourceId'. Ensure your signed-in account can create role assignments at this scope. Azure CLI: $($createOutput -join ' ')"
}

Write-Host "Assigned '$roleName' to client ID '$ClientId' (service principal object ID '$servicePrincipalObjectId') at '$ProjectResourceId'."
