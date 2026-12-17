using Azure.Core;
using Azure.Identity;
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
			.Validate(options => options.IsValid(), "Foundry project endpoint, agent name, or timeout is invalid.")
			.ValidateOnStart();

		services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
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
