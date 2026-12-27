using System.Diagnostics.CodeAnalysis;

namespace Pinqponq.Identity.Sessions;

/// <summary>
/// The token a client keeps for its session: the session id and a secret, separated by a dot. A refresh token of
/// Pinqponq.Identity never contains a dot, so one endpoint can accept both kinds.
/// </summary>
public static class SessionToken
{
    private const char Separator = '.';
    private const string SessionIdFormat = "N";

    /// <summary>
    /// Returns whether the value has the form of a session token. It does not check that the session exists.
    /// </summary>
    public static bool IsSessionToken([NotNullWhen(true)] string? value) => TryParse(value, out _, out _);

    internal static string Create(Guid sessionId, string secret) =>
        string.Concat(sessionId.ToString(SessionIdFormat), Separator.ToString(), secret);

    internal static bool TryParse(
        [NotNullWhen(true)] string? value,
        out Guid sessionId,
        [NotNullWhen(true)] out string? secret)
    {
        sessionId = Guid.Empty;
        secret = null;

        var separatorIndex = value?.IndexOf(Separator) ?? -1;
        if (value is null || separatorIndex < 0 || separatorIndex == value.Length - 1)
        {
            return false;
        }

        if (!Guid.TryParseExact(value[..separatorIndex], SessionIdFormat, out sessionId))
        {
            return false;
        }

        secret = value[(separatorIndex + 1)..];
        return true;
    }
}
