using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;

namespace Boodschap.Features.Assistant.Infrastructure.Foundry;

internal static class FoundryCredentialFactory
{
	public static bool IsConfigured(FoundryCredentialType credentialType, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(configuration);

		return credentialType switch
		{
			FoundryCredentialType.DefaultAzureCredential => true,
			FoundryCredentialType.ClientSecretCredential =>
				!string.IsNullOrWhiteSpace(configuration["AZURE_TENANT_ID"])
				&& !string.IsNullOrWhiteSpace(configuration["AZURE_CLIENT_ID"])
				&& !string.IsNullOrWhiteSpace(configuration["AZURE_CLIENT_SECRET"]),
			_ => false
		};
	}

	public static TokenCredential Create(FoundryCredentialType credentialType, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(configuration);

		return credentialType switch
		{
			FoundryCredentialType.DefaultAzureCredential => new DefaultAzureCredential(),
			FoundryCredentialType.ClientSecretCredential => new ClientSecretCredential(
				GetRequiredValue(configuration, "AZURE_TENANT_ID"),
				GetRequiredValue(configuration, "AZURE_CLIENT_ID"),
				GetRequiredValue(configuration, "AZURE_CLIENT_SECRET")),
			_ => throw new ArgumentOutOfRangeException(
				nameof(credentialType),
				credentialType,
				"Unsupported Foundry credential type.")
		};
	}

	private static string GetRequiredValue(IConfiguration configuration, string key)
	{
		var value = configuration[key];
		return !string.IsNullOrWhiteSpace(value)
			? value
			: throw new InvalidOperationException(
				$"Foundry ClientSecretCredential requires the {key} environment variable.");
	}
}
