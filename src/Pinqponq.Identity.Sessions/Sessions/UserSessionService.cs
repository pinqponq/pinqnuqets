using Microsoft.Extensions.Options;

namespace Pinqponq.Identity.Sessions;

/// <summary>Default <see cref="IUserSessionService"/>.</summary>
/// <remarks>
/// The session token is not replaced when it is used. A replaced token would sign the client out whenever the
/// answer that carries the new token is lost, and a session must stay open until somebody ends it.
/// </remarks>
public sealed class UserSessionService : IUserSessionService
{
    private readonly IUserSessionStore _sessionStore;
    private readonly UserSessionOptions _sessionOptions;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the service from a store, options and a clock.</summary>
    public UserSessionService(
        IUserSessionStore sessionStore,
        IOptions<UserSessionOptions> sessionOptions,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(sessionStore);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _sessionStore = sessionStore;
        _sessionOptions = sessionOptions.Value;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<StartedUserSession> Start(
        string subject,
        SessionClient client,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(subject);
        ArgumentNullException.ThrowIfNull(client);

        var secret = SecretValue.Generate();
        var secretHash = SecretValue.Hash(secret);
        var now = _timeProvider.GetUtcNow();
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            Subject = subject,
            SecretHash = secretHash,
            Client = client,
            CreatedAt = now,
            LastUsedAt = now,
        };
        await _sessionStore.Add(session, cancellationToken).ConfigureAwait(false);

        return new StartedUserSession(SessionToken.Create(session.Id, secret), session);
    }

    /// <inheritdoc />
    public async Task<UserSession?> Authenticate(string sessionToken, CancellationToken cancellationToken = default)
    {
        var session = await FindByToken(sessionToken, cancellationToken).ConfigureAwait(false);
        if (session is null)
        {
            return null;
        }

        await RecordUse(session, cancellationToken).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    public async Task<UserSession?> Use(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await _sessionStore.Find(sessionId, cancellationToken).ConfigureAwait(false);
        if (session is null)
        {
            return null;
        }

        await RecordUse(session, cancellationToken).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<UserSession>> List(string subject, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(subject);
        return _sessionStore.List(subject, cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> End(string subject, Guid sessionId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(subject);
        return _sessionStore.Remove(subject, sessionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> EndByToken(string sessionToken, CancellationToken cancellationToken = default)
    {
        var session = await FindByToken(sessionToken, cancellationToken).ConfigureAwait(false);
        return session is not null
            && await _sessionStore.Remove(session.Subject, session.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task EndAll(string subject, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(subject);
        return _sessionStore.RemoveAll(subject, cancellationToken);
    }

    private async Task<UserSession?> FindByToken(string sessionToken, CancellationToken cancellationToken)
    {
        if (!SessionToken.TryParse(sessionToken, out var sessionId, out var secret))
        {
            return null;
        }

        var session = await _sessionStore.Find(sessionId, cancellationToken).ConfigureAwait(false);
        return session is not null && SecretValue.IsMatch(secret, session.SecretHash) ? session : null;
    }

    private async Task RecordUse(UserSession session, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        if (now - session.LastUsedAt < _sessionOptions.LastUsedUpdateInterval)
        {
            return;
        }

        await _sessionStore.RecordUse(session.Id, now, cancellationToken).ConfigureAwait(false);
    }
}
