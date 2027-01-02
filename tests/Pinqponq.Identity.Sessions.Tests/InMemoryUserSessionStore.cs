namespace Pinqponq.Identity.Sessions.Tests;

internal sealed class InMemoryUserSessionStore : IUserSessionStore
{
    public List<UserSession> Sessions { get; } = [];

    public int LookupCount { get; private set; }

    public int RecordUseCount { get; private set; }

    public Action? BeforeRecordUse { get; set; }

    public Gate Gate { get; } = new();

    public Task Add(UserSession session, CancellationToken cancellationToken = default)
    {
        Sessions.Add(session);
        return Gate.Pass(nameof(Add));
    }

    public Task<UserSession?> Find(Guid sessionId, CancellationToken cancellationToken = default)
    {
        LookupCount++;
        return Gate.Pass(nameof(Find), Sessions.SingleOrDefault(session => session.Id == sessionId));
    }

    public Task<IReadOnlyList<UserSession>> List(string subject, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UserSession>>(
            Sessions.Where(session => session.Subject == subject)
                .OrderByDescending(session => session.LastUsedAt)
                .ToList());

    public Task RecordUse(Guid sessionId, DateTimeOffset usedAt, CancellationToken cancellationToken = default)
    {
        RecordUseCount++;
        BeforeRecordUse?.Invoke();
        var index = Sessions.FindIndex(session => session.Id == sessionId);
        if (index < 0)
        {
            return Task.CompletedTask;
        }

        var current = Sessions[index];
        Sessions[index] = new UserSession
        {
            Id = current.Id,
            Subject = current.Subject,
            SecretHash = current.SecretHash,
            Client = current.Client,
            CreatedAt = current.CreatedAt,
            LastUsedAt = usedAt,
        };
        return Gate.Pass(nameof(RecordUse));
    }

    public Task<bool> Remove(string subject, Guid sessionId, CancellationToken cancellationToken = default) =>
        Gate.Pass(nameof(Remove), Sessions.RemoveAll(session => session.Subject == subject && session.Id == sessionId) > 0);

    public Task RemoveAll(string subject, CancellationToken cancellationToken = default)
    {
        Sessions.RemoveAll(session => session.Subject == subject);
        return Task.CompletedTask;
    }
}
