using System.Collections.ObjectModel;
using System.Net.Http;
using System.Windows.Input;
using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Features.Assistant.Domain;
using Boodschap.Shared.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace Boodschap.Mobile.Presentation.ViewModels;

public sealed class AssistantChatViewModel : ObservableObject
{
	private readonly IAssistantChatService assistantChatService;
	private readonly IStringLocalizer<AppStrings> localizer;
	private readonly ILogger<AssistantChatViewModel> logger;
	private readonly Command sendCommand;
	private readonly Command newConversationCommand;
	private CancellationToken screenCancellationToken;
	private CancellationTokenSource? activeRequestCancellation;
	private string draft = string.Empty;
	private string statusMessage = string.Empty;
	private bool isSending;

	public AssistantChatViewModel(
		IAssistantChatService assistantChatService,
		IStringLocalizer<AppStrings> localizer,
		ILogger<AssistantChatViewModel> logger)
	{
		this.assistantChatService = assistantChatService;
		this.localizer = localizer;
		this.logger = logger;

		Heading = Text("Assistant.Heading");
		Description = Text("Assistant.Description");
		WelcomeText = Text("Assistant.Welcome");
		MessagePlaceholder = Text("Assistant.MessagePlaceholder");
		SendingText = Text("Assistant.Sending");
		SendText = Text("Assistant.Send");
		NewConversationText = Text("Assistant.NewConversation");
		LimitReachedText = Text("Assistant.LimitReached");

		sendCommand = new Command(async () => await SendAsync(), () => CanSend);
		newConversationCommand = new Command(ResetConversation, () => HasMessages && !isSending);
		Messages.CollectionChanged += (_, _) => NotifyMessagesChanged();
	}

	public ObservableCollection<ChatMessageViewModel> Messages { get; } = [];

	public string Heading { get; }

	public string Description { get; }

	public string WelcomeText { get; }

	public string MessagePlaceholder { get; }

	public string SendingText { get; }

	public string SendText { get; }

	public string NewConversationText { get; }

	public string LimitReachedText { get; }

	public int MaximumMessageLength => AssistantConversation.MaximumMessageLength;

	public ICommand SendCommand => sendCommand;

	public ICommand NewConversationCommand => newConversationCommand;

	public string Draft
	{
		get => draft;
		set
		{
			if (SetProperty(ref draft, value))
			{
				OnPropertyChanged(nameof(CanSend));
				OnPropertyChanged(nameof(IsConversationLimitReached));
				sendCommand.ChangeCanExecute();
			}
		}
	}

	public string StatusMessage
	{
		get => statusMessage;
		private set
		{
			if (SetProperty(ref statusMessage, value))
			{
				OnPropertyChanged(nameof(HasStatus));
			}
		}
	}

	public bool IsSending
	{
		get => isSending;
		private set
		{
			if (SetProperty(ref isSending, value))
			{
				OnPropertyChanged(nameof(IsNotSending));
				OnPropertyChanged(nameof(CanSend));
				sendCommand.ChangeCanExecute();
				newConversationCommand.ChangeCanExecute();
			}
		}
	}

	public bool IsNotSending => !IsSending;

	public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

	public bool HasMessages => Messages.Count > 0;

	public bool CanSend
	{
		get
		{
			var content = Draft.Trim();
			return !IsSending
				&& content.Length is > 0 and <= AssistantConversation.MaximumMessageLength
				&& Messages.Count <= AssistantConversation.MaximumMessages - 2
				&& Messages.Sum(message => message.Content.Length) + content.Length <= AssistantConversation.MaximumConversationLength;
		}
	}

	public bool IsConversationLimitReached => Messages.Count >= AssistantConversation.MaximumMessages
		|| Messages.Sum(message => message.Content.Length) + Draft.Trim().Length > AssistantConversation.MaximumConversationLength;

	public Task OpenAsync(CancellationToken cancellationToken)
	{
		screenCancellationToken = cancellationToken;
		return Task.CompletedTask;
	}

	public void ResetConversation()
	{
		activeRequestCancellation?.Cancel();
		Messages.Clear();
		Draft = string.Empty;
		StatusMessage = string.Empty;
	}

	private async Task SendAsync()
	{
		if (!CanSend)
		{
			return;
		}

		var content = Draft.Trim();
		AssistantConversationMessage?[] messages = [
			.. Messages.Select(message => new AssistantConversationMessage(message.Role, message.Content)),
			new AssistantConversationMessage("user", content)
		];
		if (!AssistantConversation.TryCreate(messages, out var conversation, out _))
		{
			StatusMessage = LimitReachedText;
			return;
		}

		using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(screenCancellationToken);
		activeRequestCancellation = requestCancellation;
		StatusMessage = string.Empty;
		IsSending = true;
		try
		{
			var reply = await assistantChatService.ReplyAsync(conversation!, requestCancellation.Token);
			Messages.Add(new ChatMessageViewModel("user", content, localizer));
			Messages.Add(new ChatMessageViewModel("assistant", reply, localizer));
			Draft = string.Empty;
		}
		catch (HttpRequestException exception)
		{
			logger.LogError(exception, "The assistant chat request failed.");
			StatusMessage = Text("Assistant.Error");
		}
		catch (InvalidDataException exception)
		{
			logger.LogError(exception, "The assistant returned an unreadable response.");
			StatusMessage = Text("Assistant.Error");
		}
		catch (OperationCanceledException) when (requestCancellation.IsCancellationRequested)
		{
		}
		catch (OperationCanceledException exception)
		{
			logger.LogWarning(exception, "The assistant chat request timed out.");
			StatusMessage = Text("Assistant.Error");
		}
		finally
		{
			if (ReferenceEquals(activeRequestCancellation, requestCancellation))
			{
				activeRequestCancellation = null;
			}

			IsSending = false;
		}
	}

	private void NotifyMessagesChanged()
	{
		OnPropertyChanged(nameof(HasMessages));
		OnPropertyChanged(nameof(CanSend));
		OnPropertyChanged(nameof(IsConversationLimitReached));
		sendCommand.ChangeCanExecute();
		newConversationCommand.ChangeCanExecute();
	}

	private string Text(string key) => localizer[key].Value;

	public sealed class ChatMessageViewModel(string role, string content, IStringLocalizer<AppStrings> localizer)
	{
		public string Role { get; } = role;

		public string Content { get; } = content;

		public bool IsUser => Role == "user";

		public string Speaker => localizer[IsUser ? "Assistant.You" : "Assistant.Name"].Value;

		public LayoutOptions HorizontalAlignment => IsUser ? LayoutOptions.End : LayoutOptions.Start;
	}
}
