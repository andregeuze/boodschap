namespace Boodschap.Features.Assistant.Application.Contracts;

public interface IFoundryAccessTokenProvider
{
	Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);
}
