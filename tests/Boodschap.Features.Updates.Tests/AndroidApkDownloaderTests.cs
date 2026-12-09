using System.Net;
using System.Security.Cryptography;
using Boodschap.Features.Updates.Application.Contracts;
using Boodschap.Features.Updates.Infrastructure;

namespace Boodschap.Features.Updates.Tests;

public sealed class AndroidApkDownloaderTests : IDisposable
{
	private readonly string directory = Path.Combine(Path.GetTempPath(), $"boodschap-update-test-{Guid.NewGuid():N}");

	[Fact]
	public async Task DownloadAsync_SavesVerifiedApk()
	{
		byte[] bytes = [1, 2, 3, 4];
		var service = CreateDownloader(new ByteArrayContent(bytes));

		var path = await service.DownloadAsync(Release(bytes), directory);

		Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
		Assert.Single(Directory.GetFiles(directory));
	}

	[Fact]
	public async Task DownloadAsync_RejectsWrongChecksumWithoutReplacingExistingApk()
	{
		Directory.CreateDirectory(directory);
		var existing = Path.Combine(directory, "boodschap-update.apk");
		await File.WriteAllTextAsync(existing, "previous");
		var service = CreateDownloader(new ByteArrayContent([1, 2, 3]));

		await Assert.ThrowsAsync<InvalidDataException>(() => service.DownloadAsync(Release([4, 5, 6]), directory));

		Assert.Equal("previous", await File.ReadAllTextAsync(existing));
		Assert.Single(Directory.GetFiles(directory));
	}

	[Fact]
	public async Task DownloadAsync_RejectsOversizedAndEmptyResponses()
	{
		var oversized = new ByteArrayContent([1]);
		oversized.Headers.ContentLength = AndroidApkDownloader.MaximumApkBytes + 1;
		await Assert.ThrowsAsync<InvalidDataException>(() => CreateDownloader(oversized).DownloadAsync(Release([1]), directory));
		await Assert.ThrowsAsync<InvalidDataException>(() => CreateDownloader(new ByteArrayContent([])).DownloadAsync(Release([]), directory));

		Assert.Empty(Directory.GetFiles(directory));
	}

	[Fact]
	public async Task DownloadAsync_PropagatesCancellationWithoutLeavingPartialFiles()
	{
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
			CreateDownloader(new ByteArrayContent([1])).DownloadAsync(Release([1]), directory, cancellation.Token));

		Assert.Empty(Directory.GetFiles(directory));
	}

	[Fact]
	public async Task DownloadAsync_RemovesPartialFileWhenStreamFails()
	{
		using var content = new StreamContent(new InterruptedStream([1, 2, 3]));

		await Assert.ThrowsAsync<IOException>(() => CreateDownloader(content).DownloadAsync(Release([1, 2, 3]), directory));

		Assert.Empty(Directory.GetFiles(directory));
	}

	[Fact]
	public async Task DownloadAsync_RejectsInsecureUrlBeforeWriting()
	{
		var release = Release([1]) with { ApkUrl = new Uri("http://example.com/boodschap.apk") };

		await Assert.ThrowsAsync<InvalidDataException>(() =>
			CreateDownloader(new ByteArrayContent([1])).DownloadAsync(release, directory));

		Assert.False(Directory.Exists(directory));
	}

	public void Dispose()
	{
		if (!Directory.Exists(directory))
		{
			return;
		}

		foreach (var file in Directory.GetFiles(directory))
		{
			File.Delete(file);
		}

		Directory.Delete(directory);
	}

	private static AndroidReleaseManifest Release(byte[] bytes) =>
		new(1, "nl.andregeuze.boodschap", "1.0.1", 1000001,
			new Uri("https://github.com/andregeuze/boodschap/releases/download/android-v1.0.1/boodschap.apk"),
			Convert.ToHexString(SHA256.HashData(bytes)));

	private static AndroidApkDownloader CreateDownloader(HttpContent content) =>
		new(new ClientFactory(new ResponseHandler(content)));

	private sealed class ClientFactory(HttpMessageHandler handler) : IHttpClientFactory
	{
		public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
	}

	private sealed class ResponseHandler(HttpContent content) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
		}
	}

	private sealed class InterruptedStream(byte[] bytes) : MemoryStream(bytes)
	{
		public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
		{
			if (Position > 0)
			{
				throw new IOException("Download interrupted.");
			}

			return base.ReadAsync(buffer, cancellationToken);
		}
	}
}
