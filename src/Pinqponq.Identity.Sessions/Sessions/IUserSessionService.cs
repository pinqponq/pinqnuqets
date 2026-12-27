namespace Pinqponq.Identity.Sessions;

/// <summary>Opens, checks, lists and ends user sessions.</summary>
public interface IUserSessionService
{
    /// <summary>Opens a session for the subject and returns its token.</summary>
    Task<StartedUserSession> Start(string subject, SessionClient client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the open session of a session token and records its use, or <see langword="null"/> when the token is
    /// malformed or unknown, or its session was ended.
    /// </summary>
    Task<UserSession?> Authenticate(string sessionToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the open session and records its use, or <see langword="null"/> when it was ended. The caller must
    /// already trust <paramref name="sessionId"/>, for example because it comes from a validated access token.
    /// </summary>
    Task<UserSession?> Use(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>Returns the subject's open sessions, the most recently used first.</summary>
    Task<IReadOnlyList<UserSession>> List(string subject, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ends a session of the subject. Returns <see langword="false"/> when the subject has no such session.
    /// </summary>
    Task<bool> End(string subject, Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ends the session of a session token. Returns <see langword="false"/> when the token has no open session.
    /// </summary>
    Task<bool> EndByToken(string sessionToken, CancellationToken cancellationToken = default);

    /// <summary>Ends every session of the subject.</summary>
    Task EndAll(string subject, CancellationToken cancellationToken = default);
}
