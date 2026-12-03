using Microsoft.Maui.ApplicationModel;

namespace Boodschap.Mobile.Presentation.Services;

public sealed class PageDialogService : IMobileDialogService
{
	public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
	{
		return MainThread.InvokeOnMainThreadAsync(() => GetCurrentPage().DisplayAlertAsync(title, message, accept, cancel));
	}

	public Task<string?> PromptAsync(string title, string message, string accept, string cancel, string placeholder, string initialValue)
	{
		return MainThread.InvokeOnMainThreadAsync(() => ShowPromptAsync(title, message, accept, cancel, placeholder, initialValue));
	}

	// A native dialog lets the keyboard action key (checkmark) submit; DisplayPromptAsync does not support that.
	private static Task<string?> ShowPromptAsync(string title, string message, string accept, string cancel, string placeholder, string initialValue)
	{
		var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("A visible activity is required before showing a dialog.");
		var completion = new TaskCompletionSource<string?>();

		var input = new global::Android.Widget.EditText(activity)
		{
			Hint = placeholder,
			ImeOptions = global::Android.Views.InputMethods.ImeAction.Done,
			InputType = global::Android.Text.InputTypes.ClassText | global::Android.Text.InputTypes.TextFlagCapSentences
		};
		input.SetSingleLine(true);
		input.Text = initialValue;
		input.SetSelection(input.Text?.Length ?? 0);

		var container = new global::Android.Widget.FrameLayout(activity);
		var padding = (int)(24 * activity.Resources!.DisplayMetrics!.Density);
		container.SetPadding(padding, 0, padding, 0);
		container.AddView(input);

		var dialog = new global::Google.Android.Material.Dialog.MaterialAlertDialogBuilder(activity)
			.SetTitle(title)!
			.SetMessage(message)!
			.SetView(container)!
			.SetCancelable(true)!
			.SetPositiveButton(accept, (_, _) => completion.TrySetResult(input.Text ?? string.Empty))!
			.SetNegativeButton(cancel, (_, _) => completion.TrySetResult(null))!
			.Create()!;

		input.EditorAction += (_, args) =>
		{
			if (args.ActionId == global::Android.Views.InputMethods.ImeAction.Done)
			{
				completion.TrySetResult(input.Text ?? string.Empty);
				dialog.Dismiss();
				args.Handled = true;
			}
		};
		// Back button/gesture and tapping outside both cancel the dialog.
		dialog.SetCanceledOnTouchOutside(true);
		dialog.CancelEvent += (_, _) => completion.TrySetResult(null);
		dialog.Window?.SetSoftInputMode(global::Android.Views.SoftInput.StateVisible);
		dialog.Show();
		input.RequestFocus();

		return completion.Task;
	}

	private static Page GetCurrentPage()
	{
		var page = Application.Current?.Windows.FirstOrDefault()?.Page
			?? throw new InvalidOperationException("A visible page is required before showing a dialog.");

		while (page is NavigationPage navigationPage)
		{
			page = navigationPage.CurrentPage;
		}

		return page;
	}
}