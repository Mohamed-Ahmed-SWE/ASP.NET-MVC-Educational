using education.Models;
using Education.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Education.Data
{
    public static class SeedData
    {
        // Creates the first admin from the Admin:Email and Admin:Password settings.
        public static async Task CreateFirstAdmin(IServiceProvider services, IConfiguration configuration)
        {
            var users = services.GetRequiredService<UserManager<IdentityUser>>();
            if ((await users.GetUsersInRoleAsync(clsRoles.roleAdmin)).Any())
            {
                return;
            }

            var logger = services.GetRequiredService<ILogger<AppDbContext>>();
            var email = configuration["Admin:Email"];
            var password = configuration["Admin:Password"];
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                logger.LogWarning("There is no admin yet. Set Admin:Email and Admin:Password, then start the app again.");
                return;
            }

            // An existing account is never promoted, because anyone could have registered with this email.
            if (await users.FindByNameAsync(email) != null)
            {
                logger.LogWarning("The Admin:Email address already has an account. Use another email for the first admin.");
                return;
            }

            var admin = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var result = await users.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException("Could not create the first admin: " + string.Join(" ", result.Errors.Select(e => e.Description)));
            }

            await users.AddToRoleAsync(admin, clsRoles.roleAdmin);
        }

        // Sample data for a new, empty database.
        public static async Task AddSampleData(AppDbContext context)
        {
            if (await context.Departments.AnyAsync() || await context.Students.AnyAsync())
            {
                return;
            }

            var computing = new Department { Name = "Computer Science", Description = "Programming, databases and software design." };
            var maths = new Department { Name = "Mathematics", Description = "Algebra, calculus and statistics." };
            var networks = new Department { Name = "Networking", Description = "Networks, security and cloud." };

            var programming = new Course { Name = "Intro to Programming", Description = "First steps in C#.", Credits = 3, Department = computing };
            var databases = new Course { Name = "Database Systems", Description = "SQL and database design.", Credits = 4, Department = computing };
            var web = new Course { Name = "Web Development", Description = "ASP.NET Core MVC.", Credits = 4, Department = computing };
            var algebra = new Course { Name = "Linear Algebra", Description = "Vectors and matrices.", Credits = 3, Department = maths };
            var basics = new Course { Name = "Network Basics", Description = "How networks work.", Credits = 3, Department = networks };

            var sara = new Student { FirstName = "Sara", LastName = "Adel", Email = "sara@example.com", DateOfBirth = new DateTime(2004, 5, 14), PhoneNumber = "01000000001", Address = "Hurghada" };
            var omar = new Student { FirstName = "Omar", LastName = "Nabil", Email = "omar@example.com", DateOfBirth = new DateTime(2003, 11, 2), PhoneNumber = "01000000002", Address = "Cairo" };
            var laila = new Student { FirstName = "Laila", LastName = "Hassan", Email = "laila@example.com", DateOfBirth = new DateTime(2004, 2, 20), PhoneNumber = "01000000003", Address = "Alexandria" };

            var start = new DateTime(2026, 10, 1);
            context.AddRange(programming, databases, web, algebra, basics);
            context.AddRange(
                new Enrollment { Student = sara, Course = web, EnrollmentDate = start },
                new Enrollment { Student = sara, Course = databases, EnrollmentDate = start },
                new Enrollment { Student = omar, Course = algebra, EnrollmentDate = start },
                new Enrollment { Student = laila, Course = basics, EnrollmentDate = start });
            await context.SaveChangesAsync();
        }
    }
}
