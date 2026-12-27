namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>Result of <see cref="IDevicePairingService.Claim"/>.</summary>
public enum DevicePairingOutcome
{
    /// <summary>No device has decided yet. The new device asks again later.</summary>
    Pending = 0,

    /// <summary>The request was approved. Exactly one claim gets this answer.</summary>
    Approved = 1,

    /// <summary>The request was rejected.</summary>
    Rejected = 2,

    /// <summary>The request expired, was already claimed or never existed. The new device needs a new one.</summary>
    Unavailable = 3,
}
