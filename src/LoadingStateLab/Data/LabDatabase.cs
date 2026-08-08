using Microsoft.Data.Sqlite;
using LoadingStateLab.Models;

namespace LoadingStateLab.Data;

public sealed class LabDatabase
{
    private readonly string _connectionString;

    public LabDatabase(IWebHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);
        _connectionString = $"Data Source={Path.Combine(dataDirectory, "loading-state-lab.db")}";
    }

    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS LabRuns (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CreatedAt TEXT NOT NULL,
                Profile TEXT NOT NULL,
                Strategy TEXT NOT NULL,
                Success INTEGER NOT NULL,
                DurationMs INTEGER NOT NULL,
                Message TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Reactions (
                ItemId INTEGER PRIMARY KEY,
                Liked INTEGER NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    public void SaveRun(string profile, string strategy, bool success, int durationMs, string message)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO LabRuns (CreatedAt, Profile, Strategy, Success, DurationMs, Message)
            VALUES ($createdAt, $profile, $strategy, $success, $durationMs, $message);
            """;
        command.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$profile", profile);
        command.Parameters.AddWithValue("$strategy", strategy);
        command.Parameters.AddWithValue("$success", success);
        command.Parameters.AddWithValue("$durationMs", durationMs);
        command.Parameters.AddWithValue("$message", message);
        command.ExecuteNonQuery();
    }

    public void SaveReaction(int itemId, bool liked)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Reactions (ItemId, Liked, UpdatedAt)
            VALUES ($itemId, $liked, $updatedAt)
            ON CONFLICT(ItemId) DO UPDATE SET Liked = excluded.Liked, UpdatedAt = excluded.UpdatedAt;
            """;
        command.Parameters.AddWithValue("$itemId", itemId);
        command.Parameters.AddWithValue("$liked", liked);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<ReactionState> GetReactions()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT ItemId, Liked FROM Reactions ORDER BY ItemId;";
        using var reader = command.ExecuteReader();
        var reactions = new List<ReactionState>();
        while (reader.Read()) reactions.Add(new ReactionState(reader.GetInt32(0), reader.GetBoolean(1)));
        return reactions;
    }

    public IReadOnlyList<RunHistory> GetRecentRuns(int limit)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, CreatedAt, Profile, Strategy, Success, DurationMs, Message
            FROM LabRuns ORDER BY Id DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit);
        using var reader = command.ExecuteReader();
        var history = new List<RunHistory>();
        while (reader.Read())
        {
            history.Add(new RunHistory(reader.GetInt64(0), DateTimeOffset.Parse(reader.GetString(1)),
                reader.GetString(2), reader.GetString(3), reader.GetBoolean(4), reader.GetInt32(5), reader.GetString(6)));
        }
        return history;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
