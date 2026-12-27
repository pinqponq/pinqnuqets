using System.Security.Claims;

namespace Pinqponq.Identity.Sessions;

/// <summary>Links an access token to a user session.</summary>
public static class SessionClaims
{
    /// <summary>The registered JWT claim for a session id.</summary>
    public const string SessionId = "sid";

    /// <summary>Creates the claim to put into the access token of a session.</summary>
    public static Claim Create(Guid sessionId) => new(SessionId, sessionId.ToString("N"));

    /// <summary>
    /// Returns whether the principal signed in with an access token that belongs to a user session.
    /// </summary>
    public static bool HasSession(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return FindSessionId(principal) is not null;
    }

    // ASP.NET Core can rename the claims of an incoming token to its own claim types.
    internal static string? FindSessionId(ClaimsPrincipal principal) =>
        principal.FindFirst(SessionId)?.Value ?? principal.FindFirst(ClaimTypes.Sid)?.Value;
}
