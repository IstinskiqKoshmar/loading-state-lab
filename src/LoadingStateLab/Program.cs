using System.Text.Json;
using LoadingStateLab.Data;
using LoadingStateLab.Models;
using LoadingStateLab.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
builder.Services.AddSingleton<LabDatabase>();
builder.Services.AddSingleton<NetworkSimulator>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

var database = app.Services.GetRequiredService<LabDatabase>();
database.Initialize();

app.MapGet("/api/profiles", (NetworkSimulator simulator) => Results.Ok(simulator.Profiles));
app.MapGet("/api/history", (LabDatabase db) => Results.Ok(db.GetRecentRuns(10)));
app.MapGet("/api/reactions", (LabDatabase db) => Results.Ok(db.GetReactions()));

app.MapGet("/api/feed", async (string? profile, string? failure, int? seed, NetworkSimulator simulator, LabDatabase db, CancellationToken cancellationToken) =>
{
    var selected = simulator.Resolve(profile);
    var duration = simulator.DelayFor(selected, seed ?? 42);
    await Task.Delay(duration, cancellationToken);
    var shouldFail = failure == "request" || simulator.ShouldFail(selected, false, seed ?? 42);
    db.SaveRun(selected.Key, "Skeleton", !shouldFail, duration, shouldFail ? "Request failed before content arrived." : "Feed loaded.");
    return shouldFail
        ? Results.Problem("The simulated request failed before content arrived.", statusCode: 503)
        : Results.Ok(simulator.Feed);
});

app.MapGet("/api/stream", async (HttpContext context, string? profile, string? failure, int? seed, NetworkSimulator simulator, LabDatabase db) =>
{
    var selected = simulator.Resolve(profile);
    var started = DateTimeOffset.UtcNow;
    context.Response.ContentType = "application/x-ndjson";
    var chunkDelay = Math.Max(120, simulator.DelayFor(selected, seed ?? 7) / simulator.Feed.Count);

    for (var index = 0; index < simulator.Feed.Count; index++)
    {
        await Task.Delay(chunkDelay, context.RequestAborted);
        if (failure == "midflight" && index == 2)
        {
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { type = "error", message = "Connection dropped after two payload chunks." }) + "\n");
            await context.Response.Body.FlushAsync();
            db.SaveRun(selected.Key, "Streaming", false, (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds, "Mid-flight failure after two items.");
            return;
        }

        await context.Response.WriteAsync(JsonSerializer.Serialize(new { type = "item", item = simulator.Feed[index] }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) + "\n");
        await context.Response.Body.FlushAsync();
    }

    db.SaveRun(selected.Key, "Streaming", true, (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds, "All chunks received.");
});

app.MapPost("/api/reactions", async (ReactionRequest request, NetworkSimulator simulator, LabDatabase db, CancellationToken cancellationToken) =>
{
    var selected = simulator.Resolve(request.Profile);
    var delay = Math.Max(180, simulator.DelayFor(selected, request.ItemId.GetHashCode()) / 2);
    await Task.Delay(delay, cancellationToken);
    if (request.ForceFailure || simulator.ShouldFail(selected, false, request.ItemId.GetHashCode()))
    {
        db.SaveRun(selected.Key, "Optimistic update", false, delay, "Reaction rejected; client should roll back.");
        return Results.Problem("The server rejected the optimistic update.", statusCode: 409);
    }

    db.SaveReaction(request.ItemId, request.Liked);
    db.SaveRun(selected.Key, "Optimistic update", true, delay, "Reaction confirmed.");
    return Results.Ok(new { request.ItemId, request.Liked, confirmedAt = DateTimeOffset.UtcNow });
});

app.MapGet("/api/health", () => Results.Ok(new { status = "healthy", database = "SQLite" }));
app.Run();

public partial class Program;
