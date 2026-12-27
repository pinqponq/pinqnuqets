using Microsoft.Extensions.Options;

namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>Default <see cref="IDevicePairingService"/>.</summary>
public sealed class DevicePairingService : IDevicePairingService
{
    private readonly IDevicePairingStore _pairingStore;
    private readonly DevicePairingOptions _pairingOptions;
    private readonly TimeProvider _timeProvider;

    public DevicePairingService(
        IDevicePairingStore pairingStore,
        IOptions<DevicePairingOptions> pairingOptions,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(pairingStore);
        ArgumentNullException.ThrowIfNull(pairingOptions);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _pairingStore = pairingStore;
        _pairingOptions = pairingOptions.Value;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<StartedDevicePairing> Start(SessionClient client, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);

        var code = SecretValue.Generate();
        var claimToken = SecretValue.Generate();
        var codeHash = SecretValue.Hash(code);
        var claimTokenHash = SecretValue.Hash(claimToken);
        var now = _timeProvider.GetUtcNow();
        var expiresAt = now + _pairingOptions.CodeLifetime;
        var pairing = new DevicePairing
        {
            Id = Guid.NewGuid(),
            CodeHash = codeHash,
            ClaimTokenHash = claimTokenHash,
            Client = client,
            CreatedAt = now,
            ExpiresAt = expiresAt,
            Status = DevicePairingStatus.Pending,
        };
        await _pairingStore.Add(pairing, cancellationToken).ConfigureAwait(false);

        return new StartedDevicePairing(code, claimToken, expiresAt);
    }

    /// <inheritdoc />
    public async Task<DevicePairing?> FindPending(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        var pairing = await _pairingStore.FindByCodeHash(SecretValue.Hash(code), cancellationToken).ConfigureAwait(false);
        var isPending = pairing is { Status: DevicePairingStatus.Pending } && !IsExpired(pairing);
        return isPending ? pairing : null;
    }

    /// <inheritdoc />
    public Task<bool> Approve(string code, string subject, CancellationToken cancellationToken = default) =>
        Decide(code, DevicePairingStatus.Approved, subject, cancellationToken);

    /// <inheritdoc />
    public Task<bool> Reject(string code, string subject, CancellationToken cancellationToken = default) =>
        Decide(code, DevicePairingStatus.Rejected, subject, cancellationToken);

    /// <inheritdoc />
    public async Task<DevicePairingClaim> Claim(string claimToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(claimToken))
        {
            return new DevicePairingClaim(DevicePairingOutcome.Unavailable);
        }

        var pairing = await _pairingStore
            .FindByClaimTokenHash(SecretValue.Hash(claimToken), cancellationToken)
            .ConfigureAwait(false);
        if (pairing is null || IsExpired(pairing))
        {
            return new DevicePairingClaim(DevicePairingOutcome.Unavailable);
        }

        return pairing.Status switch
        {
            DevicePairingStatus.Pending => new DevicePairingClaim(DevicePairingOutcome.Pending),
            DevicePairingStatus.Rejected => new DevicePairingClaim(DevicePairingOutcome.Rejected),
            DevicePairingStatus.Approved => await ClaimApproval(pairing, cancellationToken).ConfigureAwait(false),
            _ => new DevicePairingClaim(DevicePairingOutcome.Unavailable),
        };
    }

    private async Task<DevicePairingClaim> ClaimApproval(DevicePairing pairing, CancellationToken cancellationToken)
    {
        var subject = pairing.Subject ?? throw new InvalidOperationException(
            $"The {nameof(IDevicePairingStore)} returned an approved request without the user who approved it.");
        var isClaimed = await _pairingStore
            .TryClaim(pairing.Id, _timeProvider.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);
        return isClaimed
            ? new DevicePairingClaim(DevicePairingOutcome.Approved, new DevicePairingApproval(subject, pairing.Client))
            : new DevicePairingClaim(DevicePairingOutcome.Unavailable);
    }

    private Task<bool> Decide(
        string code,
        DevicePairingStatus status,
        string subject,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(subject);
        if (string.IsNullOrEmpty(code))
        {
            return Task.FromResult(false);
        }

        var decidedAt = _timeProvider.GetUtcNow();
        var decision = new DevicePairingDecision(
            SecretValue.Hash(code),
            status,
            subject,
            decidedAt,
            decidedAt + _pairingOptions.ClaimWindow);
        return _pairingStore.TryDecide(decision, cancellationToken);
    }

    private bool IsExpired(DevicePairing pairing) => _timeProvider.GetUtcNow() >= pairing.ExpiresAt;
}
