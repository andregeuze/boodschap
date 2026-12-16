using System.Text.Json;
using Boodschap.Features.Assistant.Application.Contracts;
using Boodschap.Shared.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Boodschap.Features.Assistant.Presentation;

public static class AssistantChatApiEndpoints
{
	public static void MapAssistantChatApiEndpoints(this IEndpointRouteBuilder endpoints)
	{
		var group = endpoints.MapGroup("/api/assistant")
			.WithTags("Assistant")
			.RequireAuthorization(new AuthorizationPolicyBuilder(ApiAuthenticationDefaults.BearerScheme)
				.RequireAuthenticatedUser()
				.Build());

		group.MapPost("/chat", SendAsync)
			.WithName("SendAssistantChatMessage")
			.WithSummary("Sends a bounded conversation to the Boodschap AI assistant.")
			.WithDescription("Uses the configured Foundry prompt agent and returns its text response. Conversation history is not persisted by Boodschap.")
			.Produces<AssistantChatResponse>()
			.ProducesValidationProblem()
			.Produces(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status502BadGateway)
			.ProducesProblem(StatusCodes.Status504GatewayTimeout);
	}

	private static async Task<Results<Ok<AssistantChatResponse>, ValidationProblem, ProblemHttpResult>> SendAsync(
		AssistantChatRequest request,
		IAssistantChatService assistant,
		ILogger<AssistantChatApiLog> logger,
		CancellationToken cancellationToken)
	{
		if (!request.TryCreateConversation(out var conversation, out var validationErrors))
		{
			return TypedResults.ValidationProblem(validationErrors);
		}

		try
		{
			var reply = await assistant.ReplyAsync(conversation!, cancellationToken);
			return TypedResults.Ok(new AssistantChatResponse(reply));
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			logger.LogWarning("The Foundry assistant request timed out.");
			return TypedResults.Problem(statusCode: StatusCodes.Status504GatewayTimeout);
		}
		catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidDataException)
		{
			logger.LogWarning(exception, "The Foundry assistant request failed or returned invalid data.");
			return TypedResults.Problem(statusCode: StatusCodes.Status502BadGateway);
		}
	}

	private sealed class AssistantChatApiLog;
}
