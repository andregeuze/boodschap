using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Features.Assistant.Domain;

namespace Boodschap.Features.Assistant.Application.Services;

public sealed class AssistantChatService(IFoundryAgentClient agentClient) : IAssistantChatService
{
	public Task<string> ReplyAsync(AssistantConversation conversation, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(conversation);
		return agentClient.RespondAsync(conversation, cancellationToken);
	}
}
