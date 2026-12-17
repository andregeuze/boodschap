using Azure.Core;
using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Features.Assistant.Application.Services;
using Boodschap.Features.Assistant.Infrastructure.Foundry;
using Microsoft.Extensions.Options;

namespace Boodschap.Features.Assistant;

public static class AssistantModule
{
	public static IServiceCollection AddAssistantFeature(this IServiceCollection services, IConfiguration configuration)
	{
		services.AddOptions<FoundryAgentOptions>()
			.Bind(configuration.GetSection(FoundryAgentOptions.SectionName))
			.Validate(options => options.IsValid(), "Foundry project endpoint, agent name, credential type, or timeout is invalid.")
			.Validate(
				options => FoundryCredentialFactory.IsConfigured(options.CredentialType, configuration),
				"Foundry ClientSecretCredential requires AZURE_TENANT_ID, AZURE_CLIENT_ID, and AZURE_CLIENT_SECRET.")
			.ValidateOnStart();

		services.AddSingleton<TokenCredential>(serviceProvider =>
		{
			var options = serviceProvider.GetRequiredService<IOptions<FoundryAgentOptions>>().Value;
			var config = serviceProvider.GetRequiredService<IConfiguration>();
			return FoundryCredentialFactory.Create(options.CredentialType, config);
		});
		services.AddSingleton<IFoundryAccessTokenProvider, AzureFoundryAccessTokenProvider>();

		services.AddHttpClient<IFoundryAgentClient, FoundryAgentClient>((serviceProvider, client) =>
		{
			var options = serviceProvider.GetRequiredService<IOptions<FoundryAgentOptions>>().Value;
			client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
		});
		services.AddScoped<IAssistantChatService, AssistantChatService>();
		return services;
	}
}
