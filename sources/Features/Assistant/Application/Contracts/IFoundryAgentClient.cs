using Boodschap.Features.Assistant.Domain;

namespace Boodschap.Features.Assistant.Application.Contracts;

public interface IFoundryAgentClient
{
	Task<string> RespondAsync(AssistantConversation conversation, CancellationToken cancellationToken);
}
