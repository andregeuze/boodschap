using System.Net;
using System.Text;
using System.Text.Json;
using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Features.Assistant.Domain;
using Boodschap.Features.Assistant.Infrastructure.Foundry;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Boodschap.Features.Assistant.Tests;

public sealed class FoundryAgentClientTests
{
	[Fact]
	public async Task RespondAsync_SendsConversationToConfiguredAgentAndReadsText()
	{
		var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.OK)
		{
			Content = new StringContent(
				"""{"output":[{"type":"message","content":[{"type":"output_text","text":"Maak linzensoep."}]}]}""",
				Encoding.UTF8,
				"application/json")
		});
		using var httpClient = new HttpClient(handler);
		var client = CreateClient(httpClient);
		var conversation = CreateConversation();

		var reply = await client.RespondAsync(conversation, CancellationToken.None);

		Assert.Equal("Maak linzensoep.", reply);
		Assert.Equal("POST", handler.Method);
		Assert.Equal(
			"https://example.services.ai.azure.com/api/projects/test-project/agents/boodschap-nl-assistent/endpoint/protocols/openai/responses?api-version=v1",
			handler.RequestUri?.AbsoluteUri);
		Assert.Equal("Bearer test-token", handler.Authorization);
		using var request = JsonDocument.Parse(handler.Body!);
		var root = request.RootElement;
		Assert.False(root.TryGetProperty("model", out _));
		Assert.False(root.TryGetProperty("agent_reference", out _));
		Assert.Equal<(string? Role, string? Content)>(
			[("user", "Wat kan ik koken?"), ("assistant", "Soep."), ("user", "Wat voor soep?")],
			root.GetProperty("input").EnumerateArray().Select(message =>
				(message.GetProperty("role").GetString(), message.GetProperty("content").GetString())));
	}

	[Fact]
	public async Task RespondAsync_ThrowsWhenFoundryReturnsNoReadableText()
	{
		var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.OK)
		{
			Content = new StringContent("{\"output\":[]}", Encoding.UTF8, "application/json")
		});
		using var httpClient = new HttpClient(handler);
		var client = CreateClient(httpClient);

		await Assert.ThrowsAsync<InvalidDataException>(() => client.RespondAsync(CreateConversation(), CancellationToken.None));
	}

	[Fact]
	public async Task RespondAsync_ThrowsWithStatusWhenFoundryRejectsTheRequest()
	{
		var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
		using var httpClient = new HttpClient(handler);
		var client = CreateClient(httpClient);

		var exception = await Assert.ThrowsAsync<HttpRequestException>(() => client.RespondAsync(CreateConversation(), CancellationToken.None));

		Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
		Assert.Equal("The Foundry agent request failed with status code 503 (ServiceUnavailable).", exception.Message);
	}

	private static FoundryAgentClient CreateClient(HttpClient httpClient) => new(
		httpClient,
		new TestAccessTokenProvider(),
		Options.Create(new FoundryAgentOptions
		{
			ProjectEndpoint = "https://example.services.ai.azure.com/api/projects/test-project/",
			AgentName = "boodschap-nl-assistent"
		}),
		NullLogger<FoundryAgentClient>.Instance);

	private static AssistantConversation CreateConversation()
	{
		AssistantConversationMessage?[] messages =
			[new("user", "Wat kan ik koken?"), new("assistant", "Soep."), new("user", "Wat voor soep?")];
		Assert.True(AssistantConversation.TryCreate(messages, out var conversation, out _));
		return conversation!;
	}

	private sealed class TestAccessTokenProvider : IFoundryAccessTokenProvider
	{
		public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken) => Task.FromResult("test-token");
	}

	private sealed class RecordingHandler(HttpResponseMessage response) : HttpMessageHandler
	{
		public string? Method { get; private set; }
		public Uri? RequestUri { get; private set; }
		public string? Authorization { get; private set; }
		public string? Body { get; private set; }

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Method = request.Method.Method;
			RequestUri = request.RequestUri;
			Authorization = request.Headers.Authorization?.ToString();
			Body = await request.Content!.ReadAsStringAsync(cancellationToken);
			return response;
		}
	}
}
