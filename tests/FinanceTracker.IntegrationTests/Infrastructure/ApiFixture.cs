using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Testcontainers.PostgreSql;

namespace FinanceTracker.IntegrationTests.Infrastructure;

/// <summary>
/// Starts PostgreSQL 16 and the API once for all integration tests.
/// <para>
/// By default PostgreSQL runs in a Docker container (Testcontainers). When the environment variable
/// <c>FINANCE_TRACKER_TEST_DB</c> holds a connection string, that server is used instead: a fresh
/// database is created for the run and dropped afterwards (useful where Docker is not available).
/// </para>
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string ExternalDatabaseVariable = "FINANCE_TRACKER_TEST_DB";

    private PostgreSqlContainer? container;
    private string? externalAdminConnection;
    private string? externalDatabaseName;

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        string connectionString = await StartDatabaseAsync();

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Default", connectionString);
            builder.UseSetting("Jwt:Issuer", "FinanceTracker.Tests");
            builder.UseSetting("Jwt:Audience", "FinanceTracker.Tests");
            builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789");
            builder.UseSetting("Database:MigrateOnStartup", "true");
            builder.UseSetting("Database:SeedDemoData", "false");
            builder.UseSetting("RateLimiting:AuthPermitLimit", "10000");
        });

        // Starts the host: migrations are applied here.
        using HttpClient client = Factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();

        if (container is not null)
        {
            await container.DisposeAsync();
        }

        if (externalAdminConnection is not null && externalDatabaseName is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(externalAdminConnection);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{externalDatabaseName}\" WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }
    }

    private async Task<string> StartDatabaseAsync()
    {
        string? external = Environment.GetEnvironmentVariable(ExternalDatabaseVariable);
        if (!string.IsNullOrWhiteSpace(external))
        {
            externalAdminConnection = external;
            externalDatabaseName = $"finance_tracker_tests_{Guid.NewGuid():N}";
            return new NpgsqlConnectionStringBuilder(external) { Database = externalDatabaseName }.ConnectionString;
        }

        try
        {
            container = new PostgreSqlBuilder("postgres:16-alpine")
                .WithDatabase("finance_tracker_tests")
                .Build();
            await container.StartAsync();
            return container.GetConnectionString();
        }
        catch (Exception e)
        {
            throw new InvalidOperationException(
                $"Integration tests need Docker (Testcontainers) or a PostgreSQL connection string in {ExternalDatabaseVariable}.", e);
        }
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
