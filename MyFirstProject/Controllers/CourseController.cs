
using Microsoft.AspNetCore.Mvc;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.IO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using MyFirstProject.Data;
using MyFirstProject.Models;

namespace MyFirstProject.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CourseController : Controller

    {
        private readonly ApplicationDbContext _context;

        public CourseController(ApplicationDbContext context)
        {
            _context = context;
        }

        // COURSE LIST AND SEARCH
        [HttpGet]
        public async Task<IActionResult> Index(string? searchString)
        {
            var courses = _context.Courses.AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchString))
            {
                courses = courses.Where(c =>
                    EF.Functions.Like(
                        c.CourseName, $"%{searchString}%"));
            }

            ViewData["CurrentFilter"] = searchString;

            return View(await courses
                .OrderBy(c => c.CourseName)
                .ToListAsync());
        }

        // OPEN CREATE PAGE
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // SAVE NEW COURSE
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Course course)
        {
            if (!ModelState.IsValid)
            {
                return View(course);
            }

            bool alreadyExists = await _context.Courses
                .AnyAsync(c => c.CourseName == course.CourseName);

            if (alreadyExists)
            {
                ModelState.AddModelError(
                    "CourseName", "This course already exists.");

                return View(course);
            }

            _context.Courses.Add(course);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Course added successfully!";

            return RedirectToAction(nameof(Index));
        }

        // OPEN EDIT PAGE
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var course = await _context.Courses.FindAsync(id);

            if (course == null)
            {
                return NotFound();
            }

            return View(course);
        }

        // UPDATE COURSE
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Course course)
        {
            if (id != course.Id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                return View(course);
            }

            var existingCourse = await _context.Courses.FindAsync(id);

            if (existingCourse == null)
            {
                return NotFound();
            }

            bool duplicateName = await _context.Courses.AnyAsync(c =>
                c.Id != id &&
                c.CourseName == course.CourseName);

            if (duplicateName)
            {
                ModelState.AddModelError(
                    "CourseName", "This course already exists.");

                return View(course);
            }

            string oldCourseName = existingCourse.CourseName;

            existingCourse.CourseName = course.CourseName.Trim();
            existingCourse.Duration = course.Duration;
            existingCourse.Fees = course.Fees;

            // Keep the legacy Student.Course text in sync.
            if (oldCourseName != existingCourse.CourseName)
            {
                var linkedStudents = await _context.Students
                    .Where(s => s.CourseId == id)
                    .ToListAsync();

                foreach (var student in linkedStudents)
                {
                    student.Course = existingCourse.CourseName;
                }
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Course updated successfully!";

            return RedirectToAction(nameof(Index));
        }

        // VIEW COURSE DETAILS
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var course = await _context.Courses.FindAsync(id);

            if (course == null)
            {
                return NotFound();
            }

            return View(course);
        }

        // OPEN DELETE CONFIRMATION PAGE
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var course = await _context.Courses.FindAsync(id);

            if (course == null)
            {
                return NotFound();
            }

            ViewBag.LinkedStudentCount = await _context.Students
                .CountAsync(s =>
                    s.CourseId == id ||
                    (s.CourseId == null &&
                     s.Course == course.CourseName));

            return View(course);
        }

        // DELETE COURSE ONLY WHEN NO STUDENTS ARE LINKED
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var course = await _context.Courses.FindAsync(id);

            if (course == null)
            {
                return NotFound();
            }

            bool hasStudents = await _context.Students.AnyAsync(s =>
                s.CourseId == id ||
                (s.CourseId == null &&
                 s.Course == course.CourseName));

            if (hasStudents)
            {
                TempData["ErrorMessage"] =
                    "This course cannot be deleted because students are linked to it.";

                return RedirectToAction(nameof(Index));
            }

            _context.Courses.Remove(course);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Course deleted successfully!";

            return RedirectToAction(nameof(Index));
        }

        // EXPORT COURSES TO EXCEL


        [HttpGet]
        public async Task<IActionResult> ExportToExcel(string? searchString)
        {
            var coursesQuery = _context.Courses.AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchString))
            {
                coursesQuery = coursesQuery.Where(c =>
                    EF.Functions.Like(
                        c.CourseName, $"%{searchString}%"));
            }

            var courses = await coursesQuery
                .OrderBy(c => c.CourseName)
                .ToListAsync();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Courses");

            // Column headings
            worksheet.Cell(1, 1).Value = "Course ID";
            worksheet.Cell(1, 2).Value = "Course Name";
            worksheet.Cell(1, 3).Value = "Duration";
            worksheet.Cell(1, 4).Value = "Fees (₹)";

            // Professional header style
            var header = worksheet.Range(1, 1, 1, 4);
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#198754");
            header.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            // Course records
            for (int i = 0; i < courses.Count; i++)
            {
                int row = i + 2;

                worksheet.Cell(row, 1).Value = courses[i].Id;
                worksheet.Cell(row, 2).Value = courses[i].CourseName;
                worksheet.Cell(row, 3).Value = courses[i].Duration;
                worksheet.Cell(row, 4).Value = courses[i].Fees;
            }

            // Total fees row
            int totalRow = courses.Count + 2;

            worksheet.Cell(totalRow, 3).Value = "TOTAL FEES";
            worksheet.Cell(totalRow, 4).Value =
                courses.Sum(c => c.Fees);

            var totalRange = worksheet.Range(totalRow, 3, totalRow, 4);
            totalRange.Style.Font.Bold = true;
            totalRange.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#D1FAE5");

            // Rupee currency format
            worksheet.Column(4).Style.NumberFormat.Format =
                "\"₹\"#,##0.00";

            // Borders for the report
            var report = worksheet.Range(1, 1, totalRow, 4);
            report.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;
            report.Style.Border.InsideBorder =
                XLBorderStyleValues.Thin;

            // Filters only on headings and course records
            worksheet.Range(1, 1, courses.Count + 1, 4)
                .SetAutoFilter();

            // Keep headings visible while scrolling
            worksheet.SheetView.FreezeRows(1);

            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Courses.xlsx");
        }


        // EXPORT COURSES TO PDF
        [HttpGet]
        public async Task<IActionResult> ExportToPdf(string? searchString)
        {
            var coursesQuery = _context.Courses.AsQueryable();

            // Apply the search filter, if provided
            if (!string.IsNullOrWhiteSpace(searchString))
            {
                coursesQuery = coursesQuery.Where(c =>
                    EF.Functions.Like(
                        c.CourseName, $"%{searchString}%"));
            }

            var courses = await coursesQuery
                .OrderBy(c => c.CourseName)
                .ToListAsync();

            var totalFees = courses.Sum(c => c.Fees);

            var pdf = Document.Create(document =>
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(30);
                    page.DefaultTextStyle(style => style.FontSize(10));

                    page.Header().Column(column =>
                    {
                        column.Item()
                            .Text("COURSE MANAGEMENT SYSTEM")
                            .FontSize(20)
                            .Bold()
                            .FontColor(Colors.Green.Darken2);

                        column.Item()
                            .Text("Course Report")
                            .FontSize(12);
                    });

                    page.Content()
                        .PaddingVertical(15)
                        .Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(55);
                                columns.RelativeColumn(3);
                                columns.RelativeColumn(2);
                                columns.RelativeColumn(2);
                            });

                            table.Header(header =>
                            {
                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Course ID")
                                    .FontColor(Colors.White)
                                    .Bold();

                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Course Name")
                                    .FontColor(Colors.White)
                                    .Bold();

                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Duration")
                                    .FontColor(Colors.White)
                                    .Bold();

                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Fees (INR)")
                                    .FontColor(Colors.White)
                                    .Bold();
                            });

                            foreach (var course in courses)
                            {
                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text(course.Id.ToString());

                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text(course.CourseName ?? "");

                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text(course.Duration ?? "");

                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("₹" + course.Fees.ToString(
                                        "N2",
                                        System.Globalization.CultureInfo
                                            .GetCultureInfo("en-IN")));
                            }

                            table.Cell()
                                .ColumnSpan(3)
                                .Background(Colors.Green.Lighten4)
                                .Border(1)
                                .Padding(6)
                                .Text("TOTAL FEES")
                                .Bold();

                            table.Cell()
                                .Background(Colors.Green.Lighten4)
                                .Border(1)
                                .Padding(6)
                                .Text("₹" + totalFees.ToString(
                                    "N2",
                                    System.Globalization.CultureInfo
                                        .GetCultureInfo("en-IN")))
                                .Bold();
                        });

                    page.Footer()
                        .AlignCenter()
                        .Text(text =>
                        {
                            text.Span("Page ");
                            text.CurrentPageNumber();
                        });
                });
            }).GeneratePdf();

            return File(
                pdf,
                "application/pdf",
                "Courses.pdf");
        }


    }

} 