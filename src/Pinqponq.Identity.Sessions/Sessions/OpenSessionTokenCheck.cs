using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;

namespace Pinqponq.Identity.Sessions;

/// <summary>
/// Rejects an access token whose session was ended. A token without a session claim is not looked up. The events of the
/// application still run, but they cannot skip this check: it wraps them, so it runs even when they override
/// <see cref="JwtBearerEvents.TokenValidated"/>, accept the token themselves or replace the principal.
/// </summary>
internal sealed class OpenSessionTokenCheck(JwtBearerEvents applicationEvents) : JwtBearerEvents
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

        if (bearerOptions.Events is not OpenSessionTokenCheck)
        {
            bearerOptions.Events = new OpenSessionTokenCheck(bearerOptions.Events ?? new JwtBearerEvents());
        }
    }

    public override Task AuthenticationFailed(AuthenticationFailedContext context) =>
        applicationEvents.AuthenticationFailed(context);

    public override Task Forbidden(ForbiddenContext context) => applicationEvents.Forbidden(context);

    public override Task MessageReceived(MessageReceivedContext context) => applicationEvents.MessageReceived(context);

    public override Task Challenge(JwtBearerChallengeContext context) => applicationEvents.Challenge(context);

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        // Read first, because the application may replace the principal.
        var sessionIdValue = context.Principal is null ? null : SessionClaims.FindSessionId(context.Principal);
        await applicationEvents.TokenValidated(context).ConfigureAwait(false);

        var isRefusedByApplication = context.Result is { Succeeded: false };
        if (sessionIdValue is null || isRefusedByApplication)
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
