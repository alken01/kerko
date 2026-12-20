using Kerko.Analytics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace Kerko.Tests;

[TestFixture]
public class AnalyticsRetentionServiceTests
{
    [Test]
    public void ProductionDefaults_KeepLogsAndOpenMainDatabaseReadOnly()
    {
        using var configuration = new ConfigurationManager();
        configuration.SetBasePath(TestContext.CurrentContext.TestDirectory).AddJsonFile("appsettings.json");
        var connection = new SqliteConnectionStringBuilder(configuration.GetConnectionString("DefaultConnection"));
        Assert.That(connection.Mode, Is.EqualTo(SqliteOpenMode.ReadOnly));
        Assert.That(configuration.GetValue<int>("Analytics:RetentionDays"), Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(90)]
    public async Task Prune_ExpiresCacheIndependentlyOfLogRetention(int days)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var provider = new ServiceCollection()
            .AddDbContext<AnalyticsDbContext>(options => options.UseSqlite(connection))
            .BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        db.RequestLogs.AddRange(
            new RequestLog { Id = 1, TimestampUtc = now.AddDays(-400) },
            new RequestLog { Id = 2, TimestampUtc = now.AddDays(-89) });
        db.IpLocations.AddRange(
            new IpLocationCache { Ip = "192.0.2.1", CachedAtUtc = now.AddDays(-31) },
            new IpLocationCache { Ip = "192.0.2.2", CachedAtUtc = now.AddDays(-1) });
        await db.SaveChangesAsync();

        using var service = new AnalyticsRetentionService(provider, new ConfigurationManager(),
            NullLogger<AnalyticsRetentionService>.Instance);
        await service.PruneAsync(days, CancellationToken.None);

        var ids = await db.RequestLogs.OrderBy(log => log.Id).Select(log => log.Id).ToListAsync();
        Assert.That(ids, Is.EqualTo(days > 0 ? new long[] { 2 } : new long[] { 1, 2 }));
        Assert.That(await db.IpLocations.Select(row => row.Ip).SingleAsync(), Is.EqualTo("192.0.2.2"));
    }
}
