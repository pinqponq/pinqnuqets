# Pinqponq.Identity.Sessions

Two parts that work together or alone:

- **Device pairing:** a new device (for example a browser) shows a one-time code, a signed-in device (for example a
  phone) reads it and approves, and the new device is signed in.
- **User sessions:** sessions that the user can list and end. The access token of an ended session is rejected on its
  next request, before it expires.

The package has no storage and no endpoints. The application implements two store interfaces and writes its own
routes, error codes and texts.

## Install

```bash
dotnet add package Pinqponq.Identity.Sessions
```

## Requirements

- .NET 8.0, 9.0, or 10.0, in an ASP.NET Core application
- An `IUserSessionStore` for user sessions and an `IDevicePairingStore` for device pairing
- JWT bearer authentication, for example `AddPinqponqJwtBearer` of
  [`Pinqponq.Identity`](../Pinqponq.Identity/README.md)

## Quick start

```csharp
using Pinqponq.Identity.Sessions;
using Pinqponq.Identity.Sessions.DependencyInjection;
using Pinqponq.Identity.Sessions.Pairing;

builder.Services.AddPinqponqUserSessions();
builder.Services.AddPinqponqDevicePairing(options => options.CodeLifetime = TimeSpan.FromMinutes(1));

builder.Services.AddScoped<IUserSessionStore, MyUserSessionStore>();
builder.Services.AddScoped<IDevicePairingStore, MyDevicePairingStore>();
```

The new device starts a request, shows `Code` and keeps `ClaimToken`:

```csharp
var pairing = await devicePairingService.Start(new SessionClient("Chrome", "Windows"));
```

The signed-in device reads the code, shows which device asks and decides:

```csharp
var request = await devicePairingService.FindPending(code); // null: unknown, expired or already decided
var isApproved = await devicePairingService.Approve(code, userId); // or Reject
```

The new device asks with its claim token until the answer is no longer `Pending`:

```csharp
var claim = await devicePairingService.Claim(claimToken);
if (claim.Approval is { } approval)
{
    var started = await userSessionService.Start(approval.Subject, approval.Client);
    var claims = new[] { new Claim("sub", approval.Subject), SessionClaims.Create(started.Session.Id) };
    // Return an access token with these claims, and started.SessionToken.
}
```

To renew the access token, the client sends its session token:

```csharp
var session = await userSessionService.Authenticate(sessionToken); // null: the session was ended
```

The user lists and ends sessions:

```csharp
var sessions = await userSessionService.List(userId);
var isEnded = await userSessionService.End(userId, sessionId); // false: this user has no such session
```

## How it behaves

- The code can be seen by anybody who sees the screen, so it never gives access by itself. Only the claim token does,
  and only after an approval.
- An approval is used once. The store decides this in one atomic step.
- `AddPinqponqUserSessions` checks each access token that carries the `sid` claim (`SessionClaims.Create`) against
  the store, which costs one lookup per request. A token without the claim is not looked up. Call it in every service
  that accepts the tokens; a service without it accepts the token until it expires.
- A session has no expiry. It stays open until it is ended, however long it is unused.
- The session token is not replaced when it is used, so a lost response does not sign the client out. For the same
  reason a stolen session token is not detected; it works until the session is ended.
- `JwtBearerOptions.Events` set by the application still run. `OnTokenValidated` cannot accept the token of an ended session.
  An `OnMessageReceived` that signs the caller in itself skips the token validation, and with it this check.
- The host does not start when the scheme is not a registered JWT bearer scheme, uses `JwtBearerOptions.EventsType`, or gets new
  events in a later `PostConfigure`. In these cases ended sessions would be accepted.

## Main types

| Type | Role |
|---|---|
| `IDevicePairingService` | Starts, shows, approves, rejects and claims a request |
| `IDevicePairingStore` | Storage of requests, implemented by the application |
| `IUserSessionService` | Starts, authenticates, lists and ends sessions |
| `IUserSessionStore` | Storage of sessions, implemented by the application |
| `SessionToken` | Tells whether a value has the form of a session token |
| `SessionClaims` | Puts the session into an access token and recognizes it |

## Options

| Option | Default | Meaning |
|---|---|---|
| `DevicePairingOptions.CodeLifetime` | 2 minutes | How long a code can be approved or rejected |
| `DevicePairingOptions.ClaimWindow` | 1 minute | How long the new device can ask for the decision after it was made |
| `UserSessionOptions.LastUsedUpdateInterval` | 1 minute | How old the stored last use must be before it is written again |

Invalid values stop the host at startup.

## Implementing the stores

- `IDevicePairingStore.TryDecide` and `TryClaim` must check and change the record in one atomic step, for example one
  SQL `UPDATE` with the conditions in its `WHERE`.
- The application deletes expired requests. An expired request is never accepted, so this only saves space.
- `IUserSessionStore.RecordUse` must only update an existing session.
