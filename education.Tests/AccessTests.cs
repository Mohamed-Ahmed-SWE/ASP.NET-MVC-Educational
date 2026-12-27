using System.Net;
using education.Models;
using Education.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Education.Tests;

public sealed class AccessTests : IDisposable
{
    private readonly TestWebsite _site = new();

    public void Dispose() => _site.Dispose();

    [Theory]
    [InlineData("/Department")]
    [InlineData("/Courses")]
    [InlineData("/Students")]
    [InlineData("/Enrollments")]
    [InlineData("/Roles")]
    [InlineData("/Details")]
    [InlineData("/Students/DetailsByEmail?email=omar@example.com")]
    public async Task Visitor_must_log_in(string url)
    {
        var response = await _site.NewVisitor().Open(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Student_cannot_open_admin_pages()
    {
        var student = await _site.Student();

        foreach (var url in new[] { "/Department", "/Courses", "/Students", "/Enrollments", "/Roles", "/Students/DetailsByEmail?email=omar@example.com" })
        {
            var response = await student.Open(url);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("AccessDenied", response.Headers.Location!.ToString());
        }
    }

    [Fact]
    public async Task Student_sees_only_their_own_details()
    {
        var student = await _site.Student();

        var page = await student.Read("/Details?email=omar@example.com");

        Assert.Contains("Web Development", page);
        Assert.DoesNotContain("omar@example.com", page);
        Assert.DoesNotContain("Linear Algebra", page);
    }

    [Fact]
    public async Task New_account_is_a_user_and_never_an_admin()
    {
        await _site.Student("new@example.com");

        var roles = await _site.Users(async users => await users.GetRolesAsync((await users.FindByNameAsync("new@example.com"))!));

        Assert.Equal([clsRoles.roleUser], roles);
    }

    [Fact]
    public async Task Weak_password_is_rejected()
    {
        var response = await _site.NewVisitor().Register("weak@example.com", "12345678");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await _site.Users(users => users.FindByNameAsync("weak@example.com")));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        await _site.Student();
        var visitor = _site.NewVisitor();
        for (var i = 0; i < 5; i++)
        {
            await visitor.LogIn(TestWebsite.StudentEmail, "wrong password");
        }

        var response = await visitor.LogIn(TestWebsite.StudentEmail, TestWebsite.Password);

        Assert.Contains("Lockout", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task First_admin_never_takes_over_an_existing_account()
    {
        await _site.Student("taken@example.com");
        await _site.Users(async users =>
        {
            var admin = await users.FindByNameAsync(TestWebsite.AdminEmail);
            return await users.DeleteAsync(admin!);
        });
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Admin:Email"] = "taken@example.com",
            ["Admin:Password"] = TestWebsite.Password,
        }).Build();

        using var scope = _site.Services.CreateScope();
        await SeedData.CreateFirstAdmin(scope.ServiceProvider, settings);

        Assert.Empty(await _site.Users(users => users.GetUsersInRoleAsync(clsRoles.roleAdmin)));
    }
}
