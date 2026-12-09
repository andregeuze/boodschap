using System.Security.Cryptography;
using Boodschap.Features.Updates.Application.Contracts;

namespace Boodschap.Features.Updates.Infrastructure;

public sealed class AndroidApkDownloader(IHttpClientFactory httpClientFactory) : IAndroidApkDownloader
{
	public const long MaximumApkBytes = 256L * 1024 * 1024;
	private const string FileName = "boodschap-update.apk";

	public async Task<string> DownloadAsync(AndroidReleaseManifest release, string directory, CancellationToken cancellationToken = default)
	{
		if (!release.ApkUrl.IsAbsoluteUri || release.ApkUrl.Scheme != Uri.UriSchemeHttps ||
			release.Sha256 is not { Length: 64 } || !release.Sha256.All(char.IsAsciiHexDigit))
		{
			throw new InvalidDataException("The update download metadata is invalid.");
		}

		Directory.CreateDirectory(directory);
		var destination = Path.Combine(directory, FileName);
		var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.download");
		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(TimeSpan.FromMinutes(10));
			var downloadToken = timeout.Token;
			var client = httpClientFactory.CreateClient(UpdatesModule.ApkHttpClientName);
			using var response = await client.GetAsync(release.ApkUrl, HttpCompletionOption.ResponseHeadersRead, downloadToken);
			response.EnsureSuccessStatusCode();
			if (response.Content.Headers.ContentLength is > MaximumApkBytes or 0)
			{
				throw new InvalidDataException("The APK size is invalid.");
			}

			using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			await using (var source = await response.Content.ReadAsStreamAsync(downloadToken))
			await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
			{
				var buffer = new byte[81920];
				long totalBytes = 0;
				int count;
				while ((count = await source.ReadAsync(buffer, downloadToken)) > 0)
				{
					totalBytes += count;
					if (totalBytes > MaximumApkBytes)
					{
						throw new InvalidDataException("The APK exceeds the download size limit.");
					}

					hash.AppendData(buffer, 0, count);
					await output.WriteAsync(buffer.AsMemory(0, count), downloadToken);
				}

				if (totalBytes == 0 || !CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), Convert.FromHexString(release.Sha256)))
				{
					throw new InvalidDataException("The APK checksum does not match the release manifest.");
				}
			}

			downloadToken.ThrowIfCancellationRequested();
			File.Move(temporary, destination, overwrite: true);
			return destination;
		}
		finally
		{
			if (File.Exists(temporary))
			{
				File.Delete(temporary);
			}
		}
	}
}
