namespace Pinqponq.Identity.Sessions;

/// <summary>
/// Persistence of user sessions. The consuming application implements it; this package ships no store.
/// </summary>
public interface IUserSessionStore
{
    /// <summary>Stores a new session.</summary>
    Task Add(UserSession session, CancellationToken cancellationToken = default);

    /// <summary>Returns the session, or <see langword="null"/> when it does not exist.</summary>
    Task<UserSession?> Find(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>Returns the subject's sessions, the most recently used first.</summary>
    Task<IReadOnlyList<UserSession>> List(string subject, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets <see cref="UserSession.LastUsedAt"/> of an existing session. A session that was removed meanwhile must
    /// not be created again.
    /// </summary>
    Task RecordUse(Guid sessionId, DateTimeOffset usedAt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the session when it belongs to <paramref name="subject"/>. Returns <see langword="false"/> when the
    /// subject has no such session.
    /// </summary>
    Task<bool> Remove(string subject, Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>Removes every session of the subject.</summary>
    Task RemoveAll(string subject, CancellationToken cancellationToken = default);
}
