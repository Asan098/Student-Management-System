using MyFirstProject.ViewModels;
using Microsoft.AspNetCore.Authorization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using MyFirstProject.Data;
using MyFirstProject.Models;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace MyFirstProject.Controllers
{
    [Authorize(Roles = "Admin")]
    public class StudentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        private const long MaxPhotoSize = 2 * 1024 * 1024;

        public StudentController(
            ApplicationDbContext context,
            IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

       
        // GET: STUDENT LIST, SEARCH, SORTING AND PAGINATION
        [HttpGet]
        public IActionResult Index(
            string? searchString,
            int pageNumber = 1,
            string? sortOrder = null,
            string? courseFilter = null)
        {
            var students = LoadStudentIndexData(
                searchString,
                pageNumber,
                sortOrder,
                courseFilter);

            ViewData["CurrentFilter"] = searchString;
            ViewBag.CourseOptions = GetCourseOptions();
            ViewBag.CurrentCourseFilter = courseFilter;

            return View(students);
        }

        // POST: ADD STUDENT WITH PHOTO AND COURSE LINK
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(
            Student student,
            IFormFile? photo)
        {
            if (!ModelState.IsValid)
            {
                ViewData["CurrentFilter"] = null;
                ViewBag.CourseOptions = GetCourseOptions();
                return View(LoadStudentIndexData(null, 1));
            }

            var selectedCourse = await FindCourseAsync(student.Course);

            if (selectedCourse == null)
            {
                ModelState.AddModelError(
                    "Course", "Please select a valid course.");

                ViewData["CurrentFilter"] = null;
                ViewBag.CourseOptions = GetCourseOptions();
                return View(LoadStudentIndexData(null, 1));
            }

            var upload = await SavePhotoAsync(photo);

            if (upload.Error != null)
            {
                ModelState.AddModelError("photo", upload.Error);

                ViewData["CurrentFilter"] = null;
                ViewBag.CourseOptions = GetCourseOptions();
                return View(LoadStudentIndexData(null, 1));
            }

            student.Course = selectedCourse.CourseName;
            student.CourseId = selectedCourse.Id;
            student.PhotoPath = upload.PhotoPath;

            _context.Students.Add(student);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Student added successfully!";

            return RedirectToAction(nameof(Index));
        }


        // PREPARE PAGED STUDENT DATA, SEARCH, SORTING AND SUMMARY COUNTS
        private List<Student> LoadStudentIndexData(
            string? searchString,
            int pageNumber,
            string? sortOrder = null,
            string? courseFilter = null)
        {
            const int pageSize = 10;

            var allStudents = _context.Students.AsNoTracking();

            // Summary cards
            ViewBag.TotalStudents = allStudents.Count();

            ViewBag.StudentsWithPhotos = allStudents.Count(
                s => !string.IsNullOrEmpty(s.PhotoPath));

            // COURSE-WISE STUDENT CHART DATA
            var courseStats = allStudents
                .GroupBy(s => s.Course)
                .Select(g => new
                {
                    CourseName = g.Key,
                    TotalStudents = g.Count()
                })
                .OrderBy(x => x.CourseName)
                .ToList();

            ViewBag.CourseChartLabels =
                System.Text.Json.JsonSerializer.Serialize(
                    courseStats.Select(x => x.CourseName));

            ViewBag.CourseChartValues =
                System.Text.Json.JsonSerializer.Serialize(
                    courseStats.Select(x => x.TotalStudents));

            var filteredStudents = allStudents.AsQueryable();

            // Search
            if (!string.IsNullOrWhiteSpace(searchString))
            {
                filteredStudents = filteredStudents.Where(s =>
                    EF.Functions.Like(s.Name, $"%{searchString}%"));
            }
            // COURSE-WISE FILTER
            if (!string.IsNullOrWhiteSpace(courseFilter))
            {
                filteredStudents = filteredStudents.Where(
                    s => s.Course == courseFilter);
            }

            // Sorting options
            ViewBag.SortOrder = sortOrder;

            ViewBag.NameSortParm =
                sortOrder == "name" ? "name_desc" : "name";

            ViewBag.AgeSortParm =
                sortOrder == "age" ? "age_desc" : "age";

            ViewBag.CourseSortParm =
                sortOrder == "course" ? "course_desc" : "course";

            // Apply sorting
            filteredStudents = sortOrder switch
            {
                "name" => filteredStudents.OrderBy(s => s.Name).ThenBy(s => s.Id),

                "name_desc" => filteredStudents.OrderByDescending(s => s.Name).ThenBy(s => s.Id),

                "age" => filteredStudents.OrderBy(s => s.Age).ThenBy(s => s.Id),

                "age_desc" => filteredStudents.OrderByDescending(s => s.Age).ThenBy(s => s.Id),

                "course" => filteredStudents.OrderBy(s => s.Course).ThenBy(s => s.Id),

                "course_desc" => filteredStudents.OrderByDescending(s => s.Course).ThenBy(s => s.Id),

                _ => filteredStudents.OrderBy(s => s.Id)
            };

            // Pagination
            int totalFilteredStudents = filteredStudents.Count();

            int totalPages = (int)Math.Ceiling(
                totalFilteredStudents / (double)pageSize);

            if (totalPages == 0)
            {
                totalPages = 1;
            }

            pageNumber = Math.Max(1, Math.Min(pageNumber, totalPages));

            ViewBag.CurrentPage = pageNumber;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalFilteredStudents = totalFilteredStudents;

            return filteredStudents
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToList();
        }


        // DELETE STUDENT AND ITS PHOTO
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var student = await _context.Students.FindAsync(id);

            if (student == null)
            {
                return NotFound();
            }

            string? oldPhotoPath = student.PhotoPath;

            _context.Students.Remove(student);
            await _context.SaveChangesAsync();

            DeleteStudentPhoto(oldPhotoPath);

            TempData["SuccessMessage"] =
                "Student deleted successfully!";

            return RedirectToAction(nameof(Index));
        }

        // OPEN EXISTING EDIT PAGE
        [HttpGet]
        public IActionResult Edit(int id)
        {
            var student = _context.Students.Find(id);

            if (student == null)
            {
                return NotFound();
            }

            ViewBag.CourseOptions = GetCourseOptions();

            return View(student);
        }

        // UPDATE STUDENT FROM EXISTING EDIT PAGE
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            Student student,
            IFormFile? photo)
        {
            if (id != student.Id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                ViewBag.CourseOptions = GetCourseOptions();
                return View(student);
            }

            var existingStudent = await _context.Students.FindAsync(id);

            if (existingStudent == null)
            {
                return NotFound();
            }

            var selectedCourse = await FindCourseAsync(student.Course);

            if (selectedCourse == null)
            {
                ModelState.AddModelError(
                    "Course", "Please select a valid course.");

                ViewBag.CourseOptions = GetCourseOptions();
                return View(student);
            }

            var upload = await SavePhotoAsync(photo);

            if (upload.Error != null)
            {
                ModelState.AddModelError("photo", upload.Error);
                ViewBag.CourseOptions = GetCourseOptions();

                return View(student);
            }

            string? oldPhotoPath = existingStudent.PhotoPath;

            existingStudent.Name = student.Name;
            existingStudent.Age = student.Age;
            existingStudent.Course = selectedCourse.CourseName;
            existingStudent.CourseId = selectedCourse.Id;

            // Keep the old photo if no new photo was selected.
            if (upload.PhotoPath != null)
            {
                existingStudent.PhotoPath = upload.PhotoPath;
            }

            await _context.SaveChangesAsync();

            if (upload.PhotoPath != null)
            {
                DeleteStudentPhoto(oldPhotoPath);
            }

            TempData["SuccessMessage"] =
                "Student updated successfully!";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE STUDENT FROM POPUP MODAL
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateFromModal(
            Student student,
            IFormFile? photo)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Please enter valid student details."
                });
            }

            var existingStudent =
                await _context.Students.FindAsync(student.Id);

            if (existingStudent == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Student not found."
                });
            }

            var selectedCourse = await FindCourseAsync(student.Course);

            if (selectedCourse == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Please select a valid course."
                });
            }

            var upload = await SavePhotoAsync(photo);

            if (upload.Error != null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = upload.Error
                });
            }

            string? oldPhotoPath = existingStudent.PhotoPath;

            existingStudent.Name = student.Name;
            existingStudent.Age = student.Age;
            existingStudent.Course = selectedCourse.CourseName;
            existingStudent.CourseId = selectedCourse.Id;

            // Keep the old photo unless a new photo is uploaded.
            if (upload.PhotoPath != null)
            {
                existingStudent.PhotoPath = upload.PhotoPath;
            }

            await _context.SaveChangesAsync();

            if (upload.PhotoPath != null)
            {
                DeleteStudentPhoto(oldPhotoPath);
            }

            return Json(new
            {
                success = true,
                message = "Student updated successfully!",
                photoPath = existingStudent.PhotoPath
            });
        }

        // GET COURSE OPTIONS FOR DROPDOWNS
        private List<string> GetCourseOptions()
        {
            return _context.Courses
                .AsNoTracking()
                .OrderBy(c => c.CourseName)
                .Select(c => c.CourseName)
                .ToList();
        }


        // DOWNLOAD STUDENT IMPORT EXCEL TEMPLATE
        [HttpGet]
        public IActionResult DownloadImportTemplate()
        {
            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add("Students");

            // Excel headings
            worksheet.Cell(1, 1).Value = "Name";
            worksheet.Cell(1, 2).Value = "Age";
            worksheet.Cell(1, 3).Value = "Course";

            // Professional header styling
            var header = worksheet.Range("A1:C1");

            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;

            header.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#2563EB");

            header.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            header.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            worksheet.Row(1).Height = 28;

            worksheet.Column(1).Width = 25;
            worksheet.Column(2).Width = 12;
            worksheet.Column(3).Width = 28;

            worksheet.SheetView.FreezeRows(1);
            worksheet.Range("A1:C1").SetAutoFilter();

            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Student_Import_Template.xlsx");
        }



        // IMPORT MULTIPLE STUDENTS FROM EXCEL
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportFromExcel(IFormFile? excelFile)
        {
            if (excelFile == null || excelFile.Length == 0)
            {
                TempData["ImportError"] = "Please select an Excel file.";
                return RedirectToAction(nameof(Index));
            }

            if (Path.GetExtension(excelFile.FileName)
                .Equals(".xlsx", StringComparison.OrdinalIgnoreCase) == false)
            {
                TempData["ImportError"] = "Only .xlsx Excel files are allowed.";
                return RedirectToAction(nameof(Index));
            }

            if (excelFile.Length > 5 * 1024 * 1024)
            {
                TempData["ImportError"] = "Excel file must not exceed 5 MB.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                using var stream = new MemoryStream();
                await excelFile.CopyToAsync(stream);
                stream.Position = 0;

                using var workbook = new XLWorkbook(stream);

                var worksheet = workbook.Worksheets.FirstOrDefault();

                if (worksheet == null)
                {
                    TempData["ImportError"] = "No worksheet found.";
                    return RedirectToAction(nameof(Index));
                }

                // Validate Excel column headings
                bool validHeaders =
                    worksheet.Cell(1, 1).GetString().Trim()
                        .Equals("Name", StringComparison.OrdinalIgnoreCase) &&
                    worksheet.Cell(1, 2).GetString().Trim()
                        .Equals("Age", StringComparison.OrdinalIgnoreCase) &&
                    worksheet.Cell(1, 3).GetString().Trim()
                        .Equals("Course", StringComparison.OrdinalIgnoreCase);

                if (!validHeaders)
                {
                    TempData["ImportError"] =
                        "Excel columns must be: Name, Age, Course.";

                    return RedirectToAction(nameof(Index));
                }

                var courses = await _context.Courses
                    .AsNoTracking()
                    .ToListAsync();

                var existingStudents = await _context.Students
                    .AsNoTracking()
                    .Select(s => new { s.Name, s.Age, s.Course })
                    .ToListAsync();

                // Prevent duplicate student records
                var existingKeys = new HashSet<string>(
                    existingStudents.Select(s =>
                        $"{s.Name.Trim()}|{s.Age}|{s.Course.Trim()}"),
                    StringComparer.OrdinalIgnoreCase);

                int imported = 0;
                int skipped = 0;

                var rowWarnings = new List<string>();

                foreach (var row in worksheet.RowsUsed()
                             .Where(r => r.RowNumber() > 1))
                {
                    int rowNumber = row.RowNumber();

                    string name = row.Cell(1).GetString().Trim();
                    string ageText = row.Cell(2).GetString().Trim();
                    string courseName = row.Cell(3).GetString().Trim();

                    // Ignore completely blank rows
                    if (string.IsNullOrWhiteSpace(name) &&
                        string.IsNullOrWhiteSpace(ageText) &&
                        string.IsNullOrWhiteSpace(courseName))
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(name) ||
                        !int.TryParse(ageText, out int age) ||
                        age < 1 || age > 120 ||
                        string.IsNullOrWhiteSpace(courseName))
                    {
                        skipped++;
                        rowWarnings.Add($"Row {rowNumber}: Invalid student details.");
                        continue;
                    }

                    var selectedCourse = courses.FirstOrDefault(c =>
                        string.Equals(
                            c.CourseName.Trim(),
                            courseName,
                            StringComparison.OrdinalIgnoreCase));

                    if (selectedCourse == null)
                    {
                        skipped++;
                        rowWarnings.Add($"Row {rowNumber}: Course not found.");
                        continue;
                    }

                    string duplicateKey =
                        $"{name}|{age}|{selectedCourse.CourseName.Trim()}";

                    if (!existingKeys.Add(duplicateKey))
                    {
                        skipped++;
                        rowWarnings.Add($"Row {rowNumber}: Duplicate student.");
                        continue;
                    }

                    var student = new Student
                    {
                        Name = name,
                        Age = age,
                        Course = selectedCourse.CourseName,
                        CourseId = selectedCourse.Id,
                        PhotoPath = null
                    };

                    _context.Students.Add(student);
                    imported++;
                }

                if (imported > 0)
                {
                    await _context.SaveChangesAsync();

                    TempData["ImportSuccess"] =
                        $"{imported} student(s) imported successfully. " +
                        $"{skipped} row(s) skipped.";
                }
                else
                {
                    TempData["ImportError"] =
                        "No valid new students found. Please check your Excel file.";
                }

                if (rowWarnings.Count > 0)
                {
                    TempData["ImportWarnings"] =
                        string.Join(" | ", rowWarnings.Take(5));
                }
            }
            catch (Exception)
            {
                TempData["ImportError"] =
                    "Excel file could not be read. Please check the file format.";
            }

            return RedirectToAction(nameof(Index));
        }


        // FIND A VALID COURSE BY ITS NAME
        private async Task<Course?> FindCourseAsync(string? courseName)
        {
            if (string.IsNullOrWhiteSpace(courseName))
            {
                return null;
            }

            string cleanName = courseName.Trim();

            return await _context.Courses
                .FirstOrDefaultAsync(c => c.CourseName == cleanName);
        }

        // SAVE AND VALIDATE UPLOADED PHOTO
        private async Task<(string? PhotoPath, string? Error)>
            SavePhotoAsync(IFormFile? photo)
        {
            if (photo == null || photo.Length == 0)
            {
                return (null, null);
            }

            if (photo.Length > MaxPhotoSize)
            {
                return (null, "Photo size must not exceed 2 MB.");
            }

            string extension =
                Path.GetExtension(photo.FileName).ToLowerInvariant();

            if (extension != ".jpg" &&
                extension != ".jpeg" &&
                extension != ".png")
            {
                return (null, "Only JPG, JPEG and PNG photos are allowed.");
            }

            // Check the file signature as well as the extension.
            byte[] header = new byte[8];
            int bytesRead;

            await using (var input = photo.OpenReadStream())
            {
                bytesRead = await input.ReadAsync(
                    header.AsMemory(0, header.Length));
            }

            bool isJpeg =
                bytesRead >= 3 &&
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF;

            bool isPng =
                bytesRead >= 8 &&
                header[0] == 0x89 &&
                header[1] == 0x50 &&
                header[2] == 0x4E &&
                header[3] == 0x47 &&
                header[4] == 0x0D &&
                header[5] == 0x0A &&
                header[6] == 0x1A &&
                header[7] == 0x0A;

            if (!((extension == ".jpg" || extension == ".jpeg")
                    && isJpeg)
                && !(extension == ".png" && isPng))
            {
                return (null,
                    "The file is not a valid JPG, JPEG or PNG image.");
            }

            string folder = GetStudentPhotosDirectory();
            Directory.CreateDirectory(folder);

            string fileName = $"{Guid.NewGuid():N}{extension}";
            string fullPath = Path.Combine(folder, fileName);

            await using (var output = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write))
            {
                await photo.CopyToAsync(output);
            }

            return ($"/uploads/students/{fileName}", null);
        }

        // STUDENT PHOTO STORAGE DIRECTORY
        private string GetStudentPhotosDirectory()
        {
            string webRoot = _environment.WebRootPath;

            if (string.IsNullOrWhiteSpace(webRoot))
            {
                webRoot = Path.Combine(
                    _environment.ContentRootPath,
                    "wwwroot");
            }

            return Path.Combine(webRoot, "uploads", "students");
        }

        // DELETE ONLY FILES FROM THE STUDENT PHOTO FOLDER
        private void DeleteStudentPhoto(string? photoPath)
        {
            if (string.IsNullOrWhiteSpace(photoPath) ||
                !photoPath.StartsWith(
                    "/uploads/students/",
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string fileName = Path.GetFileName(
                photoPath.Replace('/', Path.DirectorySeparatorChar));

            if (string.IsNullOrWhiteSpace(fileName))
            {
                return;
            }

            string folder = Path.GetFullPath(
                GetStudentPhotosDirectory());

            string fullPath = Path.GetFullPath(
                Path.Combine(folder, fileName));

            if (!fullPath.StartsWith(
                folder + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }

        // DASHBOARD
        [HttpGet]
        public IActionResult Dashboard()
        {
            var students = _context.Students;


            // Current Month Date Range
            var today = DateTime.Today;

            var startDate = new DateTime(
                today.Year, today.Month, 1);

            var endDate = startDate.AddMonths(1);

            // Calculate Low Attendance Students
            int lowAttendanceCount = _context.Attendances
                .AsNoTracking()
                .Where(a =>
                    a.AttendanceDate >= startDate &&
                    a.AttendanceDate < endDate &&
                    (a.Status == "Present" ||
                     a.Status == "Absent") &&
                    students.Any(s => s.Id == a.StudentId))
                .GroupBy(a => a.StudentId)
                .Where(g =>
                    g.Count(a => a.Status == "Present") * 100.0
                    < g.Count() * 75.0)
                .Count();


            var dashboard = new DashboardViewModel
            {
                TotalStudents = students.Count(),

                LowAttendanceCount = lowAttendanceCount,

                // Count all courses, including courses with no students.
                TotalCourses = _context.Courses.Count(),

                TotalFees = _context.Courses
                    .Select(c => (decimal?)c.Fees)
                    .Sum() ?? 0m,

                AverageAge = students.Any()
                    ? Math.Round(
                        students.Average(s => (double)s.Age), 1)
                    : 0,

                RecentStudents = students
                    .OrderByDescending(s => s.Id)
                    .Take(5)
                    .ToList(),

                // Show every course, even when StudentCount is zero.
                CourseSummaries = _context.Courses
                    .Select(course => new CourseSummary
                    {
                        CourseName = course.CourseName,
                        Fees = course.Fees,

                        StudentCount = _context.Students.Count(student =>
                            student.CourseId == course.Id ||
                            (student.CourseId == null &&
                             student.Course == course.CourseName))
                    })
                    .OrderByDescending(c => c.StudentCount)
                    .ThenBy(c => c.CourseName)
                    .ToList()
            };

            // COURSE-WISE CHART DATA FOR MAIN DASHBOARD
            ViewBag.CourseChartLabels =
                System.Text.Json.JsonSerializer.Serialize(
                    dashboard.CourseSummaries.Select(c => c.CourseName));

            ViewBag.CourseChartValues =
                System.Text.Json.JsonSerializer.Serialize(
                    dashboard.CourseSummaries.Select(c => c.StudentCount));

            return View(dashboard);
        }

        // EXPORT STUDENTS TO EXCEL; honors the current name search filter.

        [HttpGet]
        public IActionResult ExportToExcel(
    string? searchString,
    string? courseFilter,
    string? sortOrder)
        {

            var studentsQuery = _context.Students
                .AsNoTracking()
                .AsQueryable();

            // Apply name search
            if (!string.IsNullOrWhiteSpace(searchString))
            {
                studentsQuery = studentsQuery.Where(s =>
                    EF.Functions.Like(s.Name, $"%{searchString}%"));
            }

            // Apply course filter
            if (!string.IsNullOrWhiteSpace(courseFilter))
            {
                studentsQuery = studentsQuery.Where(
                    s => s.Course == courseFilter);
            }

            // Apply sorting
            studentsQuery = sortOrder switch
            {
                "name" => studentsQuery.OrderBy(s => s.Name).ThenBy(s => s.Id),
                "name_desc" => studentsQuery.OrderByDescending(s => s.Name).ThenBy(s => s.Id),
                "age" => studentsQuery.OrderBy(s => s.Age).ThenBy(s => s.Id),
                "age_desc" => studentsQuery.OrderByDescending(s => s.Age).ThenBy(s => s.Id),
                "course" => studentsQuery.OrderBy(s => s.Course).ThenBy(s => s.Id),
                "course_desc" => studentsQuery.OrderByDescending(s => s.Course).ThenBy(s => s.Id),
                _ => studentsQuery.OrderBy(s => s.Id)
            };

            var students = studentsQuery.ToList();


            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Students");

            // Column headings
            worksheet.Cell(1, 1).Value = "Student ID";
            worksheet.Cell(1, 2).Value = "Student Name";
            worksheet.Cell(1, 3).Value = "Age";
            worksheet.Cell(1, 4).Value = "Course";

            // Professional header style
            var header = worksheet.Range(1, 1, 1, 4);
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#198754");
            header.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            // Export student records
            for (int i = 0; i < students.Count; i++)
            {
                int row = i + 2;

                worksheet.Cell(row, 1).Value = students[i].Id;
                worksheet.Cell(row, 2).Value = students[i].Name;
                worksheet.Cell(row, 3).Value = students[i].Age;
                worksheet.Cell(row, 4).Value = students[i].Course;
            }

            // Total students summary
            int totalRow = students.Count + 2;

            worksheet.Range(totalRow, 1, totalRow, 3).Merge();
            worksheet.Cell(totalRow, 1).Value = "TOTAL STUDENTS";
            worksheet.Cell(totalRow, 4).Value = students.Count;

            var total = worksheet.Range(totalRow, 1, totalRow, 4);
            total.Style.Font.Bold = true;
            total.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#D1FAE5");

            // Borders
            var report = worksheet.Range(1, 1, totalRow, 4);
            report.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;
            report.Style.Border.InsideBorder =
                XLBorderStyleValues.Thin;

            // Filters only on column headings and student records
            worksheet.Range(1, 1, students.Count + 1, 4)
                .SetAutoFilter();

            // Keep headings visible while scrolling
            worksheet.SheetView.FreezeRows(1);

            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Students.xlsx");

        }

        // EXPORT STUDENTS TO PDF
        [HttpGet]
        [HttpGet]
        public IActionResult ExportToPdf(
    string? searchString,
    string? courseFilter = null,
    string? sortOrder = null)
        {

            var studentsQuery = _context.Students
                .AsNoTracking()
                .AsQueryable();

            // Apply name search
            if (!string.IsNullOrWhiteSpace(searchString))
            {
                studentsQuery = studentsQuery.Where(s =>
                    EF.Functions.Like(s.Name, $"%{searchString}%"));
            }

            // Apply course filter
            if (!string.IsNullOrWhiteSpace(courseFilter))
            {
                studentsQuery = studentsQuery.Where(
                    s => s.Course == courseFilter);
            }

            // Apply sorting
            studentsQuery = sortOrder switch
            {
                "name" => studentsQuery.OrderBy(s => s.Name).ThenBy(s => s.Id),
                "name_desc" => studentsQuery.OrderByDescending(s => s.Name).ThenBy(s => s.Id),
                "age" => studentsQuery.OrderBy(s => s.Age).ThenBy(s => s.Id),
                "age_desc" => studentsQuery.OrderByDescending(s => s.Age).ThenBy(s => s.Id),
                "course" => studentsQuery.OrderBy(s => s.Course).ThenBy(s => s.Id),
                "course_desc" => studentsQuery.OrderByDescending(s => s.Course).ThenBy(s => s.Id),
                _ => studentsQuery.OrderBy(s => s.Id)
            };

            var students = studentsQuery.ToList();


            var pdf = Document.Create(document =>
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(30);
                    page.DefaultTextStyle(style => style.FontSize(10));

                    page.Header()
                        .Column(column =>
                        {
                            column.Item()
                                .Text("STUDENT MANAGEMENT SYSTEM")
                                .FontSize(20)
                                .Bold()
                                .FontColor(Colors.Green.Darken2);

                            column.Item()
                                .Text("Student Report")
                                .FontSize(12);
                        });

                    page.Content()
                        .PaddingVertical(15)
                        .Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(65);
                                columns.RelativeColumn(3);
                                columns.ConstantColumn(55);
                                columns.RelativeColumn(3);
                            });

                            table.Header(header =>
                            {
                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Student ID")
                                    .FontColor(Colors.White)
                                    .Bold();

                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Student Name")
                                    .FontColor(Colors.White)
                                    .Bold();

                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Age")
                                    .FontColor(Colors.White)
                                    .Bold();

                                header.Cell()
                                    .Background(Colors.Green.Darken2)
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text("Course")
                                    .FontColor(Colors.White)
                                    .Bold();
                            });

                            foreach (var student in students)
                            {
                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text(student.Id.ToString());

                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text(student.Name ?? "");

                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text(student.Age.ToString());

                                table.Cell()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(6)
                                    .Text(student.Course ?? "");
                            }

                            table.Cell()
                                .ColumnSpan(3)
                                .Background(Colors.Green.Lighten4)
                                .Border(1)
                                .Padding(6)
                                .Text("TOTAL STUDENTS")
                                .Bold();

                            table.Cell()
                                .Background(Colors.Green.Lighten4)
                                .Border(1)
                                .Padding(6)
                                .Text(students.Count.ToString())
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
                "Students.pdf");
        }

    }
}