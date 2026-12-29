namespace MnknDpi.Core.Engine;

/// <param name="Retries">Connections that were cut and tried again with another method.</param>
/// <param name="IsHeldBack">Software on this computer collects the pieces, which undoes the splitting.</param>
public readonly record struct StatisticsSnapshot(long Connections, long DnsQueries, long Retries, bool IsHeldBack);

public sealed class MnknStatistics
{
    private long _connections, _dnsQueries, _retries;
    private volatile bool _isHeldBack;

    internal void CountConnection() => Interlocked.Increment(ref _connections);
    internal void CountDnsQuery() => Interlocked.Increment(ref _dnsQueries);
    internal void CountRetry() => Interlocked.Increment(ref _retries);
    internal void ReportHeldBack() => _isHeldBack = true;

    public StatisticsSnapshot Snapshot() => new(
        Interlocked.Read(ref _connections),
        Interlocked.Read(ref _dnsQueries),
        Interlocked.Read(ref _retries),
        _isHeldBack);
}
