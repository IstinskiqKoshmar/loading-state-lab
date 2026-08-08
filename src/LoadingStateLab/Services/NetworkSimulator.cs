using LoadingStateLab.Models;

namespace LoadingStateLab.Services;

public sealed class NetworkSimulator
{
    public IReadOnlyList<NetworkProfile> Profiles { get; } =
    [
        new("fast", "Fast Wi-Fi", 260, 90, 0, "Responsive but still visibly asynchronous."),
        new("3g", "Slow 3G", 1850, 650, .04, "Long latency with occasional instability."),
        new("loss", "Packet loss", 1100, 900, .38, "Requests are slow and may disappear."),
        new("offline", "Offline", 700, 100, 1, "Every server operation fails.")
    ];

    public IReadOnlyList<FeedItem> Feed { get; } =
    [
        new(1, "Systems", "Designing for the request that never returns", "A loading state is a promise. A timeout is where that promise gets tested.", "4 min", "acid"),
        new(2, "Product", "Optimism needs an undo button", "Fast interfaces update first, then reconcile with the server without lying to the user.", "6 min", "coral"),
        new(3, "Frontend", "Skeletons should preserve geometry", "The best placeholder prevents layout shift and communicates the shape of what is coming.", "3 min", "violet"),
        new(4, "Reliability", "Partial data is still a valid state", "Streaming interfaces need a plan for two successful chunks followed by a broken connection.", "5 min", "blue")
    ];

    public NetworkProfile Resolve(string? key) =>
        Profiles.FirstOrDefault(profile => profile.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) ?? Profiles[0];

    public int DelayFor(NetworkProfile profile, int seed)
    {
        var random = new Random(seed);
        return profile.BaseLatencyMs + random.Next(0, profile.JitterMs + 1);
    }

    public bool ShouldFail(NetworkProfile profile, bool forceFailure, int seed)
    {
        if (forceFailure) return true;
        if (profile.FailureRate <= 0) return false;
        return new Random(seed).NextDouble() < profile.FailureRate;
    }
}
