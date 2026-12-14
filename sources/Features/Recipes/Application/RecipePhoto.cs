namespace Boodschap.Features.Recipes.Application;

/// <summary>A supported recipe photo and its bytes, also used by the recipe API.</summary>
public sealed record RecipePhoto(string ContentType, byte[] Bytes)
{
	public const int MaxBytes = 5 * 1024 * 1024;

	public static async Task<RecipePhoto> ReadAsync(Stream source, string? contentType, CancellationToken cancellationToken = default)
	{
		var normalizedType = contentType?.ToLowerInvariant();
		if (normalizedType is not ("image/jpeg" or "image/png" or "image/webp"))
		{
			throw new InvalidDataException("The selected photo has an unsupported content type.");
		}

		using var output = new MemoryStream();
		var buffer = new byte[81920];
		int read;
		while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
		{
			if (output.Length + read > MaxBytes)
			{
				throw new InvalidDataException("The selected photo is too large.");
			}

			await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
		}

		if (output.Length == 0)
		{
			throw new InvalidDataException("The selected photo is empty.");
		}

		return new RecipePhoto(normalizedType, output.ToArray());
	}
}
