using Boodschap.Features.Recipes.Application;

namespace Boodschap.Features.Recipes.Tests;

public sealed class RecipePhotoTests
{
	[Theory]
	[InlineData("image/jpeg")]
	[InlineData("image/png")]
	[InlineData("image/webp")]
	public async Task ReadAsync_AcceptsSupportedPhotosAtSizeLimit(string contentType)
	{
		var bytes = new byte[RecipePhoto.MaxBytes];
		bytes[0] = 42;
		using var stream = new MemoryStream(bytes);

		var photo = await RecipePhoto.ReadAsync(stream, contentType);

		Assert.Equal(contentType, photo.ContentType);
		Assert.Equal(bytes, photo.Bytes);
	}

	[Fact]
	public async Task ReadAsync_RejectsUnsupportedEmptyAndOversizedPhotos()
	{
		using var unsupported = new MemoryStream([1]);
		using var empty = new MemoryStream();
		using var oversized = new MemoryStream(new byte[RecipePhoto.MaxBytes + 1]);

		await Assert.ThrowsAsync<InvalidDataException>(() => RecipePhoto.ReadAsync(unsupported, "image/gif"));
		await Assert.ThrowsAsync<InvalidDataException>(() => RecipePhoto.ReadAsync(empty, "image/png"));
		await Assert.ThrowsAsync<InvalidDataException>(() => RecipePhoto.ReadAsync(oversized, "image/png"));
	}
}
