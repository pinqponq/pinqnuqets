using Microsoft.Extensions.Options;

namespace Pinqponq.Identity.Sessions.Pairing;

internal sealed class DevicePairingOptionsValidator : IValidateOptions<DevicePairingOptions>
{
    public ValidateOptionsResult Validate(string? name, DevicePairingOptions options)
    {
        if (options.CodeLifetime <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail($"{nameof(DevicePairingOptions.CodeLifetime)} must be positive.");
        }

        if (options.ClaimWindow <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail($"{nameof(DevicePairingOptions.ClaimWindow)} must be positive.");
        }

        return ValidateOptionsResult.Success;
    }
}
