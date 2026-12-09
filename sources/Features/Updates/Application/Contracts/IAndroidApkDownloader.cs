namespace Boodschap.Features.Updates.Application.Contracts;

public interface IAndroidApkDownloader
{
	Task<string> DownloadAsync(AndroidReleaseManifest release, string directory, CancellationToken cancellationToken = default);
}
