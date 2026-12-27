namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>
/// A request of a new device to sign in, waiting for the decision of a signed-in device.
/// </summary>
public sealed class DevicePairing
{
    /// <summary>Identifies the request in the store.</summary>
    public required Guid Id { get; init; }

    /// <summary>Hash of the code that the new device shows. The raw code is never stored.</summary>
    public required string CodeHash { get; init; }

    /// <summary>Hash of the secret that only the new device knows. The raw secret is never stored.</summary>
    public required string ClaimTokenHash { get; init; }

    /// <summary>The device that wants to sign in.</summary>
    public required SessionClient Client { get; init; }

    /// <summary>When the request was made (UTC).</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>When the request stops being usable (UTC). A decision sets it to the end of the claim window.</summary>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>Where the request stands.</summary>
    public required DevicePairingStatus Status { get; init; }

    /// <summary>The user who approved or rejected the request. <see langword="null"/> until then.</summary>
    public string? Subject { get; init; }
}
