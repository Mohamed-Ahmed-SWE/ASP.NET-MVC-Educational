using System.Net;
using System.Text.Json;
using education.Models;
using Education.Models;
using Microsoft.EntityFrameworkCore;

namespace Education.Tests;

public sealed class ManagementTests : IDisposable
{
    private readonly TestWebsite _site = new();

    public void Dispose() => _site.Dispose();

    private static Dictionary<string, string> Course(string credits = "3", string department = "1", string name = "New course") =>
        new() { ["Name"] = name, ["Description"] = "About it", ["Credits"] = credits, ["DepartmentId"] = department };

    private static Dictionary<string, string> Student(string email) => new()
    {
        ["FirstName"] = "Mona", ["LastName"] = "Ali", ["Email"] = email,
        ["DateOfBirth"] = "2004-01-01", ["PhoneNumber"] = "0100", ["Address"] = "Luxor",
    };

    private static Dictionary<string, string> Enrollment(int student, int course) => new()
    {
        ["StudentId"] = $"{student}", ["CourseId"] = $"{course}", ["EnrollmentDate"] = "2026-10-01T09:00",
    };

    [Theory]
    [InlineData("Department")]
    [InlineData("Courses")]
    [InlineData("Students")]
    [InlineData("Enrollments")]
    public async Task Admin_pages_open_and_change_nothing(string section)
    {
        var admin = await _site.Admin();
        var before = Rows();

        foreach (var page in new[] { "", "/Create", "/Edit/1", "/Details/1", "/Delete/1" })
        {
            await admin.Read($"/{section}{page}");
        }

        Assert.Equal(HttpStatusCode.NotFound, (await admin.Open($"/{section}/Details/9999")).StatusCode);
        Assert.Equal(before, Rows());
    }

    [Fact]
    public async Task Course_can_be_created_edited_and_deleted()
    {
        var admin = await _site.Admin();

        Assert.Equal(HttpStatusCode.Redirect, (await admin.Send("/Courses/Create", Course())).StatusCode);
        var id = _site.Database(db => db.Courses.Single(c => c.Name == "New course").CourseId);

        await admin.Send($"/Courses/Edit/{id}", new(Course(name: "Renamed")) { ["CourseId"] = $"{id}" });
        Assert.Equal("Renamed", _site.Database(db => db.Courses.Single(c => c.CourseId == id).Name));

        await admin.Send($"/Courses/Delete/{id}", []);
        Assert.False(_site.Database(db => db.Courses.Any(c => c.CourseId == id)));
    }

    [Theory]
    [InlineData("99", "1", "New course")]
    [InlineData("3", "999", "New course")]
    [InlineData("3", "1", "")]
    public async Task Wrong_course_is_rejected(string credits, string department, string name)
    {
        var admin = await _site.Admin();
        var before = Rows();

        var response = await admin.Send("/Courses/Create", Course(credits, department, name));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before, Rows());
    }

    [Theory]
    [InlineData("sara@example.com", "Another student already uses this email.")]
    [InlineData("not-an-email", "not a valid e-mail address")]
    public async Task Wrong_student_email_is_rejected(string email, string message)
    {
        var admin = await _site.Admin();
        var before = Rows();

        var response = await admin.Send("/Students/Create", Student(email));

        Assert.Contains(message, await response.Content.ReadAsStringAsync());
        Assert.Equal(before, Rows());
    }

    [Fact]
    public async Task Student_can_be_edited_without_changing_the_email()
    {
        var admin = await _site.Admin();

        var response = await admin.Send("/Students/Edit/1", new(Student("sara@example.com")) { ["Id"] = "1" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("Luxor", _site.Database(db => db.Students.Single(s => s.Id == 1).Address));
    }

    [Fact]
    public async Task Same_enrollment_is_accepted_once()
    {
        var admin = await _site.Admin();
        var (student, course) = _site.Database(db => (db.Students.Single(s => s.Email == "omar@example.com").Id,
            db.Courses.Single(c => c.Name == "Network Basics").CourseId));

        var first = await admin.Send("/Enrollments/Create", Enrollment(student, course));
        var second = await admin.Send("/Enrollments/Create", Enrollment(student, course));

        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Contains("already enrolled", await second.Content.ReadAsStringAsync());
        Assert.Equal(1, _site.Database(db => db.Enrollments.Count(e => e.StudentId == student && e.CourseId == course)));
    }

    [Fact]
    public void Database_refuses_repeated_rows()
    {
        Assert.Throws<DbUpdateException>(() => _site.Database(db =>
        {
            var old = db.Enrollments.AsNoTracking().First();
            db.Add(new Enrollment { StudentId = old.StudentId, CourseId = old.CourseId, EnrollmentDate = old.EnrollmentDate });
            return db.SaveChanges();
        }));
        Assert.Throws<DbUpdateException>(() => _site.Database(db =>
        {
            db.Add(new Student { FirstName = "S", LastName = "A", Email = "sara@example.com", PhoneNumber = "1", Address = "x" });
            return db.SaveChanges();
        }));
    }

    [Fact]
    public async Task Delete_needs_the_security_token()
    {
        var admin = await _site.Admin();
        var before = Rows();

        foreach (var url in new[] { "/Enrollments/Delete/1", "/Students/Delete/1", "/Courses/Delete/1", "/Department/Delete/1" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendWithoutToken(url, new() { ["id"] = "1" })).StatusCode);
        }

        Assert.Equal(before, Rows());
    }

    [Fact]
    public async Task Admin_can_give_a_role_and_wrong_data_is_refused()
    {
        await _site.Student();
        var admin = await _site.Admin();
        var id = (await _site.Users(users => users.FindByNameAsync(TestWebsite.StudentEmail)))!.Id;
        var url = $"/Roles/addRoles?userId={id}";
        Task<HttpResponseMessage> Save(string roles) => admin.Send(url, new() { ["userId"] = id, ["jsonRoles"] = roles }, "/Roles/addRoles");

        foreach (var wrong in new[] { "", "not json", "[null]", "[{\"roleName\":\"Owner\",\"useRole\":true}]" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Save(wrong)).StatusCode);
        }

        var both = JsonSerializer.Serialize(new[] { clsRoles.roleAdmin, clsRoles.roleUser }.Select(name => new { roleName = name, useRole = true }));
        Assert.Equal(HttpStatusCode.Redirect, (await Save(both)).StatusCode);
        Assert.Equal(2, (await _site.Users(async users => await users.GetRolesAsync((await users.FindByIdAsync(id))!))).Count);
    }

    private (int, int, int, int) Rows() => _site.Database(db =>
        (db.Departments.Count(), db.Courses.Count(), db.Students.Count(), db.Enrollments.Count()));
}
