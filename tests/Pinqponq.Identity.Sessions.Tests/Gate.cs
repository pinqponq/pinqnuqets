namespace Pinqponq.Identity.Sessions.Tests;

/// <summary>Keeps one operation of a fake unfinished until the test releases it. Other operations finish at once.</summary>
internal sealed class Gate
{
    private readonly TaskCompletionSource _release = new();

    public string? HeldOperation { get; set; }

    public Task Pass(string operation) => operation == HeldOperation ? _release.Task : Task.CompletedTask;

    public Task<T> Pass<T>(string operation, T result) =>
        operation == HeldOperation ? Hold(result) : Task.FromResult(result);

    public void Release() => _release.SetResult();

    private async Task<T> Hold<T>(T result)
    {
        await _release.Task.ConfigureAwait(false);
        return result;
    }
}
