namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>State of a <see cref="DevicePairing"/>.</summary>
public enum DevicePairingStatus
{
    /// <summary>No device has decided yet.</summary>
    Pending = 0,

    /// <summary>A user approved the request and the new device has not used the approval yet.</summary>
    Approved = 1,

    /// <summary>A user rejected the request.</summary>
    Rejected = 2,

    /// <summary>The new device used the approval. It cannot be used again.</summary>
    Claimed = 3,
}
