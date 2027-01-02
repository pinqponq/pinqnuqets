using Pinqponq.Identity.Sessions.Pairing;

namespace Pinqponq.Identity.Sessions.Tests;

internal sealed class InMemoryDevicePairingStore : IDevicePairingStore
{
    public List<DevicePairing> Pairings { get; } = [];

    /// <summary>When set, another claim takes the approval between the lookup and the claim.</summary>
    public bool LosesClaimRace { get; set; }

    public Gate Gate { get; } = new();

    public Task Add(DevicePairing pairing, CancellationToken cancellationToken = default)
    {
        Pairings.Add(pairing);
        return Gate.Pass(nameof(Add));
    }

    public Task<DevicePairing?> FindByCodeHash(string codeHash, CancellationToken cancellationToken = default) =>
        Gate.Pass(nameof(FindByCodeHash), Pairings.SingleOrDefault(pairing => pairing.CodeHash == codeHash));

    public Task<DevicePairing?> FindByClaimTokenHash(
        string claimTokenHash,
        CancellationToken cancellationToken = default) =>
        Gate.Pass(nameof(FindByClaimTokenHash), Pairings.SingleOrDefault(pairing => pairing.ClaimTokenHash == claimTokenHash));

    public Task<bool> TryDecide(DevicePairingDecision decision, CancellationToken cancellationToken = default)
    {
        var index = Pairings.FindIndex(pairing => pairing.CodeHash == decision.CodeHash
            && pairing.Status == DevicePairingStatus.Pending
            && pairing.ExpiresAt > decision.DecidedAt);
        if (index < 0)
        {
            return Task.FromResult(false);
        }

        Replace(index, decision.Status, decision.Subject, decision.ExpiresAt);
        return Task.FromResult(true);
    }

    public Task<bool> TryClaim(Guid pairingId, DateTimeOffset claimedAt, CancellationToken cancellationToken = default)
    {
        var index = Pairings.FindIndex(pairing => pairing.Id == pairingId
            && pairing.Status == DevicePairingStatus.Approved
            && pairing.ExpiresAt > claimedAt);
        if (index < 0 || LosesClaimRace)
        {
            return Task.FromResult(false);
        }

        Replace(index, DevicePairingStatus.Claimed, Pairings[index].Subject, Pairings[index].ExpiresAt);
        return Gate.Pass(nameof(TryClaim), true);
    }

    private void Replace(int index, DevicePairingStatus status, string? subject, DateTimeOffset expiresAt)
    {
        var current = Pairings[index];
        Pairings[index] = new DevicePairing
        {
            Id = current.Id,
            CodeHash = current.CodeHash,
            ClaimTokenHash = current.ClaimTokenHash,
            Client = current.Client,
            CreatedAt = current.CreatedAt,
            ExpiresAt = expiresAt,
            Status = status,
            Subject = subject,
        };
    }
}
