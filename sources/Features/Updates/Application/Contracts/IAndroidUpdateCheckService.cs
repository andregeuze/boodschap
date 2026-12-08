using Boodschap.Features.Updates.Domain;

namespace Boodschap.Features.Updates.Application.Contracts;

public interface IAndroidUpdateCheckService
{
	Task<AndroidUpdateCheckResult> CheckAsync(AndroidAppVersion installed, CancellationToken cancellationToken = default);
}

public sealed record AndroidAppVersion(string PackageId, string VersionName, long VersionCode);

public sealed record AndroidReleaseManifest(
	int SchemaVersion,
	string PackageId,
	string VersionName,
	long VersionCode,
	Uri ApkUrl,
	string Sha256);

public sealed record AndroidUpdateCheckResult(UpdateAvailability Availability, AndroidReleaseManifest? Release = null);
