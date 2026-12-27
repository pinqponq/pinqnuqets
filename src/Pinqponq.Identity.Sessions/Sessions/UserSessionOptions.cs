namespace Pinqponq.Identity.Sessions;

/// <summary>Configuration of <see cref="IUserSessionService"/>.</summary>
public sealed class UserSessionOptions
{
    /// <summary>
    /// A use is stored only when the stored <see cref="UserSession.LastUsedAt"/> is at least this old, so a busy
    /// client does not cause a write per request. Defaults to 1 minute; zero stores every use.
    /// </summary>
    public TimeSpan LastUsedUpdateInterval { get; set; } = TimeSpan.FromMinutes(1);
}
