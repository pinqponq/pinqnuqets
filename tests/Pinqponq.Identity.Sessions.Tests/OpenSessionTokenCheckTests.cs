using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Pinqponq.Identity.DependencyInjection;
using Pinqponq.Identity.Jwt;
using Pinqponq.Identity.Sessions.DependencyInjection;
using Xunit;

namespace Pinqponq.Identity.Sessions.Tests;

/// <summary>Checks the access token of a session through a real HTTP pipeline.</summary>
public sealed class OpenSessionTokenCheckTests
{
    private const string Subject = "user-1";
    private static readonly SessionClient Client = new("Firefox", "Linux");

    private readonly InMemoryUserSessionStore _store = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EndedSession_IsRejectedOnItsNextRequest(bool mapInboundClaims)
    {
        using var host = await StartHost(bearerOptions => bearerOptions.MapInboundClaims = mapInboundClaims);
        var sessions = CreateSessionService(host);
        var started = await sessions.Start(Subject, Client);
        var accessToken = CreateAccessToken(host, SessionClaims.Create(started.Session.Id));

        Assert.Equal(HttpStatusCode.OK, await Call(host, accessToken));
        await sessions.End(Subject, started.Session.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, await Call(host, accessToken));
    }

    [Fact]
    public async Task TokenWithoutASession_IsAcceptedWithoutALookup()
    {
        using var host = await StartHost();

        Assert.Equal(HttpStatusCode.OK, await Call(host, CreateAccessToken(host)));
        Assert.Equal(0, _store.LookupCount);
    }

    [Fact]
    public async Task TokenWithAMalformedSessionId_IsRejected()
    {
        using var host = await StartHost();
        var accessToken = CreateAccessToken(host, new Claim(SessionClaims.SessionId, "not-an-id"));

        Assert.Equal(HttpStatusCode.Unauthorized, await Call(host, accessToken));
    }

