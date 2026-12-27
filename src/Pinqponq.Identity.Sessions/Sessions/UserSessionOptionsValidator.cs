using Microsoft.Extensions.Options;

namespace Pinqponq.Identity.Sessions;

internal sealed class UserSessionOptionsValidator : IValidateOptions<UserSessionOptions>
{
    public ValidateOptionsResult Validate(string? name, UserSessionOptions options) =>
        options.LastUsedUpdateInterval < TimeSpan.Zero
            ? ValidateOptionsResult.Fail($"{nameof(UserSessionOptions.LastUsedUpdateInterval)} must not be negative.")
            : ValidateOptionsResult.Success;
}
