namespace Boodschap.Shared.Presentation;

public static class PageWindow
{
	public static IReadOnlyList<int> GetPages(int currentPage, int totalPages)
	{
		if (totalPages <= 0)
		{
			return [];
		}

		var count = Math.Min(3, totalPages);
		var first = Math.Clamp(Math.Clamp(currentPage, 1, totalPages) - 1, 1, totalPages - count + 1);
		return Enumerable.Range(first, count).ToArray();
	}
}
