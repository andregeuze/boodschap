using Boodschap.Features.Assistant.Domain;

namespace Boodschap.Features.Assistant.Application.Contracts;

public interface IAssistantChatService
{
	Task<string> ReplyAsync(AssistantConversation conversation, CancellationToken cancellationToken);
}
