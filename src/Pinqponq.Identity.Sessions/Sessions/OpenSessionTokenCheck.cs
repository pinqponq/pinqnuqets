using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;

namespace Pinqponq.Identity.Sessions;

/// <summary>
/// Rejects an access token whose session was ended. A token without a session claim is not looked up.
/// </summary>
internal static class OpenSessionTokenCheck
{
    private const string SessionEndedMessage = "The session of this access token has ended.";

    public static void AddTo(JwtBearerOptions bearerOptions)
    {
        if (bearerOptions.EventsType is not null)
        {
            // The handler would use an instance of that type instead of Events, and this check would never run.
            throw new InvalidOperationException(
                $"{nameof(JwtBearerOptions)}.{nameof(JwtBearerOptions.EventsType)} is not supported together with "
                + $"user sessions. Set {nameof(JwtBearerOptions)}.{nameof(JwtBearerOptions.Events)} instead.");
        }

        bearerOptions.Events ??= new JwtBearerEvents();
        var previousTokenCheck = bearerOptions.Events.OnTokenValidated;
        bearerOptions.Events.OnTokenValidated = async context =>
        {
            await previousTokenCheck(context).ConfigureAwait(false);
            if (context.Result is null)
            {
                await RejectEndedSession(context).ConfigureAwait(false);
            }
        };
    }

    private static async Task RejectEndedSession(TokenValidatedContext context)
    {
        var sessionIdValue = context.Principal is null ? null : SessionClaims.FindSessionId(context.Principal);
        if (sessionIdValue is null)
        {
            return;
        }

        if (!Guid.TryParse(sessionIdValue, out var sessionId)
            || await UseSession(context, sessionId).ConfigureAwait(false) is null)
        {
            context.Fail(SessionEndedMessage);
        }
    }

    private static Task<UserSession?> UseSession(TokenValidatedContext context, Guid sessionId) =>
        context.HttpContext.RequestServices
            .GetRequiredService<IUserSessionService>()
            .Use(sessionId, context.HttpContext.RequestAborted);
}
