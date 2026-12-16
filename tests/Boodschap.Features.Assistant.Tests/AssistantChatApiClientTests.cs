using System.Net;
using System.Text;
using System.Text.Json;
using Boodschap.Features.Assistant.Domain;
using Boodschap.Features.Assistant.Infrastructure.Remote;

namespace Boodschap.Features.Assistant.Tests;

public sealed class AssistantChatApiClientTests
{
	[Fact]
	public async Task ReplyAsync_PostsConversationAndReturnsReply()
	{
		var handler = new RecordingHandler(new HttpResponseMessage(HttpStatusCode.OK)
		{
			Content = new StringContent("{\"reply\":\"Maak linzensoep.\"}", Encoding.UTF8, "application/json")
		});
		using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://boodschap.example/") };
		var client = new AssistantChatApiClient(httpClient);
		AssistantConversationMessage?[] messages = [new("user", "Wat kan ik koken?")];
		Assert.True(AssistantConversation.TryCreate(messages, out var conversation, out _));

		var reply = await client.ReplyAsync(conversation!, CancellationToken.None);

		Assert.Equal("Maak linzensoep.", reply);
		Assert.Equal("https://boodschap.example/api/assistant/chat", handler.RequestUri?.AbsoluteUri);
		using var body = JsonDocument.Parse(handler.Body!);
		Assert.Equal("user", body.RootElement.GetProperty("messages")[0].GetProperty("role").GetString());
	}

	private sealed class RecordingHandler(HttpResponseMessage response) : HttpMessageHandler
	{
		public Uri? RequestUri { get; private set; }
		public string? Body { get; private set; }

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			RequestUri = request.RequestUri;
			Body = await request.Content!.ReadAsStringAsync(cancellationToken);
			return response;
		}
	}
}
