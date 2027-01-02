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
        Assert.Contains(nameof(IUserSessionService), sessionException.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(IDevicePairingService), pairingException.Message, StringComparison.Ordinal);
        Assert.Contains(
            "services.AddScoped<IUserSessionStore, MyStore>()", sessionException.Message, StringComparison.Ordinal);
        Assert.Contains(
            "services.AddScoped<IDevicePairingStore, MyStore>()", pairingException.Message, StringComparison.Ordinal);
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

    // Each registration is tested alone, because either one would otherwise register the clock for the other.
    [Fact]
    public void UserSessionsAlone_GiveAWorkingService()
    {
        using var provider = new ServiceCollection()
            .AddPinqponqUserSessions()
            .AddSingleton<IUserSessionStore, InMemoryUserSessionStore>()
            .BuildServiceProvider();

        Assert.IsType<UserSessionService>(provider.GetRequiredService<IUserSessionService>());
    }

    [Fact]
    public void DevicePairingAlone_GivesAWorkingService()
    {
        using var provider = new ServiceCollection()
            .AddPinqponqDevicePairing()
            .AddSingleton<IDevicePairingStore, InMemoryDevicePairingStore>()
            .BuildServiceProvider();

        Assert.IsType<DevicePairingService>(provider.GetRequiredService<IDevicePairingService>());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void BlankAuthenticationScheme_IsRefused(string authenticationScheme)
    {
        var exception = Assert.Throws<ArgumentException>(
            () => new ServiceCollection().AddPinqponqUserSessions(authenticationScheme: authenticationScheme));

        Assert.Equal(nameof(authenticationScheme), exception.ParamName);
    }

    [Theory]
    [InlineData(0, 60, nameof(DevicePairingOptions.CodeLifetime))]
    [InlineData(60, 0, nameof(DevicePairingOptions.ClaimWindow))]
    public void RefusedPairingTime_IsNamed(int codeLifetimeSeconds, int claimWindowSeconds, string optionName)
    {
        using var provider = new ServiceCollection()
            .AddPinqponqDevicePairing(options =>
            {
                options.CodeLifetime = TimeSpan.FromSeconds(codeLifetimeSeconds);
                options.ClaimWindow = TimeSpan.FromSeconds(claimWindowSeconds);
            })
            .BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<DevicePairingOptions>>().Value);

        Assert.Contains(optionName, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusedLastUsedUpdateInterval_IsNamed()
    {
        using var provider = new ServiceCollection()
            .AddPinqponqUserSessions(options => options.LastUsedUpdateInterval = TimeSpan.FromSeconds(-1))
            .BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<UserSessionOptions>>().Value);

        Assert.Contains(
            nameof(UserSessionOptions.LastUsedUpdateInterval), exception.Message, StringComparison.Ordinal);
    }
}
