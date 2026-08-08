namespace LoadingStateLab.Models;

public sealed record NetworkProfile(
    string Key,
    string Label,
    int BaseLatencyMs,
    int JitterMs,
    double FailureRate,
    string Description);

public sealed record FeedItem(int Id, string Category, string Title, string Summary, string ReadTime, string Accent);

public sealed class ReactionRequest
{
    public int ItemId { get; init; }
    public bool Liked { get; init; }
    public string Profile { get; init; } = "fast";
    public bool ForceFailure { get; init; }
}

public sealed record RunHistory(
    long Id,
    DateTimeOffset CreatedAt,
    string Profile,
    string Strategy,
    bool Success,
    int DurationMs,
    string Message);

public sealed record ReactionState(int ItemId, bool Liked);
