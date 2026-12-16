using Boodschap.Features.Assistant.Domain;

namespace Boodschap.Features.Assistant.Application.Contracts;

/// <summary>One message in a chat request, with a user or assistant role.</summary>
public sealed record AssistantChatMessageRequest
{
	/// <summary>Gets the message role. Only user and assistant are accepted.</summary>
	public required string Role { get; init; }

	/// <summary>Gets the message text.</summary>
	public required string Content { get; init; }
}

/// <summary>Payload for sending the bounded conversation history to the assistant.</summary>
public sealed record AssistantChatRequest
{
	/// <summary>Gets the alternating user and assistant messages ending with a user message.</summary>
	public required IReadOnlyList<AssistantChatMessageRequest> Messages { get; init; }

	public bool TryCreateConversation(out AssistantConversation? conversation, out Dictionary<string, string[]> validationErrors)
	{
		AssistantConversationMessage?[]? messages = Messages?.Select(message => message is null
			? null
			: new AssistantConversationMessage(message.Role, message.Content)).ToArray();

		return AssistantConversation.TryCreate(messages, out conversation, out validationErrors);
	}
}

/// <summary>Assistant text returned for a chat request.</summary>
public sealed record AssistantChatResponse(string Reply);
