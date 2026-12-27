namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>Answer to the new device that asks whether its request was approved.</summary>
/// <param name="Outcome">What happened to the request.</param>
/// <param name="Approval">
/// Who to sign in on which device. Set only when <paramref name="Outcome"/> is
/// <see cref="DevicePairingOutcome.Approved"/>.
/// </param>
public sealed record DevicePairingClaim(DevicePairingOutcome Outcome, DevicePairingApproval? Approval = null);
