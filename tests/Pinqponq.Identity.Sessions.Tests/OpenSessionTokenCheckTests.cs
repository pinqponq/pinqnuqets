using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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

    [Fact]
    public async Task EventsType_IsRefused()
    {
        using var host = await StartHost(bearerOptions => bearerOptions.EventsType = typeof(JwtBearerEvents));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Call(host, CreateAccessToken(host)));

        Assert.Contains(nameof(JwtBearerOptions.EventsType), exception.Message, StringComparison.Ordinal);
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

    private async Task<IHost> StartHost(Action<JwtBearerOptions>? configureBearer = null) =>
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
                })
                .Configure(application =>
                {
                    application.UseRouting();
                    application.UseAuthentication();
                    application.UseAuthorization();
                    application.UseEndpoints(endpoints =>
                        endpoints.MapGet("/", () => Results.Ok()).RequireAuthorization());
                }))
            .StartAsync();

    private static IUserSessionService CreateSessionService(IHost host) =>
        host.Services.CreateScope().ServiceProvider.GetRequiredService<IUserSessionService>();

    private static string CreateAccessToken(IHost host, params Claim[] sessionClaims) =>
        host.Services.GetRequiredService<IJwtTokenGenerator>()
            .GenerateToken([new Claim("sub", Subject), .. sessionClaims]);

    private static async Task<HttpStatusCode> Call(IHost host, string accessToken)
    {
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.GetAsync("/");
        return response.StatusCode;
    }
}
