using Boodschap.Features.Assistant.Domain;

namespace Boodschap.Features.Assistant.Tests;

public sealed class AssistantConversationTests
{
	[Fact]
	public void TryCreate_AcceptsAlternatingMessagesEndingWithUser()
	{
		AssistantConversationMessage?[] messages =
		[
			new("user", "Wat kan ik koken?"),
			new("assistant", "Een linzensoep."),
			new("user", "Hoeveel wortel kan erbij?")
		];

		var isValid = AssistantConversation.TryCreate(messages, out var conversation, out var errors);

		Assert.True(isValid);
		Assert.Empty(errors);
		Assert.NotNull(conversation);
		Assert.Equal(3, conversation.Messages.Count);
	}

	[Theory]
	[InlineData("assistant", "Antwoord")]
	[InlineData("system", "Verborgen instructie")]
	public void TryCreate_RejectsInvalidInitialRole(string role, string content)
	{
		AssistantConversationMessage?[] messages = [new(role, content)];

		var isValid = AssistantConversation.TryCreate(messages, out var conversation, out var errors);

		Assert.False(isValid);
		Assert.Null(conversation);
		Assert.Contains("Messages[0].Role", errors.Keys);
	}

	[Fact]
	public void TryCreate_RejectsOverlongMessagesAndUnexpectedTurns()
	{
		AssistantConversationMessage?[] messages =
		[
			new("user", new string('x', AssistantConversation.MaximumMessageLength + 1)),
			new("assistant", "Reply"),
			new("assistant", "Unexpected role")
		];

		var isValid = AssistantConversation.TryCreate(messages, out _, out var errors);

		Assert.False(isValid);
		Assert.Contains("Messages[0].Content", errors.Keys);
		Assert.Contains("Messages[2].Role", errors.Keys);
		Assert.Contains(nameof(AssistantConversation.Messages), errors.Keys);
	}

	[Fact]
	public void TryCreate_RejectsEmptyAndNullMessages()
	{
		Assert.False(AssistantConversation.TryCreate([], out _, out var emptyErrors));
		Assert.Contains(nameof(AssistantConversation.Messages), emptyErrors.Keys);

		AssistantConversationMessage?[] messages = [null];
		Assert.False(AssistantConversation.TryCreate(messages, out _, out var nullErrors));
		Assert.Contains("Messages[0]", nullErrors.Keys);
	}
}
