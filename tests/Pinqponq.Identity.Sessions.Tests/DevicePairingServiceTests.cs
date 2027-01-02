using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Pinqponq.Identity.Sessions.Pairing;
using Xunit;

namespace Pinqponq.Identity.Sessions.Tests;

public sealed class DevicePairingServiceTests
{
    private const string Subject = "user-1";
    private static readonly SessionClient Client = new("Chrome", "Windows");

    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly InMemoryDevicePairingStore _store = new();
    private readonly DevicePairingOptions _options = new();
    private readonly DevicePairingService _service;

    public DevicePairingServiceTests() =>
        _service = new DevicePairingService(_store, Options.Create(_options), _timeProvider);

    [Fact]
    public async Task Start_ReturnsTwoDifferentSecrets_AndStoresOnlyTheirHashes()
    {
        var started = await _service.Start(Client);

        var stored = Assert.Single(_store.Pairings);
        Assert.NotEqual(started.Code, started.ClaimToken);
        Assert.NotEqual(started.Code, stored.CodeHash);
        Assert.NotEqual(started.ClaimToken, stored.ClaimTokenHash);
        Assert.Equal(_timeProvider.GetUtcNow() + _options.CodeLifetime, started.ExpiresAt);
        Assert.Equal(started.ExpiresAt, stored.ExpiresAt);
    }

    [Fact]
    public async Task FindPending_ReturnsTheClientThatAsks()
    {
        var started = await _service.Start(Client);

        var pending = await _service.FindPending(started.Code);

        Assert.Equal(Client, pending?.Client);
    }

    [Fact]
    public async Task Claim_BeforeADecision_IsPending()
    {
        var started = await _service.Start(Client);

        var claim = await _service.Claim(started.ClaimToken);

        Assert.Equal(new DevicePairingClaim(DevicePairingOutcome.Pending), claim);
    }

    [Fact]
    public async Task Claim_AfterApproval_GivesTheSubjectExactlyOnce()
    {
        var started = await _service.Start(Client);
        Assert.True(await _service.Approve(started.Code, Subject));

        var firstClaim = await _service.Claim(started.ClaimToken);
        var secondClaim = await _service.Claim(started.ClaimToken);

        Assert.Equal(DevicePairingOutcome.Approved, firstClaim.Outcome);
        Assert.Equal(Subject, firstClaim.Approval?.Subject);
        Assert.Equal(new DevicePairingClaim(DevicePairingOutcome.Unavailable), secondClaim);
    }

    [Fact]
    public async Task Claim_WhenAnotherClaimTakesTheApproval_IsUnavailable()
    {
        var started = await _service.Start(Client);
        await _service.Approve(started.Code, Subject);
        _store.LosesClaimRace = true;

        var claim = await _service.Claim(started.ClaimToken);

        Assert.Equal(new DevicePairingClaim(DevicePairingOutcome.Unavailable), claim);
    }

    [Fact]
    public async Task Claim_WithTheShownCode_DoesNotUseTheApproval()
    {
        var started = await _service.Start(Client);
        await _service.Approve(started.Code, Subject);

        var claimWithCode = await _service.Claim(started.Code);
        var claimWithToken = await _service.Claim(started.ClaimToken);

        Assert.Equal(DevicePairingOutcome.Unavailable, claimWithCode.Outcome);
        Assert.Equal(DevicePairingOutcome.Approved, claimWithToken.Outcome);
    }

    [Fact]
    public async Task Claim_AfterRejection_IsRejected_AndHasNoSubject()
    {
        var started = await _service.Start(Client);
        Assert.True(await _service.Reject(started.Code, Subject));

        var claim = await _service.Claim(started.ClaimToken);

        Assert.Equal(new DevicePairingClaim(DevicePairingOutcome.Rejected), claim);
    }

    [Fact]
    public async Task ExpiredCode_CannotBeReadDecidedOrClaimed()
    {
        var started = await _service.Start(Client);
        _timeProvider.Advance(_options.CodeLifetime);

        Assert.Null(await _service.FindPending(started.Code));
        Assert.False(await _service.Approve(started.Code, Subject));
        Assert.False(await _service.Reject(started.Code, Subject));
        Assert.Equal(DevicePairingOutcome.Unavailable, (await _service.Claim(started.ClaimToken)).Outcome);
    }

