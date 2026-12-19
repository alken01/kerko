using Kerko.Analytics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace Kerko.Tests;

[TestFixture]
public class AnalyticsBackupTests
{
    [Test]
    public async Task HostedService_OpensDatabaseAndCreatesBackupOnStartup()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var directory = Path.Combine(root.FullName, "daily");
            using var provider = new ServiceCollection()
                .AddDbContext<AnalyticsDbContext>(options =>
                    options.UseSqlite($"Data Source={root.FullName}/analytics.db;Pooling=False"))
                .BuildServiceProvider();
            using (var scope = provider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
                await db.Database.EnsureCreatedAsync();
                db.RequestLogs.Add(new RequestLog { TimestampUtc = DateTime.UtcNow });
                await db.SaveChangesAsync();
            }

            using var service = new AnalyticsBackupService(provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<AnalyticsBackupService>.Instance, directory);
            await service.StartAsync(CancellationToken.None);
            try
            {
                Assert.That(() => Directory.Exists(directory) && Directory.GetFiles(directory, "analytics-*.db").Length == 1,
                    Is.True.After(5000, 50));
                Assert.That(ReadCount(Directory.GetFiles(directory, "analytics-*.db").Single()), Is.EqualTo(1));
            }
            finally
            {
                await service.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Test]
    public void SnapshotIncludesWalCommitsAndRotatesOnlyTheSelectedDay()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var directory = Path.Combine(root.FullName, "daily");
            using var source = new SqliteConnection($"Data Source={root.FullName}/source.db;Pooling=False");
            source.Open();
            using var command = source.CreateCommand();
            command.CommandText = """
                PRAGMA journal_mode=WAL;
                CREATE TABLE RequestLogs (Id INTEGER PRIMARY KEY);
                INSERT INTO RequestLogs VALUES (1);
                """;
            command.ExecuteNonQuery();
            AnalyticsBackupService.CreateSnapshot(source, directory, DayOfWeek.Monday);
            AnalyticsBackupService.CreateSnapshot(source, directory, DayOfWeek.Tuesday);

            command.CommandText = "INSERT INTO RequestLogs VALUES (2)";
            command.ExecuteNonQuery();
            AnalyticsBackupService.CreateSnapshot(source, directory, DayOfWeek.Tuesday);

            command.CommandText = "DROP TABLE RequestLogs";
            command.ExecuteNonQuery();
            Assert.Throws<InvalidDataException>(() =>
                AnalyticsBackupService.CreateSnapshot(source, directory, DayOfWeek.Tuesday));

            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(2));
            Assert.That(ReadCount(Path.Combine(directory, "analytics-Monday.db")), Is.EqualTo(1));
            Assert.That(ReadCount(Path.Combine(directory, "analytics-Tuesday.db")), Is.EqualTo(2));
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static long ReadCount(string path)
    {
        using var snapshot = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
        snapshot.Open();
        using var command = snapshot.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM RequestLogs";
        return (long)command.ExecuteScalar()!;
    }
}
