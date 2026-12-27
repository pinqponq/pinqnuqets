namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>A request that was just made, together with its two secrets.</summary>
/// <param name="Code">The code the new device shows, for example as a QR code. Anybody who sees it can read it.</param>
/// <param name="ClaimToken">
/// The secret the new device keeps for itself and claims the approval with. It must not be shown.
/// </param>
/// <param name="ExpiresAt">When the code stops being usable (UTC).</param>
public sealed record StartedDevicePairing(string Code, string ClaimToken, DateTimeOffset ExpiresAt);
