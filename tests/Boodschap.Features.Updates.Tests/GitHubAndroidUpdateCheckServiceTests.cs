using System.Net;
using System.Net.Http.Json;
using Boodschap.Features.Updates.Application.Contracts;
using Boodschap.Features.Updates.Domain;
using Boodschap.Features.Updates.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Boodschap.Features.Updates.Tests;

public sealed class GitHubAndroidUpdateCheckServiceTests
{
	private const string PackageId = "nl.andregeuze.boodschap";
	private const string AssetBase = "https://github.com/andregeuze/boodschap/releases/download/android-v1.2.3/";

	[Theory]
	[InlineData(1, UpdateAvailability.UpdateAvailable)]
	[InlineData(1002002, UpdateAvailability.UpdateAvailable)]
	[InlineData(1002003, UpdateAvailability.UpToDate)]
	[InlineData(1002004, UpdateAvailability.UpToDate)]
	[InlineData(1009000, UpdateAvailability.UpToDate)]
	public async Task CheckAsync_ComparesNumericInstalledCodeWithoutOfferingDowngrades(long installedCode, UpdateAvailability expected)
	{
		var handler = new ReleaseHandler();
		var result = await CreateService(handler).CheckAsync(new AndroidAppVersion(PackageId, "display-name-is-not-used", installedCode));

		Assert.Equal(expected, result.Availability);
		Assert.Equal(1002003, result.Release?.VersionCode);
		Assert.Equal(new Uri(AssetBase + "boodschap.apk"), result.Release?.ApkUrl);
	}

	[Fact]
	public async Task CheckAsync_DevPackageNeverRequestsOrOffersARelease()
	{
		var handler = new ReleaseHandler();
		var result = await CreateService(handler).CheckAsync(new AndroidAppVersion(PackageId + ".debug", "1.0", 1));

		Assert.Equal(UpdateAvailability.Unavailable, result.Availability);
		Assert.Null(result.Release);
		Assert.Equal(0, handler.RequestCount);
	}

	[Theory]
	[InlineData("prerelease")]
	[InlineData("draft")]
	[InlineData("missing-apk")]
	[InlineData("foreign-asset")]
	[InlineData("invalid-tag")]
	[InlineData("leading-zero")]
	[InlineData("version-overflow")]
	[InlineData("wrong-package")]
	[InlineData("wrong-code")]
	[InlineData("wrong-name")]
	[InlineData("wrong-schema")]
	[InlineData("foreign-apk")]
	[InlineData("bad-hash")]
	[InlineData("malformed-json")]
	[InlineData("not-found")]
	[InlineData("rate-limit")]
	[InlineData("manifest-unavailable")]
	public async Task CheckAsync_InvalidOrUnavailableReleaseNeverAppearsAsUpToDate(string fault)
	{
		var result = await CreateService(new ReleaseHandler(fault)).CheckAsync(new AndroidAppVersion(PackageId, "1.0", 1));

		Assert.Equal(UpdateAvailability.Unavailable, result.Availability);
		Assert.Null(result.Release);
	}

	[Fact]
	public async Task CheckAsync_CachesValidManifestButRecomparesInstalledCode()
	{
		var handler = new ReleaseHandler();
		var service = CreateService(handler);

		var old = await service.CheckAsync(new AndroidAppVersion(PackageId, "1.0", 1));
		var current = await service.CheckAsync(new AndroidAppVersion(PackageId, "1.2.3", 1002003));

		Assert.Equal(UpdateAvailability.UpdateAvailable, old.Availability);
		Assert.Equal(UpdateAvailability.UpToDate, current.Availability);
		Assert.Equal(2, handler.RequestCount);
	}

	[Fact]
	public async Task CheckAsync_DoesNotCacheAFailedCheck()
	{
		var handler = new ReleaseHandler("rate-limit");
		var service = CreateService(handler);
		var installed = new AndroidAppVersion(PackageId, "1.0", 1);
		await service.CheckAsync(installed);
		handler.Fault = null;

		var result = await service.CheckAsync(installed);

		Assert.Equal(UpdateAvailability.UpdateAvailable, result.Availability);
		Assert.Equal(3, handler.RequestCount);
	}

	[Fact]
	public async Task CheckAsync_PropagatesCallerCancellation()
	{
		var handler = new ReleaseHandler();
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
			CreateService(handler).CheckAsync(new AndroidAppVersion(PackageId, "1.0", 1), cancellation.Token));
	}

	private static GitHubAndroidUpdateCheckService CreateService(ReleaseHandler handler) =>
		new(new ClientFactory(handler), Options.Create(new UpdateFeatureOptions()), NullLogger<GitHubAndroidUpdateCheckService>.Instance);

	private sealed class ClientFactory(HttpMessageHandler handler) : IHttpClientFactory
	{
		public HttpClient CreateClient(string name) =>
			new(handler, disposeHandler: false) { BaseAddress = new Uri("https://api.github.com/") };
	}

	private sealed class ReleaseHandler(string? fault = null) : HttpMessageHandler
	{
		public int RequestCount { get; private set; }
		public string? Fault { get; set; } = fault;

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			RequestCount++;
			cancellationToken.ThrowIfCancellationRequested();
			if (Fault is "not-found" or "rate-limit")
			{
				return Task.FromResult(new HttpResponseMessage(Fault == "not-found" ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden));
			}

			if (request.RequestUri?.AbsolutePath.EndsWith("/releases/latest") == true)
			{
				var assets = new List<object>
				{
					new { name = "android-update.json", browser_download_url = AssetBase + "android-update.json" }
				};
				if (Fault != "missing-apk")
				{
					assets.Add(new { name = "boodschap.apk", browser_download_url = Fault == "foreign-asset" ? "https://example.com/boodschap.apk" : AssetBase + "boodschap.apk" });
				}

				return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
				{
					Content = JsonContent.Create(new
					{
						tag_name = Fault switch
						{
							"invalid-tag" => "v1.2.3",
							"leading-zero" => "android-v01.2.3",
							"version-overflow" => "android-v9999.2.3",
							_ => "android-v1.2.3"
						},
						prerelease = Fault == "prerelease",
						draft = Fault == "draft",
						assets
					})
				});
			}

			Assert.Equal(new Uri(AssetBase + "android-update.json"), request.RequestUri);
			if (Fault == "manifest-unavailable")
			{
				return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
			}

			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
			{
				Content = Fault == "malformed-json" ? new StringContent("{broken") : JsonContent.Create(new
				{
					schemaVersion = Fault == "wrong-schema" ? 2 : 1,
					packageId = Fault == "wrong-package" ? PackageId + ".debug" : PackageId,
					versionCode = Fault == "wrong-code" ? 1002004 : 1002003,
					versionName = Fault == "wrong-name" ? "1.2.4" : "1.2.3",
					apkUrl = Fault == "foreign-apk" ? "https://example.com/boodschap.apk" : AssetBase + "boodschap.apk",
					sha256 = Fault == "bad-hash" ? "bad" : new string('a', 64)
				})
			});
		}
	}
}
