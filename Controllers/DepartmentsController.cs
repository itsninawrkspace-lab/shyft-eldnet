
using Employee_Leave_and_Overtime_Management_System.Models;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class DepartmentsController : Controller
    {
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _context;

        public DepartmentsController(
            EmploymentLeaveAndOvertimeManagementDbContext context)
        {
            _context = context;
        }

        // GET: Departments
        public async Task<IActionResult> Index()
        {
            var departments = await _context.Departments
                .Include(d => d.Employees)
                .OrderBy(d => d.DepartmentName)
                .ToListAsync();

            return View(departments);
        }

        // GET: Departments/Create
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Departments/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Department department)
        {
            department.DepartmentName =
                department.DepartmentName?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
            {
                return View(department);
            }

            bool departmentExists = await _context.Departments
                .AnyAsync(d =>
                    d.DepartmentName.ToLower() ==
                    department.DepartmentName.ToLower());

            if (departmentExists)
            {
                ModelState.AddModelError(
                    "DepartmentName",
                    "This department already exists.");

                return View(department);
            }

            _context.Departments.Add(department);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Department added successfully.";

            return RedirectToAction(nameof(Index));
        }

        // GET: Departments/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var department = await _context.Departments
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            return View(department);
        }

        // POST: Departments/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, Department department)
        {
            if (id != department.Id)
            {
                return NotFound();
            }

            department.DepartmentName =
                department.DepartmentName?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
            {
                return View(department);
            }

            bool departmentExists = await _context.Departments
                .AnyAsync(d =>
                    d.Id != id &&
                    d.DepartmentName.ToLower() ==
                    department.DepartmentName.ToLower());

            if (departmentExists)
            {
                ModelState.AddModelError(
                    "DepartmentName",
                    "Another department already uses this name.");

                return View(department);
            }

            var existingDepartment = await _context.Departments
                .FirstOrDefaultAsync(d => d.Id == id);

            if (existingDepartment == null)
            {
                return NotFound();
            }

            existingDepartment.DepartmentName =
                department.DepartmentName;

            existingDepartment.Description =
                department.Description;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Department updated successfully.";

            return RedirectToAction(nameof(Index));
        }

        // GET: Departments/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            return View(department);
        }

        // GET: Departments/Delete/5
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            return View(department);
        }

        // POST: Departments/DeleteConfirmed/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            if (department.Employees != null &&
                department.Employees.Any())
            {
                TempData["ErrorMessage"] =
                    "This department cannot be deleted because it still has assigned employees.";

                return RedirectToAction(nameof(Index));
            }

            _context.Departments.Remove(department);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Department deleted successfully.";

            return RedirectToAction(nameof(Index));
        }
    }
}
