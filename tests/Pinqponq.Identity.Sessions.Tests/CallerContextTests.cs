using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pinqponq.Identity.Sessions.Pairing;
using Xunit;

namespace Pinqponq.Identity.Sessions.Tests;

/// <summary>
/// A library must not resume on the synchronization context of its caller: a caller that blocks on that context
/// would deadlock. Each test holds one call open, so that the code under test really has to resume.
/// </summary>
public sealed class CallerContextTests
{
    private const string Subject = "user-1";
    private static readonly SessionClient Client = new("Edge", "Windows");
    private static readonly AuthenticationScheme Scheme =
        new(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));

    private readonly InMemoryUserSessionStore _sessionStore = new();
    private readonly InMemoryDevicePairingStore _pairingStore = new();
    private readonly UserSessionService _sessions;
    private readonly DevicePairingService _pairings;

    public CallerContextTests()
    {
        var sessionOptions = new UserSessionOptions { LastUsedUpdateInterval = TimeSpan.Zero };
        _sessions = new UserSessionService(_sessionStore, Options.Create(sessionOptions), TimeProvider.System);
        _pairings = new DevicePairingService(
            _pairingStore, Options.Create(new DevicePairingOptions()), TimeProvider.System);
    }

    [Fact]
    public async Task StartingASession_DoesNotResumeOnTheCaller()
    {
        _sessionStore.Gate.HeldOperation = nameof(IUserSessionStore.Add);

        await AssertNoResumeOnTheCaller(() => _sessions.Start(Subject, Client), _sessionStore.Gate);
    }

    [Theory]
    [InlineData(nameof(IUserSessionStore.Find))]
    [InlineData(nameof(IUserSessionStore.RecordUse))]
    public async Task UsingASession_DoesNotResumeOnTheCaller(string heldOperation)
    {
        var started = await _sessions.Start(Subject, Client);
        _sessionStore.Gate.HeldOperation = heldOperation;

        await AssertNoResumeOnTheCaller(() => _sessions.Use(started.Session.Id), _sessionStore.Gate);
    }

    [Theory]
    [InlineData(nameof(IUserSessionStore.Find))]
    [InlineData(nameof(IUserSessionStore.RecordUse))]
    public async Task AuthenticatingASession_DoesNotResumeOnTheCaller(string heldOperation)
    {
        var started = await _sessions.Start(Subject, Client);
        _sessionStore.Gate.HeldOperation = heldOperation;

        await AssertNoResumeOnTheCaller(() => _sessions.Authenticate(started.SessionToken), _sessionStore.Gate);
    }

    [Theory]
    [InlineData(nameof(IUserSessionStore.Find))]
    [InlineData(nameof(IUserSessionStore.Remove))]
    public async Task EndingASessionByToken_DoesNotResumeOnTheCaller(string heldOperation)
    {
        var started = await _sessions.Start(Subject, Client);
        _sessionStore.Gate.HeldOperation = heldOperation;

        await AssertNoResumeOnTheCaller(() => _sessions.EndByToken(started.SessionToken), _sessionStore.Gate);
    }

    [Fact]
    public async Task StartingAPairing_DoesNotResumeOnTheCaller()
    {
        _pairingStore.Gate.HeldOperation = nameof(IDevicePairingStore.Add);

        await AssertNoResumeOnTheCaller(() => _pairings.Start(Client), _pairingStore.Gate);
    }

    [Fact]
    public async Task ReadingAPendingPairing_DoesNotResumeOnTheCaller()
    {
        var started = await _pairings.Start(Client);
        _pairingStore.Gate.HeldOperation = nameof(IDevicePairingStore.FindByCodeHash);

        await AssertNoResumeOnTheCaller(() => _pairings.FindPending(started.Code), _pairingStore.Gate);
    }

    [Theory]
    [InlineData(nameof(IDevicePairingStore.FindByClaimTokenHash))]
    [InlineData(nameof(IDevicePairingStore.TryClaim))]
    public async Task ClaimingAPairing_DoesNotResumeOnTheCaller(string heldOperation)
    {
        var started = await _pairings.Start(Client);
        await _pairings.Approve(started.Code, Subject);
        _pairingStore.Gate.HeldOperation = heldOperation;

        await AssertNoResumeOnTheCaller(() => _pairings.Claim(started.ClaimToken), _pairingStore.Gate);
    }

    /// <summary>The handlers of the application run first, then the handlers set on the check itself.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BearerEvents_DoNotResumeOnTheCaller(bool isHandlerSetAfterTheCheck)
    {
        var raisedEvents = new (string Name, Func<JwtBearerOptions, HttpContext, Task> Raise)[]
        {
            (nameof(JwtBearerEvents.AuthenticationFailed), (options, http) =>
                options.Events.AuthenticationFailed(new AuthenticationFailedContext(http, Scheme, options))),
            (nameof(JwtBearerEvents.Forbidden), (options, http) =>
                options.Events.Forbidden(new ForbiddenContext(http, Scheme, options))),
            (nameof(JwtBearerEvents.MessageReceived), (options, http) =>
                options.Events.MessageReceived(new MessageReceivedContext(http, Scheme, options))),
            (nameof(JwtBearerEvents.Challenge), (options, http) =>
                options.Events.Challenge(
                    new JwtBearerChallengeContext(http, Scheme, options, new AuthenticationProperties()))),
            (nameof(JwtBearerEvents.TokenValidated), (options, http) =>
                options.Events.TokenValidated(new TokenValidatedContext(http, Scheme, options))),
        };

        foreach (var raisedEvent in raisedEvents)
        {
            var gate = new Gate { HeldOperation = raisedEvent.Name };
            var bearerOptions = new JwtBearerOptions { Events = new JwtBearerEvents() };
            if (!isHandlerSetAfterTheCheck)
            {
                SetHandlers(bearerOptions.Events, gate);
            }

            OpenSessionTokenCheck.AddTo(bearerOptions);
            if (isHandlerSetAfterTheCheck)
            {
                SetHandlers(bearerOptions.Events, gate);
            }

            await AssertNoResumeOnTheCaller(() => raisedEvent.Raise(bearerOptions, new DefaultHttpContext()), gate);
        }
    }

    [Fact]
    public async Task SessionLookupOfATokenCheck_DoesNotResumeOnTheCaller()
    {
        var started = await _sessions.Start(Subject, Client);
        _sessionStore.Gate.HeldOperation = nameof(IUserSessionStore.Find);
        using var provider = new ServiceCollection().AddSingleton<IUserSessionService>(_sessions).BuildServiceProvider();
        var bearerOptions = new JwtBearerOptions();
        OpenSessionTokenCheck.AddTo(bearerOptions);
        var context = new TokenValidatedContext(
            new DefaultHttpContext { RequestServices = provider }, Scheme, bearerOptions)
        {
            Principal = new ClaimsPrincipal(
                new ClaimsIdentity([SessionClaims.Create(started.Session.Id)])),
        };

        await AssertNoResumeOnTheCaller(() => bearerOptions.Events.TokenValidated(context), _sessionStore.Gate);
    }

    private static void SetHandlers(JwtBearerEvents events, Gate gate)
    {
        events.OnAuthenticationFailed = _ => gate.Pass(nameof(JwtBearerEvents.AuthenticationFailed));
        events.OnForbidden = _ => gate.Pass(nameof(JwtBearerEvents.Forbidden));
        events.OnMessageReceived = _ => gate.Pass(nameof(JwtBearerEvents.MessageReceived));
        events.OnChallenge = _ => gate.Pass(nameof(JwtBearerEvents.Challenge));
        events.OnTokenValidated = _ => gate.Pass(nameof(JwtBearerEvents.TokenValidated));
    }

    private static async Task AssertNoResumeOnTheCaller(Func<Task> call, Gate gate)
    {
        var callerContext = new RecordingSynchronizationContext();
        var previousContext = SynchronizationContext.Current;
        Task pendingCall;
        SynchronizationContext.SetSynchronizationContext(callerContext);
        try
        {
            pendingCall = call();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        Assert.False(pendingCall.IsCompleted);
        gate.Release();
        await pendingCall;

        Assert.Equal(0, callerContext.PostCount);
    }

    private sealed class RecordingSynchronizationContext : SynchronizationContext
    {
        private int _postCount;

        public int PostCount => Volatile.Read(ref _postCount);

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref _postCount);
            base.Post(d, state);
        }
    }
}
