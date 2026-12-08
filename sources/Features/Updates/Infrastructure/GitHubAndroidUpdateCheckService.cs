using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Boodschap.Features.Updates.Application.Contracts;
using Boodschap.Features.Updates.Domain;
using Microsoft.Extensions.Options;

namespace Boodschap.Features.Updates.Infrastructure;

public sealed partial class GitHubAndroidUpdateCheckService(
	IHttpClientFactory httpClientFactory,
	IOptions<UpdateFeatureOptions> options,
	ILogger<GitHubAndroidUpdateCheckService> logger) : IAndroidUpdateCheckService
{
	private readonly SemaphoreSlim checkLock = new(1, 1);
	private AndroidReleaseManifest? cachedRelease;
	private DateTimeOffset cachedAt;

	public async Task<AndroidUpdateCheckResult> CheckAsync(AndroidAppVersion installed, CancellationToken cancellationToken = default)
	{
		// Dev and Release have different package IDs and must never update over one another.
		if (installed.PackageId != "nl.andregeuze.boodschap")
		{
			logger.LogDebug("APK updates are disabled for package {PackageId}.", installed.PackageId);
			return new AndroidUpdateCheckResult(UpdateAvailability.Unavailable);
		}

		await checkLock.WaitAsync(cancellationToken);
		try
		{
			var duration = TimeSpan.FromMinutes(Math.Max(1, options.Value.CacheDurationMinutes));
			if (cachedRelease is null || DateTimeOffset.UtcNow - cachedAt >= duration)
			{
				cachedRelease = await FetchReleaseAsync(cancellationToken);
				if (cachedRelease is not null)
				{
					cachedAt = DateTimeOffset.UtcNow;
				}
			}

			return cachedRelease is null
				? new AndroidUpdateCheckResult(UpdateAvailability.Unavailable)
				: new AndroidUpdateCheckResult(
					cachedRelease.VersionCode > installed.VersionCode ? UpdateAvailability.UpdateAvailable : UpdateAvailability.UpToDate,
					cachedRelease);
		}
		finally
		{
			checkLock.Release();
		}
	}

	private async Task<AndroidReleaseManifest?> FetchReleaseAsync(CancellationToken cancellationToken)
	{
		try
		{
			var owner = Uri.EscapeDataString(options.Value.Owner);
			var repository = Uri.EscapeDataString(options.Value.Repository);
			var client = httpClientFactory.CreateClient(UpdatesModule.HttpClientName);
			using var response = await client.GetAsync($"repos/{owner}/{repository}/releases/latest", cancellationToken);
			if (response.StatusCode == HttpStatusCode.NotFound)
			{
				logger.LogInformation("No published stable Android release is available.");
				return null;
			}

			response.EnsureSuccessStatusCode();
			var release = await response.Content.ReadFromJsonAsync(AndroidUpdateJsonContext.Default.GitHubRelease, cancellationToken);
			if (release is null || release.Draft || release.Prerelease ||
				!TryGetVersionCode(release.TagName, out var versionCode))
			{
				throw new JsonException("The latest release is not a stable Android release.");
			}

			var baseUrl = $"https://github.com/{owner}/{repository}/releases/download/{release.TagName}/";
			var manifestUrl = new Uri(baseUrl + "android-update.json");
			var apkUrl = new Uri(baseUrl + "boodschap.apk");
			if (release.Assets is null ||
				!release.Assets.Any(asset => asset is { Name: "android-update.json" } && asset.BrowserDownloadUrl == manifestUrl.AbsoluteUri) ||
				!release.Assets.Any(asset => asset is { Name: "boodschap.apk" } && asset.BrowserDownloadUrl == apkUrl.AbsoluteUri))
			{
				throw new JsonException("The Android release is missing its expected APK or manifest asset.");
			}

			using var manifestResponse = await client.GetAsync(manifestUrl, cancellationToken);
			manifestResponse.EnsureSuccessStatusCode();
			var manifest = await manifestResponse.Content.ReadFromJsonAsync(AndroidUpdateJsonContext.Default.AndroidReleaseManifest, cancellationToken);
			if (manifest is null || manifest.SchemaVersion != 1 ||
				manifest.PackageId != "nl.andregeuze.boodschap" ||
				manifest.VersionCode != versionCode ||
				manifest.VersionName != release.TagName["android-v".Length..] ||
				manifest.ApkUrl != apkUrl ||
				manifest.Sha256 is not { Length: 64 } || !manifest.Sha256.All(char.IsAsciiHexDigit))
			{
				throw new JsonException("The Android update manifest is invalid or does not match its release.");
			}

			return manifest;
		}
		catch (Exception exception) when (exception is HttpRequestException or JsonException or NotSupportedException)
		{
			logger.LogWarning(exception, "Checking the Android APK release failed.");
			return null;
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			logger.LogWarning(exception, "Checking the Android APK release timed out.");
			return null;
		}
	}

	private static bool TryGetVersionCode([NotNullWhen(true)] string? tag, out long code)
	{
		code = 0;
		if (tag is null || !tag.StartsWith("android-v", StringComparison.Ordinal))
		{
			return false;
		}

		var parts = tag["android-v".Length..].Split('.');
		if (parts.Length != 3)
		{
			return false;
		}

		int[] numbers = new int[3];
		for (var i = 0; i < parts.Length; i++)
		{
			if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]) ||
				parts[i] != numbers[i].ToString(CultureInfo.InvariantCulture))
			{
				return false;
			}
		}

		if (numbers[0] > 2099 || numbers[1] > 999 || numbers[2] > 999)
		{
			return false;
		}

		code = numbers[0] * 1000000L + numbers[1] * 1000L + numbers[2];
		return code > 1 && code <= 2100000000;
	}

	private sealed record GitHubRelease(
		[property: JsonPropertyName("tag_name")] string? TagName,
		bool Draft,
		bool Prerelease,
		GitHubAsset[]? Assets);

	private sealed record GitHubAsset(
		string Name,
		[property: JsonPropertyName("browser_download_url")] string BrowserDownloadUrl);

	[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
	[JsonSerializable(typeof(GitHubRelease))]
	[JsonSerializable(typeof(AndroidReleaseManifest))]
	private sealed partial class AndroidUpdateJsonContext : JsonSerializerContext;
}