    [Fact]
    public async Task EventsOfTheApplication_StillRun()
    {
        var applicationCheckCount = 0;
        using var host = await StartHost(bearerOptions => bearerOptions.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                applicationCheckCount++;
                context.Fail("Refused by the application.");
                return Task.CompletedTask;
            },
        });

        Assert.Equal(HttpStatusCode.Unauthorized, await Call(host, CreateAccessToken(host)));
        Assert.Equal(1, applicationCheckCount);
    }

    public static TheoryData<string> AcceptingEvents => ["override", "success", "new principal"];

    [Theory]
    [MemberData(nameof(AcceptingEvents))]
    public async Task EventsOfTheApplication_CannotAcceptAnEndedSession(string kind)
    {
        using var host = await StartHost(bearerOptions => bearerOptions.Events = kind switch
        {
            "override" => new EventsWithoutBaseCall(),
            "success" => new JwtBearerEvents
            {
                OnTokenValidated = context =>
                {
                    context.Success();
                    return Task.CompletedTask;
                },
            },
            _ => new JwtBearerEvents
            {
                OnTokenValidated = context =>
                {
                    context.Principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", Subject)], "test"));
                    return Task.CompletedTask;
                },
            },
        });
        var sessions = CreateSessionService(host);
        var started = await sessions.Start(Subject, Client);
        var accessToken = CreateAccessToken(host, SessionClaims.Create(started.Session.Id));
        Assert.Equal(HttpStatusCode.OK, await Call(host, accessToken));

        await sessions.End(Subject, started.Session.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, await Call(host, accessToken));
    }

    [Fact]
    public async Task OtherEventsOfTheApplication_StillRun()
    {
        var calledEvents = new List<string>();
        using var host = await StartHost(bearerOptions => bearerOptions.Events = new JwtBearerEvents
        {
            OnMessageReceived = _ => Record("message"),
            OnAuthenticationFailed = _ => Record("failed"),
            OnChallenge = _ => Record("challenge"),
            OnForbidden = _ => Record("forbidden"),
        });

        await Call(host, "not-a-token");
        await Call(host, CreateAccessToken(host), "/forbidden");

        Assert.Equal(["message", "failed", "challenge", "message", "forbidden"], calledEvents);

        Task Record(string calledEvent)
        {
            calledEvents.Add(calledEvent);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task HandlersSetInALaterPostConfigure_Run()
    {
        var calledEvents = new List<string>();
        using var host = await StartHost(configureServices: services => services.PostConfigure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme,
            bearerOptions =>
            {
                bearerOptions.Events.OnMessageReceived = _ => Record("message");
                bearerOptions.Events.OnTokenValidated = context =>
                {
                    context.Fail("refused by the application");
                    return Record("validated");
                };
                bearerOptions.Events.OnAuthenticationFailed = _ => Record("failed");
                bearerOptions.Events.OnChallenge = _ => Record("challenge");
            }));

        Assert.Equal(HttpStatusCode.Unauthorized, await Call(host, CreateAccessToken(host)));
        await Call(host, "not-a-token");

        Assert.Equal(["message", "validated", "challenge", "message", "failed", "challenge"], calledEvents);

        Task Record(string calledEvent)
        {
            calledEvents.Add(calledEvent);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task SchemeOfAnotherHandler_StopsTheStart()
    {
        const string PolicyScheme = "Policy";

        await Assert.ThrowsAsync<OptionsValidationException>(() => StartHost(configureServices: services =>
        {
            services.AddAuthentication().AddPolicyScheme(
                PolicyScheme, null, policyOptions => policyOptions.ForwardDefault = JwtBearerDefaults.AuthenticationScheme);
            services.AddPinqponqUserSessions(authenticationScheme: PolicyScheme);
        }));
    }

    [Fact]
    public async Task RegisteringTwice_LooksUpTheSessionOnce()
    {
        using var host = await StartHost(configureServices: services => services.AddPinqponqUserSessions());
        var started = await CreateSessionService(host).Start(Subject, Client);

        Assert.Equal(HttpStatusCode.OK, await Call(host, CreateAccessToken(host, SessionClaims.Create(started.Session.Id))));
        Assert.Equal(1, _store.LookupCount);
    }

    [Fact]
    public async Task UnknownScheme_StopsTheStart()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => StartHost(
            configureServices: services => services.AddPinqponqUserSessions(authenticationScheme: "Missing")));

        Assert.Contains("Missing", exception.Message, StringComparison.Ordinal);
        Assert.Contains("not a registered JWT bearer scheme", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CustomScheme_IsChecked()
    {
        const string CustomScheme = "Custom";
        using var host = await StartHost(configureServices: services =>
        {
            services.AddAuthentication().AddJwtBearer(CustomScheme, _ => { });
            services.AddPinqponqUserSessions(authenticationScheme: CustomScheme);
        });

        var bearerOptions = host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(CustomScheme);

        Assert.IsType<OpenSessionTokenCheck>(bearerOptions.Events);
    }

    [Fact]
    public async Task EventsReplacedAfterTheRegistration_StopTheStart()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => StartHost(
            configureServices: services => services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                bearerOptions => bearerOptions.Events = new JwtBearerEvents())));

        Assert.Contains(
            $"authentication scheme '{JwtBearerDefaults.AuthenticationScheme}' were replaced",
            exception.Message,
            StringComparison.Ordinal);
        Assert.Contains("not with PostConfigure", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EventsType_StopsTheStart()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => StartHost(bearerOptions => bearerOptions.EventsType = typeof(JwtBearerEvents)));

        Assert.Contains(nameof(JwtBearerOptions.EventsType), exception.Message, StringComparison.Ordinal);
        Assert.Contains("Set JwtBearerOptions.Events instead", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SessionClaims.SessionId)]
    [InlineData(ClaimTypes.Sid)]
    public void HasSession_KnowsBothClaimNames(string claimType)
    {
        var sessionPrincipal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(claimType, "any")]));

        Assert.True(SessionClaims.HasSession(sessionPrincipal));
        Assert.False(SessionClaims.HasSession(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Fact]
    public async Task ForbiddenHandlerSetInALaterPostConfigure_Runs()
    {
        var forbiddenCount = 0;
        using var host = await StartHost(configureServices: services => services.PostConfigure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme,
            bearerOptions => bearerOptions.Events.OnForbidden = _ =>
            {
                forbiddenCount++;
                return Task.CompletedTask;
            }));

        Assert.Equal(HttpStatusCode.Forbidden, await Call(host, CreateAccessToken(host), "/forbidden"));
        Assert.Equal(1, forbiddenCount);
    }

    [Fact]
    public void SessionClaim_HoldsTheIdWithoutDashes()
    {
        var sessionId = Guid.NewGuid();

        var claim = SessionClaims.Create(sessionId);

        Assert.Equal(SessionClaims.SessionId, claim.Type);
        Assert.Equal(sessionId.ToString("N"), claim.Value);
    }

    [Fact]
    public void HasSession_WithoutAPrincipal_IsRefused() =>
        Assert.Throws<ArgumentNullException>("principal", () => SessionClaims.HasSession(null!));

    [Fact]
    public void RegisteredClaimName_IsReadBeforeTheRenamedOne()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Sid, "renamed"), new Claim(SessionClaims.SessionId, "registered")]));

        Assert.Equal("registered", SessionClaims.FindSessionId(principal));
    }

    [Fact]
    public async Task ValidationWithoutAPrincipal_LooksUpNoSession()
    {
        var bearerOptions = new JwtBearerOptions();
        OpenSessionTokenCheck.AddTo(bearerOptions);
        var context = new TokenValidatedContext(
            new DefaultHttpContext(),
            new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler)),
            bearerOptions);

        await bearerOptions.Events.TokenValidated(context);

        Assert.Null(context.Result);
        Assert.Equal(0, _store.LookupCount);
    }

    private async Task<IHost> StartHost(
        Action<JwtBearerOptions>? configureBearer = null,
        Action<IServiceCollection>? configureServices = null) =>
        await new HostBuilder()
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddAuthorization();
                    services.AddPinqponqIdentity(options =>
                    {
                        options.Issuer = "issuer";
                        options.Audience = "audience";
                        options.SymmetricKey = new string('k', 32);
                    });
                    // Registered before the bearer settings, so the check may not depend on the order.
                    services.AddPinqponqUserSessions();
                    services.AddPinqponqJwtBearer();
                    services.Configure<JwtBearerOptions>(
                        JwtBearerDefaults.AuthenticationScheme,
                        bearerOptions => configureBearer?.Invoke(bearerOptions));
                    services.AddSingleton<IUserSessionStore>(_store);
                    configureServices?.Invoke(services);
                })
                .Configure(application =>
                {
                    application.UseRouting();
                    application.UseAuthentication();
                    application.UseAuthorization();
                    application.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/", () => Results.Ok()).RequireAuthorization();
                        endpoints.MapGet("/forbidden", () => Results.Ok())
                            .RequireAuthorization(policy => policy.RequireClaim("missing"));
                    });
                }))
            .StartAsync();

    private static IUserSessionService CreateSessionService(IHost host) =>
        host.Services.CreateScope().ServiceProvider.GetRequiredService<IUserSessionService>();

    private static string CreateAccessToken(IHost host, params Claim[] sessionClaims) =>
        host.Services.GetRequiredService<IJwtTokenGenerator>()
            .GenerateToken([new Claim("sub", Subject), .. sessionClaims]);

    private static async Task<HttpStatusCode> Call(IHost host, string accessToken, string path = "/")
    {
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.GetAsync(path);
        return response.StatusCode;
    }

    private sealed class EventsWithoutBaseCall : JwtBearerEvents
    {
        public override Task TokenValidated(TokenValidatedContext context) => Task.CompletedTask;
    }
}
