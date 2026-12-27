using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Pinqponq.Identity.Sessions.Pairing;

namespace Pinqponq.Identity.Sessions.DependencyInjection;

/// <summary>Registration helpers for user sessions and device pairing.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IUserSessionService"/> and makes the JWT bearer scheme reject an access token whose
    /// session was ended. The application registers its own <see cref="IUserSessionStore"/>. Call it in every service
    /// that accepts the access tokens. The host does not start when that is not a JWT bearer scheme or skips the check.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optionally configures <see cref="UserSessionOptions"/>.</param>
    /// <param name="authenticationScheme">The JWT bearer scheme that validates the access tokens.</param>
    public static IServiceCollection AddPinqponqUserSessions(
        this IServiceCollection services,
        Action<UserSessionOptions>? configure = null,
        string authenticationScheme = JwtBearerDefaults.AuthenticationScheme)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(authenticationScheme);

        AddOptions<UserSessionOptions, UserSessionOptionsValidator>(services, configure);
        services.TryAddSingleton(TimeProvider.System);
        // A factory, so a missing store is reported with the registration to add.
        services.TryAddScoped<IUserSessionService>(serviceProvider => new UserSessionService(
            GetRequiredStore<IUserSessionStore, IUserSessionService>(serviceProvider),
            serviceProvider.GetRequiredService<IOptions<UserSessionOptions>>(),
            serviceProvider.GetRequiredService<TimeProvider>()));
        // PostConfigure runs after the application's own bearer settings, so events set there are kept.
        services.PostConfigure<JwtBearerOptions>(authenticationScheme, OpenSessionTokenCheck.AddTo);
        services.AddSingleton<IValidateOptions<JwtBearerOptions>>(serviceProvider => new OpenSessionTokenCheckValidator(
            authenticationScheme,
            serviceProvider.GetRequiredService<IOptions<AuthenticationOptions>>()));
        services.AddOptions<JwtBearerOptions>(authenticationScheme).ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Registers <see cref="IDevicePairingService"/>. The application registers its own
    /// <see cref="IDevicePairingStore"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optionally configures <see cref="DevicePairingOptions"/>.</param>
    public static IServiceCollection AddPinqponqDevicePairing(
        this IServiceCollection services,
        Action<DevicePairingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        AddOptions<DevicePairingOptions, DevicePairingOptionsValidator>(services, configure);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IDevicePairingService>(serviceProvider => new DevicePairingService(
            GetRequiredStore<IDevicePairingStore, IDevicePairingService>(serviceProvider),
            serviceProvider.GetRequiredService<IOptions<DevicePairingOptions>>(),
            serviceProvider.GetRequiredService<TimeProvider>()));

        return services;
    }

    private static void AddOptions<TOptions, TValidator>(IServiceCollection services, Action<TOptions>? configure)
        where TOptions : class
        where TValidator : class, IValidateOptions<TOptions>
    {
        var optionsBuilder = services.AddOptions<TOptions>().ValidateOnStart();
        if (configure is not null)
        {
            optionsBuilder.Configure(configure);
        }

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<TOptions>, TValidator>());
    }

    private static TStore GetRequiredStore<TStore, TService>(IServiceProvider serviceProvider)
        where TStore : class =>
        serviceProvider.GetService<TStore>() ?? throw new InvalidOperationException(
            $"{typeof(TService).Name} needs an {typeof(TStore).Name}, which this package does not provide. "
            + $"Register the application's own storage, for example services.AddScoped<{typeof(TStore).Name}, MyStore>().");
}
