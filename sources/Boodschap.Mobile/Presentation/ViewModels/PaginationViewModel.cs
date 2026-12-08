using System.Windows.Input;
using Boodschap.Shared.Localization;
using Boodschap.Shared.Presentation;
using Microsoft.Extensions.Localization;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class PaginationViewModel : ObservableObject
{
	private readonly IStringLocalizer<AppStrings> localizer;
	private readonly Func<int, Task> navigate;
	private int currentPage = 1;
	private int totalPages;
	private bool isBusy;

	public PaginationViewModel(IStringLocalizer<AppStrings> localizer, Func<int, Task> navigate)
	{
		this.localizer = localizer;
		this.navigate = navigate;
		SelectPageCommand = new Command<int>(async page => await SelectPageAsync(page));
	}

	public ICommand SelectPageCommand { get; }
	public string FirstText => localizer["Pagination.First"].Value;
	public string PreviousText => localizer["Pagination.Previous"].Value;
	public string NextText => localizer["Pagination.Next"].Value;
	public string LastText => localizer["Pagination.Last"].Value;
	public int FirstPage => 1;
	public int PreviousPage => Math.Max(1, currentPage - 1);
	public int NextPage => Math.Min(totalPages, currentPage + 1);
	public int LastPage => totalPages;
	public bool CanGoPrevious => !isBusy && currentPage > 1;
	public bool CanGoNext => !isBusy && currentPage < totalPages;
	public bool CanSelectPage => !isBusy;
	public IReadOnlyList<PageButton> Pages => PageWindow.GetPages(currentPage, totalPages)
		.Select(number => new PageButton(number, localizer["Pagination.Page", number].Value, number == currentPage))
		.ToArray();

	public void Update(int page, int pageCount, bool busy)
	{
		currentPage = page;
		totalPages = pageCount;
		isBusy = busy;
		OnPropertyChanged(nameof(PreviousPage));
		OnPropertyChanged(nameof(NextPage));
		OnPropertyChanged(nameof(LastPage));
		OnPropertyChanged(nameof(CanGoPrevious));
		OnPropertyChanged(nameof(CanGoNext));
		OnPropertyChanged(nameof(CanSelectPage));
		OnPropertyChanged(nameof(Pages));
	}

	private async Task SelectPageAsync(int page)
	{
		if (!isBusy && page >= 1 && page <= totalPages && page != currentPage)
		{
			await navigate(page);
		}
	}

	public sealed record PageButton(int Number, string Description, bool IsCurrent);
}
