namespace Pinqponq.Identity.Sessions;

/// <summary>
/// An open session of a user. It has no expiry: it stays open until it is ended, and ending it removes the record.
/// </summary>
public sealed class UserSession
{
    /// <summary>Identifies the session. It is not a secret.</summary>
    public required Guid Id { get; init; }

    /// <summary>The user the session belongs to.</summary>
    public required string Subject { get; init; }

    /// <summary>Hash of the secret part of the session token. The raw token is never stored.</summary>
    public required string SecretHash { get; init; }

    /// <summary>The device or browser that uses the session.</summary>
    public required SessionClient Client { get; init; }

    /// <summary>When the session was opened (UTC).</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// When the session was last used (UTC), accurate to <see cref="UserSessionOptions.LastUsedUpdateInterval"/>.
    /// A session returned by <see cref="IUserSessionService.Authenticate"/> or <see cref="IUserSessionService.Use"/>
    /// has the time of the use before that call.
    /// </summary>
    public required DateTimeOffset LastUsedAt { get; init; }
}
