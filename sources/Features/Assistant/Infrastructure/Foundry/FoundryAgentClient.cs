using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Features.Assistant.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Boodschap.Features.Assistant.Infrastructure.Foundry;

public sealed class FoundryAgentClient(
	HttpClient httpClient,
	IFoundryAccessTokenProvider accessTokenProvider,
	IOptions<FoundryAgentOptions> options,
	ILogger<FoundryAgentClient> logger) : IFoundryAgentClient
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	public async Task<string> RespondAsync(AssistantConversation conversation, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(conversation);
		var settings = options.Value;
		var accessToken = await accessTokenProvider.GetAccessTokenAsync(cancellationToken);
		using var request = new HttpRequestMessage(HttpMethod.Post, settings.GetResponsesUri());
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
		request.Content = JsonContent.Create(
			new ResponsesApiRequest(
				settings.ModelDeploymentName,
				conversation.Messages.Select(message => new ResponsesInputMessage(message.Role, message.Content)).ToArray(),
				new ResponsesAgentReference(settings.AgentName, "agent_reference")),
			options: JsonOptions);

		using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
		if (!response.IsSuccessStatusCode)
		{
			var statusCode = response.StatusCode;
			logger.LogWarning("Foundry Responses API returned status code {StatusCode}.", statusCode);
			throw new HttpRequestException(
				$"The Foundry agent request failed with status code {(int)statusCode} ({statusCode}).",
				null,
				statusCode);
		}

		await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
		var responseBody = await JsonSerializer.DeserializeAsync<ResponsesApiResponse>(responseStream, JsonOptions, cancellationToken);
		var parts = new List<string>();
		foreach (var item in responseBody?.Output ?? [])
		{
			if (item?.Type != "message")
			{
				continue;
			}

			foreach (var content in item.Content ?? [])
			{
				if (content is not null
					&& content.Type is "output_text" or "refusal"
					&& !string.IsNullOrWhiteSpace(content.Text))
				{
					parts.Add(content.Text);
				}
			}
		}

		if (parts.Count == 0)
		{
			throw new InvalidDataException("The Foundry Responses API returned no readable text.");
		}

		return string.Join(Environment.NewLine, parts);
	}

	private sealed record ResponsesApiRequest(
		[property: JsonPropertyName("model")] string Model,
		[property: JsonPropertyName("input")] IReadOnlyList<ResponsesInputMessage> Input,
		[property: JsonPropertyName("agent_reference")] ResponsesAgentReference AgentReference);

	private sealed record ResponsesInputMessage(string Role, string Content);

	private sealed record ResponsesAgentReference(string Name, string Type);

	private sealed record ResponsesApiResponse(
		[property: JsonPropertyName("output")] IReadOnlyList<ResponsesOutputItem?>? Output);

	private sealed record ResponsesOutputItem(
		[property: JsonPropertyName("type")] string? Type,
		[property: JsonPropertyName("content")] IReadOnlyList<ResponsesOutputContent?>? Content);

	private sealed record ResponsesOutputContent(
		[property: JsonPropertyName("type")] string? Type,
		[property: JsonPropertyName("text")] string? Text);
}
