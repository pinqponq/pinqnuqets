namespace Pinqponq.Identity.Sessions;

/// <summary>
/// Describes the device or browser a session belongs to, so the user can recognize it in a list.
/// </summary>
/// <param name="Name">The client's name, such as a browser name. <see langword="null"/> when it is not known.</param>
/// <param name="Platform">The client's operating system. <see langword="null"/> when it is not known.</param>
public sealed record SessionClient(string? Name, string? Platform);
