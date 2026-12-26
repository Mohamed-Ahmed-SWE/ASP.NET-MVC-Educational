using System.Net;
using System.Text.RegularExpressions;
using Education.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Education.Tests;

/// <summary>Runs the real website with a new database in memory, so the tests need no SQL Server.</summary>
public sealed class TestWebsite : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@example.com";
    public const string StudentEmail = "sara@example.com";

    // A new password on every run. It is never saved.
    public static readonly string Password = "Test-" + Guid.NewGuid().ToString("N") + "-A1";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        using (var database = new AppDbContext(options))
        {
            database.Database.EnsureCreated();
            SeedData.AddSampleData(database).GetAwaiter().GetResult();
        }

        builder.UseEnvironment("Testing");
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Password", Password);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }

    public Visitor NewVisitor() => new(CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    }));

    public async Task<Visitor> SignedIn(string email)
    {
        var visitor = NewVisitor();
        var response = await visitor.LogIn(email, Password);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return visitor;
    }

    public Task<Visitor> Admin() => SignedIn(AdminEmail);

    public async Task<Visitor> Student(string email = StudentEmail)
    {
        var response = await NewVisitor().Register(email, Password);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return await SignedIn(email);
    }

    public T Database<T>(Func<AppDbContext, T> read)
    {
        using var scope = Services.CreateScope();
        return read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<T> Users<T>(Func<UserManager<IdentityUser>, Task<T>> read)
    {
        using var scope = Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>());
    }
}

/// <summary>A browser with its own cookies.</summary>
public sealed class Visitor(HttpClient client)
{
    public Task<HttpResponseMessage> Open(string url) => client.GetAsync(url);

    public async Task<string> Read(string url)
    {
        var response = await Open(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    /// <summary>Opens the form first to get its security token, then sends it.</summary>
    public async Task<HttpResponseMessage> Send(string formUrl, Dictionary<string, string> values, string? url = null)
    {
        var tokens = Regex.Matches(await Read(formUrl), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        var form = new Dictionary<string, string>(values) { ["__RequestVerificationToken"] = tokens[^1].Groups[1].Value };
        return await client.PostAsync(url ?? formUrl, new FormUrlEncodedContent(form));
    }

    public Task<HttpResponseMessage> SendWithoutToken(string url, Dictionary<string, string> values) =>
        client.PostAsync(url, new FormUrlEncodedContent(values));

    public Task<HttpResponseMessage> LogIn(string email, string password) =>
        Send("/Identity/Account/Login", new() { ["Input.Email"] = email, ["Input.Password"] = password });

    public Task<HttpResponseMessage> Register(string email, string password) =>
        Send("/Identity/Account/Register", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["Input.ConfirmPassword"] = password,
        });
}
