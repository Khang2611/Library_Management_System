using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.AI.Features.Chat;

public static class ChatEndpoint
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/ai/chat", async (
            ChatBody body,
            ClaimsPrincipal user,
            ISender sender,
            CancellationToken ct) =>
        {
            int? accountId = null;
            var userIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                         ?? user.FindFirst("sub")?.Value;
            if (int.TryParse(userIdStr, out var parsedId))
            {
                accountId = parsedId;
            }

            var result = await sender.Send(new ChatCommand(body.Message, body.History, accountId), ct);
            return result.Success ? Results.Ok(result) : Results.BadRequest(result);
        })
        .AllowAnonymous()
        .RequireRateLimiting("ai-chat")
        .WithTags("AI Assistant");
    }
}
