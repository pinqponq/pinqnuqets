namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>
/// Persistence of device pairings. The consuming application implements it; this package ships no store.
/// </summary>
public interface IDevicePairingStore
{
    /// <summary>Stores a new request.</summary>
    Task Add(DevicePairing pairing, CancellationToken cancellationToken = default);

    /// <summary>Returns the request with this code, or <see langword="null"/> when there is none.</summary>
    Task<DevicePairing?> FindByCodeHash(string codeHash, CancellationToken cancellationToken = default);

    /// <summary>Returns the request with this claim token, or <see langword="null"/> when there is none.</summary>
    Task<DevicePairing?> FindByClaimTokenHash(string claimTokenHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the decision when the request is still <see cref="DevicePairingStatus.Pending"/> and not expired at
    /// <see cref="DevicePairingDecision.DecidedAt"/>, and returns whether it did. The check and the change must be
    /// one atomic step, so two simultaneous decisions cannot both succeed.
    /// </summary>
    Task<bool> TryDecide(DevicePairingDecision decision, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves the request from <see cref="DevicePairingStatus.Approved"/> to
    /// <see cref="DevicePairingStatus.Claimed"/> when it is not expired at <paramref name="claimedAt"/>, and returns
    /// whether it did. The check and the change must be one atomic step, so an approval is used at most once.
    /// </summary>
    Task<bool> TryClaim(Guid pairingId, DateTimeOffset claimedAt, CancellationToken cancellationToken = default);
}
