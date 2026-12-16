namespace Boodschap.Features.Assistant.Domain;

public sealed record AssistantConversationMessage(string Role, string Content);

public sealed class AssistantConversation
{
	public const int MaximumMessages = 20;
	public const int MaximumMessageLength = 2000;
	public const int MaximumConversationLength = 12000;

	private AssistantConversation(IReadOnlyList<AssistantConversationMessage> messages)
	{
		Messages = Array.AsReadOnly(messages.ToArray());
	}

	public IReadOnlyList<AssistantConversationMessage> Messages { get; }

	public static bool TryCreate(
		IReadOnlyList<AssistantConversationMessage?>? messages,
		out AssistantConversation? conversation,
		out Dictionary<string, string[]> validationErrors)
	{
		var errors = new Dictionary<string, List<string>>();
		var totalLength = 0;

		if (messages is not { Count: > 0 })
		{
			AddError(errors, nameof(Messages), "At least one message is required.");
		}
		else if (messages.Count > MaximumMessages)
		{
			AddError(errors, nameof(Messages), $"A conversation can contain at most {MaximumMessages} messages.");
		}

		if (messages is not null)
		{
			for (var index = 0; index < messages.Count; index++)
			{
				var message = messages[index];
				if (message is null)
				{
					AddError(errors, $"Messages[{index}]", "A message is required.");
					continue;
				}

				var expectedRole = index % 2 == 0 ? "user" : "assistant";
				if (message.Role != expectedRole)
				{
					AddError(errors, $"Messages[{index}].Role", $"Expected the {expectedRole} role.");
				}

				if (string.IsNullOrWhiteSpace(message.Content))
				{
					AddError(errors, $"Messages[{index}].Content", "Message content cannot be blank.");
				}
				else if (message.Content.Length > MaximumMessageLength)
				{
					AddError(errors, $"Messages[{index}].Content", $"A message can contain at most {MaximumMessageLength} characters.");
				}

				totalLength += message.Content?.Length ?? 0;
			}

			if (messages.Count > 0 && messages[^1]?.Role != "user")
			{
				AddError(errors, nameof(Messages), "The final message must be from the user.");
			}
		}

		if (totalLength > MaximumConversationLength)
		{
			AddError(errors, nameof(Messages), $"A conversation can contain at most {MaximumConversationLength} characters.");
		}

		validationErrors = errors.ToDictionary(error => error.Key, error => error.Value.ToArray());
		if (validationErrors.Count > 0)
		{
			conversation = null;
			return false;
		}

		conversation = new AssistantConversation(messages!.Select(message => message!).ToArray());
		return true;
	}

	private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
	{
		if (!errors.TryGetValue(key, out var messages))
		{
			messages = [];
			errors.Add(key, messages);
		}

		messages.Add(message);
	}
}
