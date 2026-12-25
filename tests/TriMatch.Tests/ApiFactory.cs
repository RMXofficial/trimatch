using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TriMatch.Api;
using TriMatch.Api.Data;

namespace TriMatch.Tests;

/// <summary>Runs the API against its own database on the local SQL Server, dropped afterwards.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _connectionString = new SqlConnectionStringBuilder(BaseConnectionString())
    {
        InitialCatalog = $"TriMatch_Test_{Guid.NewGuid():N}"
    }.ConnectionString;

    public ApiFactory()
    {
        // Set as environment variables so they win over anything in the developer's shell.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", _connectionString);
        // Tests must never call the real Claude API.
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", null);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");

    public async Task<HttpClient> SignInAsync(string name)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest($"{name}@trimatch.test", Seeder.DemoPassword));
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connectionString).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureDeletedAsync();
    }

    private static string BaseConnectionString()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("ConnectionStrings__Default");
        if (!string.IsNullOrEmpty(fromEnvironment))
            return fromEnvironment;

        var password = Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD") ?? PasswordFromEnvFile()
            ?? throw new InvalidOperationException("Set MSSQL_SA_PASSWORD or create .env (see .env.example).");
        return new SqlConnectionStringBuilder
        {
            DataSource = "localhost,14333", UserID = "sa", Password = password, TrustServerCertificate = true
        }.ConnectionString;
    }

    private static string? PasswordFromEnvFile()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var file = Path.Combine(folder.FullName, ".env");
            if (File.Exists(file))
                return File.ReadLines(file)
                    .FirstOrDefault(l => l.StartsWith("MSSQL_SA_PASSWORD="))?.Split('=', 2)[1].Trim('"');
        }
        return null;
    }
}
