using System.Windows.Input;

namespace Boodschap.Mobile.Presentation.ViewModels;

internal sealed class Command : ICommand
{
	private readonly Action? execute;
	private readonly Func<Task>? executeAsync;

	public Command(Action execute) => this.execute = execute;

	public Command(Func<Task> executeAsync) => this.executeAsync = executeAsync;

	public event EventHandler? CanExecuteChanged
	{
		add { }
		remove { }
	}

	public bool CanExecute(object? parameter) => true;

	public async void Execute(object? parameter)
	{
		execute?.Invoke();
		if (executeAsync is not null)
		{
			await executeAsync();
		}
	}
}

internal sealed class Command<T> : ICommand
{
	private readonly Func<T?, Task> executeAsync;

	public Command(Func<T?, Task> executeAsync) => this.executeAsync = executeAsync;

	public event EventHandler? CanExecuteChanged
	{
		add { }
		remove { }
	}

	public bool CanExecute(object? parameter) => true;

	public async void Execute(object? parameter)
	{
		await executeAsync(parameter is T value ? value : default);
	}
}
