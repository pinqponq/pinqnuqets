using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pinqponq.Identity.Sessions.DependencyInjection;
using Pinqponq.Identity.Sessions.Pairing;
using Xunit;

namespace Pinqponq.Identity.Sessions.Tests;

public sealed class ServiceRegistrationTests
{
    [Fact]
    public void MissingStores_AreReportedByName()
    {
        using var provider = new ServiceCollection()
            .AddPinqponqUserSessions()
            .AddPinqponqDevicePairing()
            .BuildServiceProvider();

        var sessionException = Assert.Throws<InvalidOperationException>(
            () => provider.GetRequiredService<IUserSessionService>());
        var pairingException = Assert.Throws<InvalidOperationException>(
            () => provider.GetRequiredService<IDevicePairingService>());

        Assert.Contains(nameof(IUserSessionStore), sessionException.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(IDevicePairingStore), pairingException.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RegisteredStores_GiveWorkingServices()
    {
        using var provider = new ServiceCollection()
            .AddPinqponqUserSessions()
            .AddPinqponqDevicePairing()
            .AddSingleton<IUserSessionStore, InMemoryUserSessionStore>()
            .AddSingleton<IDevicePairingStore, InMemoryDevicePairingStore>()
            .BuildServiceProvider();

        Assert.IsType<UserSessionService>(provider.GetRequiredService<IUserSessionService>());
        Assert.IsType<DevicePairingService>(provider.GetRequiredService<IDevicePairingService>());
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(-1, 60)]
    [InlineData(60, 0)]
    public void PairingTimesThatAreNotPositive_AreRefused(int codeLifetimeSeconds, int claimWindowSeconds)
    {
        using var provider = new ServiceCollection()
            .AddPinqponqDevicePairing(options =>
            {
                options.CodeLifetime = TimeSpan.FromSeconds(codeLifetimeSeconds);
                options.ClaimWindow = TimeSpan.FromSeconds(claimWindowSeconds);
            })
            .BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<DevicePairingOptions>>().Value);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    public void LastUsedUpdateInterval_MayBeZeroButNotNegative(int seconds, bool isValid)
    {
        using var provider = new ServiceCollection()
            .AddPinqponqUserSessions(options => options.LastUsedUpdateInterval = TimeSpan.FromSeconds(seconds))
            .BuildServiceProvider();

        var exception = Record.Exception(() => provider.GetRequiredService<IOptions<UserSessionOptions>>().Value);

        Assert.Equal(isValid, exception is null);
    }
}