    [Fact]
    public async Task ApprovalInTheLastSecond_CanStillBeClaimed()
    {
        var started = await _service.Start(Client);
        _timeProvider.Advance(_options.CodeLifetime - TimeSpan.FromSeconds(1));
        await _service.Approve(started.Code, Subject);
        _timeProvider.Advance(_options.ClaimWindow - TimeSpan.FromSeconds(1));

        var claim = await _service.Claim(started.ClaimToken);

        Assert.Equal(DevicePairingOutcome.Approved, claim.Outcome);
    }

    [Fact]
    public async Task ApprovalThatIsNotClaimedInTime_IsUnavailable()
    {
        var started = await _service.Start(Client);
        await _service.Approve(started.Code, Subject);
        _timeProvider.Advance(_options.ClaimWindow);

        var claim = await _service.Claim(started.ClaimToken);

        Assert.Equal(DevicePairingOutcome.Unavailable, claim.Outcome);
    }

    [Fact]
    public async Task DecidedCode_CannotBeReadOrDecidedAgain()
    {
        var started = await _service.Start(Client);
        await _service.Reject(started.Code, Subject);

        Assert.Null(await _service.FindPending(started.Code));
        Assert.False(await _service.Approve(started.Code, "user-2"));
        Assert.Equal(DevicePairingOutcome.Rejected, (await _service.Claim(started.ClaimToken)).Outcome);
    }

    [Fact]
    public async Task UnknownSecrets_AreUnavailable()
    {
        Assert.Null(await _service.FindPending("unknown"));
        Assert.False(await _service.Approve("unknown", Subject));
        Assert.Equal(DevicePairingOutcome.Unavailable, (await _service.Claim("unknown")).Outcome);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task EmptySecret_IsAnsweredLikeAnUnknownOne(string? secret)
    {
        var pairings = new DevicePairingService(
            new InMemoryDevicePairingStore(), Options.Create(new DevicePairingOptions()), TimeProvider.System);

        Assert.Null(await pairings.FindPending(secret!));
        Assert.False(await pairings.Approve(secret!, Subject));
        Assert.False(await pairings.Reject(secret!, Subject));
        Assert.Equal(DevicePairingOutcome.Unavailable, (await pairings.Claim(secret!)).Outcome);
    }

    [Fact]
    public void MissingDependencies_AreRefusedByName()
    {
        var options = Options.Create(_options);

        Assert.Throws<ArgumentNullException>(
            "pairingStore", () => new DevicePairingService(null!, options, _timeProvider));
        Assert.Throws<ArgumentNullException>(
            "pairingOptions", () => new DevicePairingService(_store, null!, _timeProvider));
        Assert.Throws<ArgumentNullException>(
            "timeProvider", () => new DevicePairingService(_store, options, null!));
    }

    [Fact]
    public async Task Start_WithoutAClient_StoresNothing()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("client", () => _service.Start(null!));

        Assert.Empty(_store.Pairings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task DecisionWithoutAUser_IsRefused(string? subject)
    {
        var started = await _service.Start(Client);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.Approve(started.Code, subject!));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.Reject(started.Code, subject!));
        Assert.Equal(DevicePairingStatus.Pending, Assert.Single(_store.Pairings).Status);
    }

    [Fact]
    public async Task Claim_OfAnApprovalWithoutAUser_ReportsTheStore()
    {
        var started = await _service.Start(Client);
        var pending = Assert.Single(_store.Pairings);
        _store.Pairings[0] = new DevicePairing
        {
            Id = pending.Id,
            CodeHash = pending.CodeHash,
            ClaimTokenHash = pending.ClaimTokenHash,
            Client = pending.Client,
            CreatedAt = pending.CreatedAt,
            ExpiresAt = pending.ExpiresAt,
            Status = DevicePairingStatus.Approved,
        };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.Claim(started.ClaimToken));

        Assert.Contains(nameof(IDevicePairingStore), exception.Message, StringComparison.Ordinal);
    }
}
