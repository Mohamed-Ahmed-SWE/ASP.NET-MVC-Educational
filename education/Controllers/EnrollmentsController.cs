using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Education.Data;
using Education.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Authorization;
using education.Models;

namespace Education.Controllers
{
    [Authorize(Roles = clsRoles.roleAdmin)]
    public class EnrollmentsController : Controller
    {
        private readonly AppDbContext _context;

        public EnrollmentsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Enrollments
        public async Task<IActionResult> Index()
        {
            var enrollments = await _context.Enrollments
                .Include(e => e.Course)
                    .ThenInclude(c => c.Department)
                .Include(e => e.Student)
                .ToListAsync();
            return View(enrollments);
        }

        // GET: Enrollments/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var enrollment = await _context.Enrollments
                .Include(e => e.Course)
                    .ThenInclude(c => c.Department)
                .Include(e => e.Student)
                .FirstOrDefaultAsync(m => m.EnrollmentId == id);
            if (enrollment == null)
            {
                return NotFound();
            }

            return View(enrollment);
        }

        // GET: Enrollments/Create
        public IActionResult Create()
        {
            ViewData["CourseId"] = new SelectList(_context.Courses, "CourseId", "Name");
            ViewData["StudentId"] = new SelectList(_context.Students, "Id", "Email");
            return View();
        }

        // POST: Enrollments/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("EnrollmentId,StudentId,CourseId,EnrollmentDate")] Enrollment enrollment)
        {
            await CheckEnrollment(enrollment);

            if (ModelState.IsValid)
            {
                _context.Add(enrollment);
                if (await SaveUnlessRepeated(enrollment))
                {
                    TempData["SuccessMessage"] = "Enrollment created successfully!";
                    return RedirectToAction(nameof(Index));
                }
            }

            ViewData["CourseId"] = new SelectList(_context.Courses, "CourseId", "Name", enrollment.CourseId);
            ViewData["StudentId"] = new SelectList(_context.Students, "Id", "Email", enrollment.StudentId);
            return View(enrollment);
        }

        // GET: Enrollments/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var enrollment = await _context.Enrollments.FindAsync(id);
            if (enrollment == null)
            {
                return NotFound();
            }
            ViewData["CourseId"] = new SelectList(_context.Courses, "CourseId", "Name", enrollment.CourseId);
            ViewData["StudentId"] = new SelectList(_context.Students, "Id", "Email", enrollment.StudentId);
            return View(enrollment);
        }

        // POST: Enrollments/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("EnrollmentId,StudentId,CourseId,EnrollmentDate")] Enrollment enrollment)
        {
            if (id != enrollment.EnrollmentId)
            {
                return NotFound();
            }

            await CheckEnrollment(enrollment);

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(enrollment);
                    if (await SaveUnlessRepeated(enrollment))
                    {
                        TempData["SuccessMessage"] = "Enrollment updated successfully!";
                        return RedirectToAction(nameof(Index));
                    }
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!EnrollmentExists(enrollment.EnrollmentId))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
            }

            ViewData["CourseId"] = new SelectList(_context.Courses, "CourseId", "Name", enrollment.CourseId);
            ViewData["StudentId"] = new SelectList(_context.Students, "Id", "Email", enrollment.StudentId);
            return View(enrollment);
        }

        // GET: Enrollments/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var enrollment = await _context.Enrollments
                .Include(e => e.Course)
                    .ThenInclude(c => c.Department)
                .Include(e => e.Student)
                .FirstOrDefaultAsync(m => m.EnrollmentId == id);
            if (enrollment == null)
            {
                return NotFound();
            }

            return View(enrollment);
        }

        // POST: Enrollments/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var enrollment = await _context.Enrollments.FindAsync(id);
            if (enrollment == null)
            {
                return Json(new { success = false, message = "Enrollment not found." });
            }

            _context.Enrollments.Remove(enrollment);
            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        // Another request saved the same enrollment first. The page then shows the normal error message.
        private async Task<bool> SaveUnlessRepeated(Enrollment enrollment)
        {
            try
            {
                await _context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException error) when (error is not DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();
                await CheckEnrollment(enrollment);
                if (ModelState.IsValid)
                {
                    throw;
                }
                return false;
            }
        }

        private async Task CheckEnrollment(Enrollment enrollment)
        {
            if (!await _context.Students.AnyAsync(s => s.Id == enrollment.StudentId))
            {
                ModelState.AddModelError(nameof(Enrollment.StudentId), "Choose a student from the list.");
            }

            if (!await _context.Courses.AnyAsync(c => c.CourseId == enrollment.CourseId))
            {
                ModelState.AddModelError(nameof(Enrollment.CourseId), "Choose a course from the list.");
            }

            if (await _context.Enrollments.AnyAsync(e => e.StudentId == enrollment.StudentId
                && e.CourseId == enrollment.CourseId && e.EnrollmentId != enrollment.EnrollmentId))
            {
                ModelState.AddModelError("", "This student is already enrolled in this course.");
            }
        }

        private bool EnrollmentExists(int id)
        {
            return _context.Enrollments.Any(e => e.EnrollmentId == id);
        }
    }
}
