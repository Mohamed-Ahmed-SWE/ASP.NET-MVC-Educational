using Education.Models;
using Education.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using education.Models;

namespace Education.Controllers
{
    [Authorize(Roles = clsRoles.roleUser)]
    public class DetailsController : Controller
    {
        private readonly AppDbContext _context;

        public DetailsController(AppDbContext context)
        {
            _context = context;
        }

        // Shows only the signed-in student's own record. Accounts use the email as the user name.
        public async Task<IActionResult> Index()
        {
            var email = User.Identity!.Name;

            var student = await _context.Students
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
                        .ThenInclude(c => c.Department)
                .FirstOrDefaultAsync(s => s.Email == email);

            if (student == null)
            {
                return RedirectToAction("StudentNotFound");
            }

            return View("~/Views/Students/StudentDetails.cshtml", student);
        }

        public IActionResult StudentNotFound()
        {
            return View("~/Views/Students/StudentNotFound.cshtml");
        }
    }
}
