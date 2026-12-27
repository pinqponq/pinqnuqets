using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace Pinqponq.Identity.Sessions;

/// <summary>
/// Refuses bearer settings that would accept the access token of an ended session: a scheme that is not a
/// registered JWT bearer scheme, or events that were replaced after the check was added.
/// </summary>
internal sealed class OpenSessionTokenCheckValidator(
    string authenticationScheme,
    IOptions<AuthenticationOptions> authenticationOptions) : IValidateOptions<JwtBearerOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtBearerOptions options)
    {
        if (name != authenticationScheme)
        {
            return ValidateOptionsResult.Skip;
        }

        var isJwtBearerScheme = authenticationOptions.Value.SchemeMap.TryGetValue(authenticationScheme, out var scheme)
            && typeof(JwtBearerHandler).IsAssignableFrom(scheme.HandlerType);
        if (!isJwtBearerScheme)
        {
            return ValidateOptionsResult.Fail(
                $"User sessions are registered for the authentication scheme '{authenticationScheme}', which is "
                + "not a registered JWT bearer scheme. Register it or pass the name of the scheme that validates the access tokens.");
        }

        return options.Events is OpenSessionTokenCheck && options.EventsType is null
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"The events of the authentication scheme '{authenticationScheme}' were replaced after user sessions "
                + "were registered, so ended sessions would be accepted. Set the events with Configure, not with PostConfigure.");
    }
}
