using Azure.Core;
using Azure.Identity;
using Boodschap.Features.Assistant;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Boodschap.Features.Assistant.Tests;

public sealed class FoundryCredentialSelectionTests
{
	[Theory]
	[InlineData(null)]
	[InlineData("ClientSecretCredential")]
	public void AddAssistantFeature_UsesDefaultAzureCredentialRegardlessOfLegacySetting(string? legacyCredentialType)
	{
		var settings = new Dictionary<string, string?>
		{
			["Foundry:ProjectEndpoint"] = "https://example.services.ai.azure.com/api/projects/test-project",
			["Foundry:AgentName"] = "test-agent"
		};
		if (legacyCredentialType is not null)
		{
			settings["Foundry:CredentialType"] = legacyCredentialType;
		}
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(settings)
			.Build();
		var services = new ServiceCollection();
		services.AddSingleton(configuration);
		services.AddAssistantFeature(configuration);
		using var serviceProvider = services.BuildServiceProvider();

		Assert.IsType<DefaultAzureCredential>(serviceProvider.GetRequiredService<TokenCredential>());
	}
}
