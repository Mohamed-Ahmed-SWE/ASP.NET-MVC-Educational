using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Education.Data; 
using Education.Models;
using Microsoft.AspNetCore.Authorization;
using education.Models;
namespace Education.Controllers 
{
    [Authorize(Roles = clsRoles.roleAdmin)]
    public class StudentsController : Controller
    {
        private readonly AppDbContext _context;

        public StudentsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Students
        public async Task<IActionResult> Index()
        {
            var students = await _context.Students.ToListAsync();
            return View(students);
        }

        // GET: Students/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var student = await _context.Students
                .FirstOrDefaultAsync(m => m.Id == id);
            if (student == null)
            {
                return NotFound();
            }

            return View(student);
        }

        // GET: Students/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Students/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,FirstName,LastName,Email,DateOfBirth,PhoneNumber,Address")] Student student)
        {
            await CheckEmail(student);

            if (ModelState.IsValid)
            {
                _context.Add(student);
                if (await SaveUnlessRepeated(student))
                {
                    TempData["SuccessMessage"] = "Student created successfully!";
                    return RedirectToAction(nameof(Index));
                }
            }

            return View(student);
        }

        // GET: Students/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var student = await _context.Students.FindAsync(id);
            if (student == null)
            {
                return NotFound();
            }
            return View(student);
        }

        // POST: Students/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,FirstName,LastName,Email,DateOfBirth,PhoneNumber,Address")] Student student)
        {
            if (id != student.Id)
            {
                return NotFound();
            }

            await CheckEmail(student);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(student);
                    if (await SaveUnlessRepeated(student))
                    {
                        TempData["SuccessMessage"] = "Student updated successfully!";
                        return RedirectToAction(nameof(Index));
                    }
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!StudentExists(student.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
            }

            return View(student);
        }

        // GET: Students/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var student = await _context.Students
                .FirstOrDefaultAsync(m => m.Id == id);
            if (student == null)
            {
                return NotFound();
            }

            return View(student);
        }

        // POST: Students/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var student = await _context.Students.FindAsync(id);
            if (student != null)
            {
                _context.Students.Remove(student);
                await _context.SaveChangesAsync();


                TempData["SuccessMessage"] = "Student deleted successfully!";
            }
            else
            {

                TempData["ErrorMessage"] = "Error: Student not found, deletion failed!";
            }
            return RedirectToAction(nameof(Index));
        }

        // Another request saved the same email first. The page then shows the normal error message.
        private async Task<bool> SaveUnlessRepeated(Student student)
        {
            try
            {
                await _context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException error) when (error is not DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();
                await CheckEmail(student);
                if (ModelState.IsValid)
                {
                    throw;
                }
                return false;
            }
        }

        private async Task CheckEmail(Student student)
        {
            if (await _context.Students.AnyAsync(s => s.Email == student.Email && s.Id != student.Id))
            {
                ModelState.AddModelError(nameof(Student.Email), "Another student already uses this email.");
            }
        }

        private bool StudentExists(int id)
        {
            return _context.Students.Any(e => e.Id == id);
        }

        public async Task<IActionResult> DetailsByEmail(string email)
        {
            if (string.IsNullOrEmpty(email))
            {
                return NotFound();
            }

            var student = await _context.Students
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
                        .ThenInclude(c => c.Department)
                .FirstOrDefaultAsync(s => s.Email == email);

            if (student == null)
            {
                return NotFound();
            }

            return View("StudentDetails", student);
        }

    }
}
