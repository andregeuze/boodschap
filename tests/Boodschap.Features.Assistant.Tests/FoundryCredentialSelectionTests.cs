using Azure.Core;
using Azure.Identity;
using Boodschap.Features.Assistant;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Boodschap.Features.Assistant.Tests;

public sealed class FoundryCredentialSelectionTests
{
	[Fact]
	public void AddAssistantFeature_UsesDefaultAzureCredentialWhenCredentialTypeIsNotConfigured()
	{
		using var serviceProvider = CreateServiceProvider(CreateConfiguration());

		Assert.IsType<DefaultAzureCredential>(serviceProvider.GetRequiredService<TokenCredential>());
	}

	[Fact]
	public void AddAssistantFeature_UsesClientSecretCredentialWhenConfigured()
	{
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["Foundry:CredentialType"] = "ClientSecretCredential",
			["AZURE_TENANT_ID"] = "11111111-1111-1111-1111-111111111111",
			["AZURE_CLIENT_ID"] = "22222222-2222-2222-2222-222222222222",
			["AZURE_CLIENT_SECRET"] = "test-secret"
		});
		using var serviceProvider = CreateServiceProvider(configuration);

		Assert.IsType<ClientSecretCredential>(serviceProvider.GetRequiredService<TokenCredential>());
	}

	[Fact]
	public void AddAssistantFeature_RejectsClientSecretCredentialWhenEnvironmentVariablesAreMissing()
	{
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["Foundry:CredentialType"] = "ClientSecretCredential"
		});
		using var serviceProvider = CreateServiceProvider(configuration);

		var exception = Assert.Throws<OptionsValidationException>(
			() => serviceProvider.GetRequiredService<TokenCredential>());

		Assert.Contains("AZURE_TENANT_ID, AZURE_CLIENT_ID, and AZURE_CLIENT_SECRET", exception.Message);
	}

	private static ServiceProvider CreateServiceProvider(IConfiguration configuration)
	{
		var services = new ServiceCollection();
		services.AddSingleton(configuration);
		services.AddAssistantFeature(configuration);
		return services.BuildServiceProvider();
	}

	private static IConfiguration CreateConfiguration(Dictionary<string, string?>? overrides = null)
	{
		var settings = new Dictionary<string, string?>
		{
			["Foundry:ProjectEndpoint"] = "https://example.services.ai.azure.com/api/projects/test-project",
			["Foundry:AgentName"] = "test-agent",
			["Foundry:ModelDeploymentName"] = "gpt-4.1-mini"
		};
		if (overrides is not null)
		{
			foreach (var setting in overrides)
			{
				settings[setting.Key] = setting.Value;
			}
		}

		return new ConfigurationBuilder()
			.AddInMemoryCollection(settings)
			.Build();
	}
}
