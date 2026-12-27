namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>The decision of a signed-in device about a request.</summary>
/// <param name="CodeHash">Hash of the code of the request.</param>
/// <param name="Status">
/// <see cref="DevicePairingStatus.Approved"/> or <see cref="DevicePairingStatus.Rejected"/>.
/// </param>
/// <param name="Subject">The user who decided.</param>
/// <param name="DecidedAt">When the user decided (UTC).</param>
/// <param name="ExpiresAt">Until when the new device can ask for the decision (UTC).</param>
public sealed record DevicePairingDecision(
    string CodeHash,
    DevicePairingStatus Status,
    string Subject,
    DateTimeOffset DecidedAt,
    DateTimeOffset ExpiresAt);
