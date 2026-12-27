namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>An approval that the new device claimed.</summary>
/// <param name="Subject">The user who approved the request and is signed in on the new device.</param>
/// <param name="Client">The new device.</param>
public sealed record DevicePairingApproval(string Subject, SessionClient Client);
