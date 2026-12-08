using Boodschap.Features.Authentication.Application;
using System.Net;
using System.Net.Http.Headers;

namespace Boodschap.Mobile;

public sealed class AuthenticatedHttpMessageHandler(
	IRemoteAuthenticationClient authenticationClient,
	MobileSessionState sessionState) : DelegatingHandler
{
	internal static readonly HttpRequestOptionsKey<Func<Task<Stream>>> ReopenContentStream = new(nameof(ReopenContentStream));

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var accessToken = await authenticationClient.GetAccessTokenAsync(cancellationToken);
		if (!string.IsNullOrWhiteSpace(accessToken))
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
		}

		var response = await base.SendAsync(request, cancellationToken);
		if (response.StatusCode != HttpStatusCode.Unauthorized)
		{
			return response;
		}

		if (!await authenticationClient.RefreshAsync(cancellationToken))
		{
			await sessionState.SetAnonymousAsync();
			return response;
		}

		response.Dispose();
		accessToken = await authenticationClient.GetAccessTokenAsync(cancellationToken);
		request.Options.TryGetValue(ReopenContentStream, out var reopenContent);
		using var retryRequest = await CloneAsync(request, cancellationToken, reopenContent);
		retryRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
		return await base.SendAsync(retryRequest, cancellationToken);
	}

	private static async Task<HttpRequestMessage> CloneAsync(
		HttpRequestMessage request, CancellationToken cancellationToken, Func<Task<Stream>>? reopenContent = null)
	{
		var clone = new HttpRequestMessage(request.Method, request.RequestUri)
		{
			Version = request.Version,
			VersionPolicy = request.VersionPolicy
		};

		foreach (var header in request.Headers)
		{
			clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
		}

		if (request.Content is not null)
		{
			HttpContent content = reopenContent is null
				? new ByteArrayContent(await request.Content.ReadAsByteArrayAsync(cancellationToken))
				: new StreamContent(await reopenContent());
			foreach (var header in request.Content.Headers)
			{
				content.Headers.TryAddWithoutValidation(header.Key, header.Value);
			}
			clone.Content = content;
		}

		return clone;
	}
}