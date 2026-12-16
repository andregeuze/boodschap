using System.Net.Http.Json;
using System.Text.Json;
using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Features.Assistant.Domain;

namespace Boodschap.Features.Assistant.Infrastructure.Remote;

public sealed class AssistantChatApiClient(HttpClient httpClient) : IAssistantChatService
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	public async Task<string> ReplyAsync(AssistantConversation conversation, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(conversation);
		var request = new AssistantChatRequest
		{
			Messages = conversation.Messages
				.Select(message => new AssistantChatMessageRequest { Role = message.Role, Content = message.Content })
				.ToArray()
		};

		using var response = await httpClient.PostAsJsonAsync("api/assistant/chat", request, JsonOptions, cancellationToken);
		response.EnsureSuccessStatusCode();
		var result = await response.Content.ReadFromJsonAsync<AssistantChatResponse>(JsonOptions, cancellationToken);
		if (result is null || string.IsNullOrWhiteSpace(result.Reply))
		{
			throw new InvalidDataException("The assistant API returned no readable text.");
		}

		return result.Reply;
	}
}
