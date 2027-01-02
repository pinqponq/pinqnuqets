using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Pinqponq.Identity.Sessions.Tests;

public sealed class UserSessionServiceTests
{
    private const string Subject = "user-1";
    private const string OtherSubject = "user-2";
    private static readonly SessionClient Client = new("Safari", "macOS");

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly InMemoryUserSessionStore _store = new();
    private readonly UserSessionOptions _options = new();
    private readonly UserSessionService _service;

    public UserSessionServiceTests() =>
        _service = new UserSessionService(_store, Options.Create(_options), _timeProvider);

    [Fact]
    public async Task Start_StoresTheClientAndNoRawToken()
    {
        var started = await _service.Start(Subject, Client);

        var stored = Assert.Single(_store.Sessions);
        Assert.Equal(Client, stored.Client);
        Assert.Equal(_timeProvider.GetUtcNow(), stored.CreatedAt);
        Assert.Equal(_timeProvider.GetUtcNow(), stored.LastUsedAt);
        Assert.DoesNotContain(stored.SecretHash, started.SessionToken, StringComparison.Ordinal);
        Assert.True(SessionToken.IsSessionToken(started.SessionToken));
    }

    [Fact]
    public async Task Authenticate_AcceptsTheSameTokenAgain_EvenAfterYears()
    {
        var started = await _service.Start(Subject, Client);
        await _service.Authenticate(started.SessionToken);
        _timeProvider.Advance(TimeSpan.FromDays(3650));

        var session = await _service.Authenticate(started.SessionToken);

        Assert.Equal(started.Session.Id, session?.Id);
    }

    [Fact]
    public async Task Authenticate_WithAnotherSecret_IsRefused()
    {
        var started = await _service.Start(Subject, Client);
        var otherStarted = await _service.Start(OtherSubject, Client);
        var forgedToken = started.SessionToken.Split('.')[0] + "." + otherStarted.SessionToken.Split('.')[1];

        Assert.Null(await _service.Authenticate(forgedToken));
        Assert.False(await _service.EndByToken(forgedToken));
        Assert.Equal(2, _store.Sessions.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("without-separator")]
    [InlineData("not-an-id.secret")]
    [InlineData("0123456789abcdef0123456789abcdef.")]
    [InlineData(".secret")]
    public async Task MalformedToken_IsRefusedWithoutALookup(string? token)
    {
        Assert.False(SessionToken.IsSessionToken(token));
        Assert.Null(await _service.Authenticate(token!));
        Assert.Equal(0, _store.LookupCount);
    }

    [Fact]
    public async Task Use_StoresTheLastUse_OnlyAfterTheInterval()
    {
        var started = await _service.Start(Subject, Client);

        _timeProvider.Advance(_options.LastUsedUpdateInterval - TimeSpan.FromSeconds(1));
        await _service.Use(started.Session.Id);
        Assert.Equal(0, _store.RecordUseCount);

        _timeProvider.Advance(TimeSpan.FromSeconds(1));
        await _service.Use(started.Session.Id);
        Assert.Equal(_timeProvider.GetUtcNow(), Assert.Single(_store.Sessions).LastUsedAt);
    }

    [Fact]
    public async Task Authenticate_StoresTheLastUse()
    {
        var started = await _service.Start(Subject, Client);
        _timeProvider.Advance(TimeSpan.FromDays(1));

        await _service.Authenticate(started.SessionToken);

        Assert.Equal(_timeProvider.GetUtcNow(), Assert.Single(_store.Sessions).LastUsedAt);
    }

    [Fact]
    public async Task List_ReturnsOnlyTheSubjectsSessions()
    {
        var started = await _service.Start(Subject, Client);
        await _service.Start(OtherSubject, Client);

        var sessions = await _service.List(Subject);

        Assert.Equal(started.Session.Id, Assert.Single(sessions).Id);
    }

    [Fact]
    public async Task End_OfAnotherSubjectsSession_ChangesNothing()
    {
        var started = await _service.Start(Subject, Client);

        Assert.False(await _service.End(OtherSubject, started.Session.Id));
        Assert.NotNull(await _service.Authenticate(started.SessionToken));
    }

    [Fact]
    public async Task EndedSession_IsRefused()
    {
        var started = await _service.Start(Subject, Client);

        Assert.True(await _service.End(Subject, started.Session.Id));

        Assert.Null(await _service.Authenticate(started.SessionToken));
        Assert.Null(await _service.Use(started.Session.Id));
        Assert.False(await _service.End(Subject, started.Session.Id));
    }

    [Fact]
    public async Task EndByToken_EndsOnlyThatSession()
    {
        var started = await _service.Start(Subject, Client);
        var otherStarted = await _service.Start(Subject, Client);

        Assert.True(await _service.EndByToken(started.SessionToken));

        Assert.Equal(otherStarted.Session.Id, Assert.Single(_store.Sessions).Id);
    }

    [Fact]
    public async Task EndAll_EndsOnlyTheSubjectsSessions()
    {
        await _service.Start(Subject, Client);
        await _service.Start(Subject, Client);
        await _service.Start(OtherSubject, Client);

        await _service.EndAll(Subject);

        Assert.Equal(OtherSubject, Assert.Single(_store.Sessions).Subject);
    }

    [Fact]
    public async Task SessionEndedWhileItIsUsed_StaysEnded()
    {
        var store = new InMemoryUserSessionStore();
        var options = Options.Create(new UserSessionOptions { LastUsedUpdateInterval = TimeSpan.Zero });
        var sessions = new UserSessionService(store, options, TimeProvider.System);
        var started = await sessions.Start("ending-user", new SessionClient("Firefox", "Linux"));
        store.BeforeRecordUse = () => store.Sessions.Clear();

        await sessions.Use(started.Session.Id);

        Assert.Empty(store.Sessions);
        Assert.Null(await sessions.Use(started.Session.Id));
    }

    [Fact]
    public void MissingDependencies_AreRefusedByName()
    {
        var options = Options.Create(_options);

        Assert.Throws<ArgumentNullException>(
            "sessionStore", () => new UserSessionService(null!, options, _timeProvider));
        Assert.Throws<ArgumentNullException>(
            "sessionOptions", () => new UserSessionService(_store, null!, _timeProvider));
        Assert.Throws<ArgumentNullException>(
            "timeProvider", () => new UserSessionService(_store, options, null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task EmptySubject_IsRefused(string? subject)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.Start(subject!, Client));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.List(subject!));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.End(subject!, Guid.NewGuid()));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.EndAll(subject!));
        Assert.Empty(_store.Sessions);
    }

    [Fact]
    public async Task Start_WithoutAClient_StoresNothing()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("client", () => _service.Start(Subject, null!));

        Assert.Empty(_store.Sessions);
    }
}
