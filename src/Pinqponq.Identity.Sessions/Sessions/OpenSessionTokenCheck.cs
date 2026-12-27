using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;

namespace Pinqponq.Identity.Sessions;

/// <summary>
/// Rejects an access token whose session was ended. A token without a session claim is not looked up. It wraps the
/// events of the application, so the check also runs when their <see cref="JwtBearerEvents.TokenValidated"/> accepts the
/// token or replaces the principal. It does not run when <see cref="JwtBearerEvents.MessageReceived"/> signs the caller
/// in, because the handler then validates no token.
/// </summary>
/// <remarks>
/// Each event also calls its base method. That runs the handlers which the application sets on
/// <see cref="JwtBearerOptions.Events"/> after this object took the place of the original events.
/// </remarks>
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

    public override async Task AuthenticationFailed(AuthenticationFailedContext context)
    {
        await applicationEvents.AuthenticationFailed(context).ConfigureAwait(false);
        await base.AuthenticationFailed(context).ConfigureAwait(false);
    }

    public override async Task Forbidden(ForbiddenContext context)
    {
        await applicationEvents.Forbidden(context).ConfigureAwait(false);
        await base.Forbidden(context).ConfigureAwait(false);
    }

    public override async Task MessageReceived(MessageReceivedContext context)
    {
        await applicationEvents.MessageReceived(context).ConfigureAwait(false);
        await base.MessageReceived(context).ConfigureAwait(false);
    }

    public override async Task Challenge(JwtBearerChallengeContext context)
    {
        await applicationEvents.Challenge(context).ConfigureAwait(false);
        await base.Challenge(context).ConfigureAwait(false);
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        // Read first, because the application may replace the principal.
        var sessionIdValue = context.Principal is null ? null : SessionClaims.FindSessionId(context.Principal);
        await applicationEvents.TokenValidated(context).ConfigureAwait(false);
        if (context.Result is null)
        {
            await base.TokenValidated(context).ConfigureAwait(false);
        }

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
