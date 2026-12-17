using Azure.Core;
using Azure.Identity;
using Boodschap.Features.Assistant.Application.Contracts;

namespace Boodschap.Features.Assistant.Infrastructure.Foundry;

internal sealed class AzureFoundryAccessTokenProvider(TokenCredential credential) : IFoundryAccessTokenProvider
{
	private static readonly TokenRequestContext TokenRequest = new(["https://ai.azure.com/.default"]);

	public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
	{
		try
		{
			return (await credential.GetTokenAsync(TokenRequest, cancellationToken)).Token;
		}
		catch (AuthenticationFailedException exception)
		{
			throw new HttpRequestException("The Azure AI access token could not be acquired.", exception);
		}
	}
}
