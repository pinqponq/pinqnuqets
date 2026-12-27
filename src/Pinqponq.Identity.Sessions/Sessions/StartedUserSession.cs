namespace Pinqponq.Identity.Sessions;

/// <summary>A session that was just opened, together with its token.</summary>
/// <param name="SessionToken">The raw token for the client. This is the only moment it is available.</param>
/// <param name="Session">The stored session.</param>
public sealed record StartedUserSession(string SessionToken, UserSession Session);
