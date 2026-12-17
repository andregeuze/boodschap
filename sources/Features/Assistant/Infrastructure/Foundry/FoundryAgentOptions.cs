namespace Boodschap.Features.Assistant.Infrastructure.Foundry;

public enum FoundryCredentialType
{
	DefaultAzureCredential,
	ClientSecretCredential
}

public sealed class FoundryAgentOptions
{
	public const string SectionName = "Foundry";

	public FoundryCredentialType CredentialType { get; init; } = FoundryCredentialType.DefaultAzureCredential;

	public string ProjectEndpoint { get; init; } = string.Empty;

	public string AgentName { get; init; } = string.Empty;

	public int TimeoutSeconds { get; init; } = 120;

	public bool IsValid()
	{
		return Uri.TryCreate(ProjectEndpoint, UriKind.Absolute, out var endpoint)
			&& endpoint.Scheme == Uri.UriSchemeHttps
			&& string.IsNullOrEmpty(endpoint.Query)
			&& string.IsNullOrEmpty(endpoint.Fragment)
			&& endpoint.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries) is ["api", "projects", not ""]
			&& !string.IsNullOrWhiteSpace(AgentName)
			&& Enum.IsDefined(CredentialType)
			&& TimeoutSeconds is >= 10 and <= 300;
	}

	public Uri GetResponsesUri() => new(
		$"{ProjectEndpoint.TrimEnd('/')}/agents/{Uri.EscapeDataString(AgentName)}/endpoint/protocols/openai/responses?api-version=v1",
		UriKind.Absolute);
}
