using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Kerko.Analytics;

public sealed class AnalyticsBackupService(
    IServiceScopeFactory scopes,
    ILogger<AnalyticsBackupService> logger,
    string directory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateOnly? lastSuccess = null;
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (lastSuccess == today)
            {
                continue;
            }

            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
                db.Database.OpenConnection();
                var source = (SqliteConnection)db.Database.GetDbConnection();
                CreateSnapshot(source, directory, today.DayOfWeek);
                lastSuccess = today;
                logger.LogInformation("Verified analytics backup for {Date}", today);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Analytics backup failed. Retrying in one hour");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public static void CreateSnapshot(SqliteConnection source, string directory, DayOfWeek day)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(directory);
        }
        else
        {
            Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var target = Path.Combine(directory, $"analytics-{day}.db");
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.db");
        try
        {
            using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = temporary,
                Pooling = false
            }.ToString()))
            {
                destination.Open();
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }

                // SQLite includes committed WAL records in the snapshot.
                source.BackupDatabase(destination);
                using var command = destination.CreateCommand();
                command.CommandText = "PRAGMA journal_mode=DELETE";
                if (command.ExecuteScalar() as string != "delete")
                {
                    throw new InvalidDataException("Could not make a standalone analytics snapshot");
                }

                command.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name='RequestLogs'";
                if (command.ExecuteScalar() is null)
                {
                    throw new InvalidDataException("Analytics backup is missing RequestLogs");
                }

                command.CommandText = "PRAGMA integrity_check";
                if (command.ExecuteScalar() as string != "ok")
                {
                    throw new InvalidDataException("Analytics backup failed SQLite integrity check");
                }
            }

            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
