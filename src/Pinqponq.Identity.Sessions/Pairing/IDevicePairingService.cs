namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>
/// Signs in a new device with the approval of a signed-in device. The new device starts a request and shows its code,
/// the signed-in device reads the code and decides, and the new device claims the approval once.
/// </summary>
public interface IDevicePairingService
{
    /// <summary>Starts a request for a new device.</summary>
    Task<StartedDevicePairing> Start(SessionClient client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the request of a code while it waits for a decision, so the user can see which device asks.
    /// Returns <see langword="null"/> when the code is unknown, expired or already decided.
    /// </summary>
    Task<DevicePairing?> FindPending(string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Approves the request for the subject. Returns <see langword="false"/> when the code is unknown, expired or
    /// already decided.
    /// </summary>
    Task<bool> Approve(string code, string subject, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rejects the request. Returns <see langword="false"/> when the code is unknown, expired or already decided.
    /// </summary>
    Task<bool> Reject(string code, string subject, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks for the decision with the claim token of the new device. Only the first claim after an approval gets
    /// <see cref="DevicePairingOutcome.Approved"/>; sign the user in then.
    /// </summary>
    Task<DevicePairingClaim> Claim(string claimToken, CancellationToken cancellationToken = default);
}
