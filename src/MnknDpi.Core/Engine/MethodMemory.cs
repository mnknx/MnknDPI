using System.Collections.Concurrent;

namespace MnknDpi.Core.Engine;

/// <summary>Remembers which method works for which site, so only the first visit pays for the search.</summary>
internal sealed class MethodMemory(IReadOnlyList<SplitMethod> methods, TimeProvider time)
{
    private const int MaximumSites = 4096;
    private static readonly TimeSpan GiveUpTime = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, SplitMethod> _working = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _givenUp = new();
    private SplitMethod? _lastRescue;

    /// <summary>The methods to try for a site, most promising first.</summary>
    public IReadOnlyList<SplitMethod> Plan(string host)
    {
        // Searching again on every connection would make a site that is simply down very slow.
        if (_givenUp.TryGetValue(host, out var until) && time.GetUtcNow() < until)
            return [methods[0]];
        var first = _working.GetValueOrDefault(host) ?? _lastRescue;
        return first is null ? methods : [first, .. methods.Where(m => m != first)];
    }

    public void Succeeded(string host, SplitMethod method, bool afterFailure)
    {
        if (methods.Count == 1)
            return;
        if (_working.Count >= MaximumSites)
            _working.Clear();
        _working[host] = method;
        _givenUp.TryRemove(host, out _);
        // Other blocked sites most likely need the same method.
        if (afterFailure)
            _lastRescue = method;
    }

    public void AllFailed(string host)
    {
        if (methods.Count == 1)
            return;
        if (_givenUp.Count >= MaximumSites)
            _givenUp.Clear();
        _working.TryRemove(host, out _);
        _givenUp[host] = time.GetUtcNow() + GiveUpTime;
    }
}
