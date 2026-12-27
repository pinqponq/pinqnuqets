namespace Pinqponq.Identity.Sessions.Pairing;

/// <summary>Configuration of <see cref="IDevicePairingService"/>.</summary>
public sealed class DevicePairingOptions
{
    /// <summary>How long a code can be approved or rejected. Defaults to 2 minutes.</summary>
    public TimeSpan CodeLifetime { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How long the new device can ask for the decision after it was made. It starts at the decision, so a code that
    /// is approved in its last second still signs the device in. Defaults to 1 minute.
    /// </summary>
    public TimeSpan ClaimWindow { get; set; } = TimeSpan.FromMinutes(1);
}
