
using Microsoft.AspNetCore.Authorization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MyFirstProject.ViewModels;
using MyFirstProject.Data;
using MyFirstProject.Models;

namespace MyFirstProject.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AttendanceController(ApplicationDbContext context)
        {
            _context = context;
        }



        // Attendance records display karna aur advanced filters

        public async Task<IActionResult> Index(
            int? studentId,
            string? status,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1)

        {
            var query = _context.Attendances
                .Include(a => a.Student)
                .AsQueryable();

            // Student-wise filter
            if (studentId.HasValue)
            {
                query = query.Where(a =>
                    a.StudentId == studentId.Value);
            }

            // Present / Absent filter
            if (status == "Present" || status == "Absent")
            {
                query = query.Where(a => a.Status == status);
            }

            // Date Range Validation
            bool invalidDateRange =
                fromDate.HasValue &&
                toDate.HasValue &&
                fromDate.Value.Date > toDate.Value.Date;

            if (invalidDateRange)
            {
                ViewBag.DateRangeError =
                    "From Date cannot be later than To Date.";

                query = query.Where(a => false);
            }
            else
            {
                // From Date filter
                if (fromDate.HasValue)
                {
                    var startDate = fromDate.Value.Date;

                    query = query.Where(a =>
                        a.AttendanceDate >= startDate);
                }

                // To Date filter
                if (toDate.HasValue)
                {
                    var endDate = toDate.Value.Date.AddDays(1);

                    query = query.Where(a =>
                        a.AttendanceDate < endDate);
                }
            }


            const int pageSize = 10;

            // Invalid page number ko handle karna
            if (page < 1)
            {
                page = 1;
            }

            // Total filtered records count
            int totalRecords = await query.CountAsync();

            int totalPresent = await query.CountAsync(
                a => a.Status == "Present");

            int totalAbsent = await query.CountAsync(
                a => a.Status == "Absent");

            ViewBag.TotalPresent = totalPresent;
            ViewBag.TotalAbsent = totalAbsent;


            // Total pages calculate karna
            int totalPages = (int)Math.Ceiling(
                totalRecords / (double)pageSize);

            // Page number limit ke andar rakhna
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            // Sirf current page ke 10 records load karna
            var attendance = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ThenBy(a => a.Student!.Name)
                .ThenBy(a => a.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // Pagination details View ko bhejna
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalRecords = totalRecords;
            ViewBag.PageSize = pageSize;


            var students = await _context.Students
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .ToListAsync();

            ViewBag.Students = new SelectList(
                students,
                "Id",
                "Name",
                studentId);

            ViewBag.SelectedStudentId = studentId;
            ViewBag.SelectedStatus = status;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");

            return View(attendance);
        }



        // Attendance details view karna
        [HttpGet]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var attendance = await _context.Attendances
                .Include(a => a.Student)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (attendance == null)
            {
                return NotFound();
            }

            return View(attendance);
        }


        // FILTERED ATTENDANCE RECORDS TO EXCEL
        [HttpGet]
        public async Task<IActionResult> ExportFilteredToExcel(
            int? studentId,
            string? status,
            DateTime? fromDate,
            DateTime? toDate)
        {

            if (fromDate.HasValue &&
                toDate.HasValue &&
                fromDate.Value.Date > toDate.Value.Date)
            {
                return BadRequest(
                    "From Date cannot be later than To Date.");
            }

            var query = _context.Attendances
                .Include(a => a.Student)
                .AsNoTracking()
                .AsQueryable();

            if (studentId.HasValue)
            {
                query = query.Where(a =>
                    a.StudentId == studentId.Value);
            }

            if (status == "Present" || status == "Absent")
            {
                query = query.Where(a => a.Status == status);
            }

            if (fromDate.HasValue)
            {
                var startDate = fromDate.Value.Date;

                query = query.Where(a =>
                    a.AttendanceDate >= startDate);
            }

            if (toDate.HasValue)
            {
                var endDate = toDate.Value.Date.AddDays(1);

                query = query.Where(a =>
                    a.AttendanceDate < endDate);
            }

            var records = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ThenBy(a => a.Student!.Name)
                .ToListAsync();

            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add(
                "Attendance Records");

            // TITLE
            worksheet.Range("A1:F1").Merge();

            worksheet.Cell("A1").Value =
                "STUDENT ATTENDANCE RECORDS";

            worksheet.Cell("A1").Style.Font.Bold = true;
            worksheet.Cell("A1").Style.Font.FontSize = 16;
            worksheet.Cell("A1").Style.Font.FontColor =
                XLColor.White;

            worksheet.Cell("A1").Style.Fill.BackgroundColor =
                XLColor.FromHtml("#2563EB");

            worksheet.Cell("A1").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Row(1).Height = 30;

            // HEADERS
            worksheet.Cell("A3").Value = "Attendance ID";
            worksheet.Cell("B3").Value = "Student Name";
            worksheet.Cell("C3").Value = "Attendance Date";
            worksheet.Cell("D3").Value = "Day";
            worksheet.Cell("E3").Value = "Status";
            worksheet.Cell("F3").Value = "Remarks";

            var header = worksheet.Range("A3:F3");

            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;

            header.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#2563EB");

            header.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            // ATTENDANCE DATA
            int row = 4;

            foreach (var record in records)
            {
                worksheet.Cell(row, 1).Value = record.Id;

                worksheet.Cell(row, 2).Value =
                    record.Student?.Name ?? "Unknown";

                worksheet.Cell(row, 3).Value =
                    record.AttendanceDate;

                worksheet.Cell(row, 3).Style.DateFormat.Format =
                    "dd MMM yyyy";

                worksheet.Cell(row, 4).Value =
                    record.AttendanceDate.ToString("dddd");

                worksheet.Cell(row, 5).Value =
                    record.Status;

                worksheet.Cell(row, 6).Value =
                    record.Remarks ?? "-";

                if (record.Status == "Present")
                {
                    worksheet.Cell(row, 5).Style.Font.FontColor =
                        XLColor.Green;
                }
                else
                {
                    worksheet.Cell(row, 5).Style.Font.FontColor =
                        XLColor.Red;
                }

                row++;
            }

            // FORMATTING
            worksheet.Columns().AdjustToContents();

            worksheet.Column(2).Width = 22;
            worksheet.Column(3).Width = 20;
            worksheet.Column(6).Width = 30;

            worksheet.SheetView.FreezeRows(3);

            worksheet.Range(3, 1, Math.Max(row - 1, 3), 6)
                .SetAutoFilter();

            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Filtered_Attendance_Records.xlsx");
        }


        // FILTERED ATTENDANCE RECORDS TO PDF
        [HttpGet]
        public async Task<IActionResult> ExportFilteredToPdf(
            int? studentId,
            string? status,
            DateTime? fromDate,
            DateTime? toDate)
        {

            if (fromDate.HasValue &&
                toDate.HasValue &&
                fromDate.Value.Date > toDate.Value.Date)
            {
                return BadRequest(
                    "From Date cannot be later than To Date.");
            }

            var query = _context.Attendances
                .Include(a => a.Student)
                .AsNoTracking()
                .AsQueryable();

            if (studentId.HasValue)
            {
                query = query.Where(a =>
                    a.StudentId == studentId.Value);
            }

            if (status == "Present" || status == "Absent")
            {
                query = query.Where(a => a.Status == status);
            }

            if (fromDate.HasValue)
            {
                var startDate = fromDate.Value.Date;

                query = query.Where(a =>
                    a.AttendanceDate >= startDate);
            }

            if (toDate.HasValue)
            {
                var endDate = toDate.Value.Date.AddDays(1);

                query = query.Where(a =>
                    a.AttendanceDate < endDate);
            }

            var records = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ThenBy(a => a.Student!.Name)
                .ToListAsync();

            int totalRecords = records.Count;

            int presentCount = records.Count(
                a => a.Status == "Present");

            int absentCount = records.Count(
                a => a.Status == "Absent");

            var pdf = Document.Create(document =>
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(30);
                    page.DefaultTextStyle(style => style.FontSize(9));

                    // PDF HEADER
                    page.Header().Column(column =>
                    {
                        column.Item()
                            .Text("STUDENT MANAGEMENT SYSTEM")
                            .FontSize(19)
                            .Bold()
                            .FontColor(Colors.Blue.Darken2);

                        column.Item()
                            .Text("FILTERED ATTENDANCE RECORDS")
                            .FontSize(13)
                            .Bold();

                        column.Item()
                            .Text($"Generated on: {DateTime.Now:dd MMM yyyy}")
                            .FontSize(9)
                            .FontColor(Colors.Grey.Darken1);
                    });

                    page.Content()
                        .PaddingVertical(15)
                        .Column(content =>
                        {
                            content.Spacing(12);

                            // SUMMARY CARDS
                            content.Item().Row(row =>
                            {
                                row.RelativeItem()
                                    .Background(Colors.Blue.Lighten5)
                                    .Padding(10)
                                    .Column(c =>
                                    {
                                        c.Item().Text("TOTAL RECORDS")
                                            .FontSize(8);

                                        c.Item().Text(
                                            totalRecords.ToString())
                                            .FontSize(17).Bold();
                                    });

                                row.RelativeItem()
                                    .Background(Colors.Green.Lighten4)
                                    .Padding(10)
                                    .Column(c =>
                                    {
                                        c.Item().Text("PRESENT RECORDS")
                                            .FontSize(8);

                                        c.Item().Text(
                                            presentCount.ToString())
                                            .FontSize(17).Bold();
                                    });

                                row.RelativeItem()
                                    .Background(Colors.Red.Lighten4)
                                    .Padding(10)
                                    .Column(c =>
                                    {
                                        c.Item().Text("ABSENT RECORDS")
                                            .FontSize(8);

                                        c.Item().Text(
                                            absentCount.ToString())
                                            .FontSize(17).Bold();
                                    });
                            });

                            // ATTENDANCE TABLE
                            content.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(55);
                                    columns.RelativeColumn(3);
                                    columns.ConstantColumn(95);
                                    columns.ConstantColumn(85);
                                    columns.ConstantColumn(75);
                                    columns.RelativeColumn(3);
                                });

                                // TABLE HEADER
                                table.Header(header =>
                                {
                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("ID")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Student Name")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Date")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Day")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Status")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Remarks")
                                        .FontColor(Colors.White).Bold();
                                });

                                if (records.Count == 0)
                                {
                                    table.Cell()
                                        .ColumnSpan(6)
                                        .Padding(12)
                                        .Text("No attendance records found.");
                                }
                                else
                                {
                                    foreach (var record in records)
                                    {
                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.Id.ToString());

                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.Student?.Name ?? "Unknown");

                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.AttendanceDate.ToString("dd MMM yyyy"));

                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.AttendanceDate.ToString("dddd"));

                                        var statusCell = table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7);

                                        if (record.Status == "Present")
                                        {
                                            statusCell.Text("Present")
                                                .FontColor(Colors.Green.Darken2)
                                                .Bold();
                                        }
                                        else
                                        {
                                            statusCell.Text("Absent")
                                                .FontColor(Colors.Red.Darken2)
                                                .Bold();
                                        }

                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.Remarks ?? "-");
                                    }
                                }
                            });
                        });

                    // PDF FOOTER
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
                "Filtered_Attendance_Records.pdf");
        }



        // Attendance report
        public async Task<IActionResult> Report()
        {
            var students = await _context.Students
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .ToListAsync();

            var attendanceRecords = await _context.Attendances
                .AsNoTracking()
                .ToListAsync();

            var report = students.Select(student =>
            {
                var records = attendanceRecords
                    .Where(a => a.StudentId == student.Id)
                    .ToList();

                int totalDays = records.Count;
                int presentDays = records.Count(
                    a => a.Status == "Present");
                int absentDays = records.Count(
                    a => a.Status == "Absent");

                return new AttendanceReportViewModel
                {
                    StudentId = student.Id,
                    StudentName = student.Name,
                    TotalDays = totalDays,
                    PresentDays = presentDays,
                    AbsentDays = absentDays,
                    AttendancePercentage = totalDays == 0
                        ? 0
                        : presentDays * 100.0 / totalDays
                };
            }).ToList();

            return View(report);
        }


        // EXPORT ATTENDANCE REPORT TO EXCEL
        [HttpGet]
        public async Task<IActionResult> ExportToExcel()
        {
            var students = await _context.Students
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .ToListAsync();

            var attendanceRecords = await _context.Attendances
                .AsNoTracking()
                .ToListAsync();

            var report = students.Select(student =>
            {
                var records = attendanceRecords
                    .Where(a => a.StudentId == student.Id)
                    .ToList();

                int totalDays = records.Count;
                int presentDays = records.Count(a => a.Status == "Present");
                int absentDays = records.Count(a => a.Status == "Absent");

                double percentage = totalDays == 0
                    ? 0
                    : presentDays * 100.0 / totalDays;

                return new
                {
                    student.Id,
                    student.Name,
                    TotalDays = totalDays,
                    PresentDays = presentDays,
                    AbsentDays = absentDays,
                    AttendancePercentage = percentage
                };
            }).ToList();

            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add("Attendance Report");

            // Excel Headers
            worksheet.Cell(1, 1).Value = "Student ID";
            worksheet.Cell(1, 2).Value = "Student Name";
            worksheet.Cell(1, 3).Value = "Total Days";
            worksheet.Cell(1, 4).Value = "Present Days";
            worksheet.Cell(1, 5).Value = "Absent Days";
            worksheet.Cell(1, 6).Value = "Attendance Percentage";

            // Header Design
            var header = worksheet.Range("A1:F1");

            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#2563EB");

            header.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Row(1).Height = 28;

            // Student Data
            int row = 2;

            foreach (var student in report)
            {
                worksheet.Cell(row, 1).Value = student.Id;
                worksheet.Cell(row, 2).Value = student.Name;
                worksheet.Cell(row, 3).Value = student.TotalDays;
                worksheet.Cell(row, 4).Value = student.PresentDays;
                worksheet.Cell(row, 5).Value = student.AbsentDays;
                worksheet.Cell(row, 6).Value =
                   student.AttendancePercentage / 100.0;

                worksheet.Cell(row, 6).Style.NumberFormat.Format = "0.0%";

                row++;
            }

            // Formatting
            worksheet.Columns().AdjustToContents();
            worksheet.Column(6).Width = 25;

            worksheet.SheetView.FreezeRows(1);

            worksheet.Range(1, 1, Math.Max(row - 1, 1), 6)
                .SetAutoFilter();

            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Attendance_Report.xlsx");
        }


        // EXPORT ATTENDANCE REPORT TO PDF
        [HttpGet]
        public async Task<IActionResult> ExportToPdf()
        {
            var students = await _context.Students
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .ToListAsync();

            var attendanceRecords = await _context.Attendances
                .AsNoTracking()
                .ToListAsync();

            var report = students.Select(student =>
            {
                var records = attendanceRecords
                    .Where(a => a.StudentId == student.Id)
                    .ToList();

                int totalDays = records.Count;
                int presentDays = records.Count(a => a.Status == "Present");
                int absentDays = records.Count(a => a.Status == "Absent");

                return new AttendanceReportViewModel
                {
                    StudentId = student.Id,
                    StudentName = student.Name,
                    TotalDays = totalDays,
                    PresentDays = presentDays,
                    AbsentDays = absentDays,
                    AttendancePercentage = totalDays == 0
                        ? 0
                        : presentDays * 100.0 / totalDays
                };
            }).ToList();

            int totalStudents = report.Count;
            int totalDaysOverall = report.Sum(s => s.TotalDays);
            int totalPresent = report.Sum(s => s.PresentDays);
            int totalAbsent = report.Sum(s => s.AbsentDays);

            double overallPercentage = totalDaysOverall == 0
                ? 0
                : totalPresent * 100.0 / totalDaysOverall;

            var pdf = Document.Create(document =>
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(30);
                    page.DefaultTextStyle(style => style.FontSize(9));

                    // PDF HEADER
                    page.Header().Column(column =>
                    {
                        column.Item()
                            .Text("STUDENT MANAGEMENT SYSTEM")
                            .FontSize(19)
                            .Bold()
                            .FontColor(Colors.Blue.Darken2);

                        column.Item()
                            .Text("ATTENDANCE REPORT")
                            .FontSize(13)
                            .Bold();

                        column.Item()
                            .Text($"Generated on: {DateTime.Now:dd MMM yyyy}")
                            .FontSize(9)
                            .FontColor(Colors.Grey.Darken1);
                    });

                    page.Content()
                        .PaddingVertical(15)
                        .Column(content =>
                        {
                            content.Spacing(12);

                            // SUMMARY SECTION
                            content.Item().Row(row =>
                            {
                                row.RelativeItem()
                                    .Background(Colors.Blue.Lighten5)
                                    .Padding(10)
                                    .Column(c =>
                                    {
                                        c.Item().Text("TOTAL STUDENTS").FontSize(8);
                                        c.Item().Text(totalStudents.ToString())
                                            .FontSize(17).Bold();
                                    });

                                row.RelativeItem()
                                    .Background(Colors.Green.Lighten4)
                                    .Padding(10)
                                    .Column(c =>
                                    {
                                        c.Item().Text("PRESENT DAYS").FontSize(8);
                                        c.Item().Text(totalPresent.ToString())
                                            .FontSize(17).Bold();
                                    });

                                row.RelativeItem()
                                    .Background(Colors.Red.Lighten4)
                                    .Padding(10)
                                    .Column(c =>
                                    {
                                        c.Item().Text("ABSENT DAYS").FontSize(8);
                                        c.Item().Text(totalAbsent.ToString())
                                            .FontSize(17).Bold();
                                    });

                                row.RelativeItem()
                                    .Background(Colors.Grey.Lighten3)
                                    .Padding(10)
                                    .Column(c =>
                                    {
                                        c.Item().Text("ATTENDANCE RATE").FontSize(8);
                                        c.Item().Text(
                                            $"{overallPercentage:0.0}%")
                                            .FontSize(17).Bold();
                                    });
                            });

                            // STUDENT ATTENDANCE TABLE
                            content.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(55);
                                    columns.RelativeColumn(3);
                                    columns.ConstantColumn(75);
                                    columns.ConstantColumn(75);
                                    columns.ConstantColumn(75);
                                    columns.ConstantColumn(110);
                                });

                                // TABLE HEADER
                                table.Header(header =>
                                {
                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("ID")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Student Name")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Total Days")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Present")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Absent")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .Text("Attendance %")
                                        .FontColor(Colors.White).Bold();
                                });

                                foreach (var student in report)
                                {
                                    table.Cell()
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Grey.Lighten2)
                                        .Padding(7)
                                        .Text(student.StudentId.ToString());

                                    table.Cell()
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Grey.Lighten2)
                                        .Padding(7)
                                        .Text(student.StudentName);

                                    table.Cell()
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Grey.Lighten2)
                                        .Padding(7)
                                        .Text(student.TotalDays.ToString());

                                    table.Cell()
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Grey.Lighten2)
                                        .Padding(7)
                                        .Text(student.PresentDays.ToString())
                                        .FontColor(Colors.Green.Darken2);

                                    table.Cell()
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Grey.Lighten2)
                                        .Padding(7)
                                        .Text(student.AbsentDays.ToString())
                                        .FontColor(Colors.Red.Darken2);

                                    table.Cell()
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Grey.Lighten2)
                                        .Padding(7)
                                        .Text($"{student.AttendancePercentage:0.0}%")
                                        .Bold();
                                }

                                // TOTAL ROW
                                table.Cell()
                                    .ColumnSpan(2)
                                    .Background(Colors.Blue.Lighten4)
                                    .Padding(7)
                                    .Text("TOTAL")
                                    .Bold();

                                table.Cell()
                                    .Background(Colors.Blue.Lighten4)
                                    .Padding(7)
                                    .Text(totalDaysOverall.ToString())
                                    .Bold();

                                table.Cell()
                                    .Background(Colors.Blue.Lighten4)
                                    .Padding(7)
                                    .Text(totalPresent.ToString())
                                    .Bold();

                                table.Cell()
                                    .Background(Colors.Blue.Lighten4)
                                    .Padding(7)
                                    .Text(totalAbsent.ToString())
                                    .Bold();

                                table.Cell()
                                    .Background(Colors.Blue.Lighten4)
                                    .Padding(7)
                                    .Text($"{overallPercentage:0.0}%")
                                    .Bold();
                            });
                        });

                    // PDF FOOTER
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
                "Attendance_Report.pdf");
        }


        // STUDENT-WISE ATTENDANCE HISTORY
        [HttpGet]
        public async Task<IActionResult> StudentHistory(
            int id,
            int? month,
            int? year)
        {
            // Find student
            var student = await _context.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            // Get student's attendance records
            var query = _context.Attendances
                .AsNoTracking()
                .Where(a => a.StudentId == id);

            // Filter by month and year
            if (month.HasValue && (month.Value < 1 || month.Value > 12))
            {
                return BadRequest("Invalid month.");
            }

            if (month.HasValue && year.HasValue)
            {
                var startDate = new DateTime(year.Value, month.Value, 1);
                var endDate = startDate.AddMonths(1);

                query = query.Where(a =>
                    a.AttendanceDate >= startDate &&
                    a.AttendanceDate < endDate);
            }
            else if (year.HasValue)
            {
                var startDate = new DateTime(year.Value, 1, 1);
                var endDate = startDate.AddYears(1);

                query = query.Where(a =>
                    a.AttendanceDate >= startDate &&
                    a.AttendanceDate < endDate);
            }
            else if (month.HasValue)
            {
                query = query.Where(a =>
                    a.AttendanceDate.Month == month.Value);
            }

            var records = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ToListAsync();

            int totalDays = records.Count;
            int presentDays = records.Count(a => a.Status == "Present");
            int absentDays = records.Count(a => a.Status == "Absent");

            double attendancePercentage = totalDays == 0
                ? 0
                : presentDays * 100.0 / totalDays;

            // Send information to View
            ViewBag.StudentId = student.Id;
            ViewBag.StudentName = student.Name;
            ViewBag.TotalDays = totalDays;
            ViewBag.PresentDays = presentDays;
            ViewBag.AbsentDays = absentDays;
            ViewBag.AttendancePercentage = attendancePercentage;
            ViewBag.SelectedMonth = month;
            ViewBag.SelectedYear = year;

            return View(records);
        }


        // EXPORT STUDENT ATTENDANCE HISTORY TO EXCEL
        [HttpGet]
        public async Task<IActionResult> ExportStudentHistoryToExcel(
            int id,
            int? month,
            int? year)
        {
            if ((month.HasValue && (month.Value < 1 || month.Value > 12)) ||
                (year.HasValue && (year.Value < 1 || year.Value > 9998)))
            {
                return BadRequest("Invalid month or year.");
            }

            var student = await _context.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            var query = _context.Attendances
                .AsNoTracking()
                .Where(a => a.StudentId == id);

            if (month.HasValue && year.HasValue)
            {
                var startDate = new DateTime(year.Value, month.Value, 1);
                var endDate = startDate.AddMonths(1);

                query = query.Where(a =>
                    a.AttendanceDate >= startDate &&
                    a.AttendanceDate < endDate);
            }
            else if (year.HasValue)
            {
                var startDate = new DateTime(year.Value, 1, 1);
                var endDate = startDate.AddYears(1);

                query = query.Where(a =>
                    a.AttendanceDate >= startDate &&
                    a.AttendanceDate < endDate);
            }
            else if (month.HasValue)
            {
                query = query.Where(a =>
                    a.AttendanceDate.Month == month.Value);
            }

            var records = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ToListAsync();

            int totalDays = records.Count;
            int presentDays = records.Count(a => a.Status == "Present");
            int absentDays = records.Count(a => a.Status == "Absent");

            double percentage = totalDays == 0
                ? 0
                : presentDays * 100.0 / totalDays;

            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add("Attendance History");

            worksheet.Range("A1:D1").Merge();
            worksheet.Cell("A1").Value = "STUDENT ATTENDANCE HISTORY";
            worksheet.Cell("A1").Style.Font.Bold = true;
            worksheet.Cell("A1").Style.Font.FontSize = 16;
            worksheet.Cell("A1").Style.Font.FontColor = XLColor.White;
            worksheet.Cell("A1").Style.Fill.BackgroundColor =
                XLColor.FromHtml("#2563EB");
            worksheet.Cell("A1").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Row(1).Height = 30;

            worksheet.Cell("A2").Value = "Student Name";
            worksheet.Cell("B2").Value = student.Name;
            worksheet.Cell("A3").Value = "Student ID";
            worksheet.Cell("B3").Value = student.Id;

            worksheet.Cell("A4").Value = "Total Days";
            worksheet.Cell("B4").Value = totalDays;
            worksheet.Cell("C4").Value = "Present Days";
            worksheet.Cell("D4").Value = presentDays;

            worksheet.Cell("A5").Value = "Absent Days";
            worksheet.Cell("B5").Value = absentDays;
            worksheet.Cell("C5").Value = "Attendance Percentage";
            worksheet.Cell("D5").Value = percentage / 100.0;
            worksheet.Cell("D5").Style.NumberFormat.Format = "0.0%";

            var summary = worksheet.Range("A2:D5");
            summary.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;
            summary.Style.Border.InsideBorder =
                XLBorderStyleValues.Thin;

            worksheet.Cell("A7").Value = "Date";
            worksheet.Cell("B7").Value = "Day";
            worksheet.Cell("C7").Value = "Status";
            worksheet.Cell("D7").Value = "Remarks";

            var header = worksheet.Range("A7:D7");
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#2563EB");
            header.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            int row = 8;

            foreach (var record in records)
            {
                worksheet.Cell(row, 1).Value =
                    record.AttendanceDate.ToString("dd MMM yyyy");

                worksheet.Cell(row, 2).Value =
                    record.AttendanceDate.ToString("dddd");

                worksheet.Cell(row, 3).Value = record.Status;
                worksheet.Cell(row, 4).Value = record.Remarks ?? "";

                if (record.Status == "Present")
                {
                    worksheet.Cell(row, 3).Style.Font.FontColor =
                        XLColor.Green;
                }
                else
                {
                    worksheet.Cell(row, 3).Style.Font.FontColor =
                        XLColor.Red;
                }

                row++;
            }

            worksheet.Columns().AdjustToContents();
            worksheet.Column(4).Width = Math.Max(
                worksheet.Column(4).Width, 20);

            worksheet.SheetView.FreezeRows(7);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Student_{id}_Attendance_History.xlsx");
        }


        // EXPORT STUDENT ATTENDANCE HISTORY TO PDF
        [HttpGet]
        public async Task<IActionResult> ExportStudentHistoryToPdf(
            int id,
            int? month,
            int? year)
        {
            if ((month.HasValue && (month.Value < 1 || month.Value > 12)) ||
                (year.HasValue && (year.Value < 1 || year.Value > 9998)))
            {
                return BadRequest("Invalid month or year.");
            }

            var student = await _context.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            var query = _context.Attendances
                .AsNoTracking()
                .Where(a => a.StudentId == id);

            if (month.HasValue && year.HasValue)
            {
                var startDate = new DateTime(year.Value, month.Value, 1);
                var endDate = startDate.AddMonths(1);

                query = query.Where(a =>
                    a.AttendanceDate >= startDate &&
                    a.AttendanceDate < endDate);
            }
            else if (year.HasValue)
            {
                var startDate = new DateTime(year.Value, 1, 1);
                var endDate = startDate.AddYears(1);

                query = query.Where(a =>
                    a.AttendanceDate >= startDate &&
                    a.AttendanceDate < endDate);
            }
            else if (month.HasValue)
            {
                query = query.Where(a =>
                    a.AttendanceDate.Month == month.Value);
            }

            var records = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ToListAsync();

            int totalDays = records.Count;
            int presentDays = records.Count(a => a.Status == "Present");
            int absentDays = records.Count(a => a.Status == "Absent");

            double percentage = totalDays == 0
                ? 0
                : presentDays * 100.0 / totalDays;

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
                            .Text("STUDENT MANAGEMENT SYSTEM")
                            .FontSize(18)
                            .Bold()
                            .FontColor(Colors.Blue.Darken2);

                        column.Item()
                            .Text("INDIVIDUAL ATTENDANCE HISTORY")
                            .FontSize(13)
                            .Bold();

                        column.Item()
                            .Text($"Generated on: {DateTime.Now:dd MMM yyyy}")
                            .FontSize(9)
                            .FontColor(Colors.Grey.Darken1);
                    });

                    page.Content()
                        .PaddingVertical(20)
                        .Column(content =>
                        {
                            content.Spacing(12);

                            content.Item()
                                .Background(Colors.Blue.Lighten5)
                                .Padding(12)
                                .Column(c =>
                                {
                                    c.Item().Text($"Student Name: {student.Name}")
                                        .Bold().FontSize(12);

                                    c.Item().Text($"Student ID: {student.Id}");

                                    c.Item().Text($"Total Days: {totalDays}    Present: {presentDays}    Absent: {absentDays}");

                                    c.Item().Text($"Attendance Percentage: {percentage:0.0}%")
                                        .Bold();
                                });

                            content.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(95);
                                    columns.ConstantColumn(85);
                                    columns.ConstantColumn(75);
                                    columns.RelativeColumn();
                                });

                                table.Header(header =>
                                {
                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(8)
                                        .Text("Date")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(8)
                                        .Text("Day")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(8)
                                        .Text("Status")
                                        .FontColor(Colors.White).Bold();

                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(8)
                                        .Text("Remarks")
                                        .FontColor(Colors.White).Bold();
                                });

                                if (records.Count == 0)
                                {
                                    table.Cell()
                                        .ColumnSpan(4)
                                        .Padding(12)
                                        .Text("No attendance records found.");
                                }
                                else
                                {
                                    foreach (var record in records)
                                    {
                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.AttendanceDate.ToString("dd MMM yyyy"));

                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.AttendanceDate.ToString("dddd"));

                                        var statusCell = table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7);

                                        if (record.Status == "Present")
                                        {
                                            statusCell.Text("Present")
                                                .FontColor(Colors.Green.Darken2)
                                                .Bold();
                                        }
                                        else
                                        {
                                            statusCell.Text("Absent")
                                                .FontColor(Colors.Red.Darken2)
                                                .Bold();
                                        }

                                        table.Cell()
                                            .BorderBottom(1)
                                            .BorderColor(Colors.Grey.Lighten2)
                                            .Padding(7)
                                            .Text(record.Remarks ?? "-");
                                    }
                                }
                            });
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
                $"Student_{id}_Attendance_History.pdf");
        }


        // Attendance Edit page open karna
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var attendance = await _context.Attendances
                .FirstOrDefaultAsync(a => a.Id == id);

            if (attendance == null)
            {
                return NotFound();
            }

            await LoadStudents(attendance.StudentId);

            return View(attendance);
        }

        // Attendance update karna
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Attendance attendance)
        {
            if (id != attendance.Id)
            {
                return NotFound();
            }

            if (attendance.Status != "Present" &&
                attendance.Status != "Absent")
            {
                ModelState.AddModelError(
                    nameof(attendance.Status),
                    "Please select Present or Absent.");
            }

            bool studentExists = await _context.Students
                .AnyAsync(s => s.Id == attendance.StudentId);

            if (!studentExists)
            {
                ModelState.AddModelError(
                    nameof(attendance.StudentId),
                    "Please select a valid student.");
            }

            if (ModelState.IsValid)
            {
                DateTime selectedDate = attendance.AttendanceDate.Date;

                bool alreadyMarked = await _context.Attendances
                    .AnyAsync(a =>
                        a.Id != id &&
                        a.StudentId == attendance.StudentId &&
                        a.AttendanceDate >= selectedDate &&
                        a.AttendanceDate < selectedDate.AddDays(1));

                if (alreadyMarked)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Attendance for this student has already been marked for this date.");
                }
            }

            if (ModelState.IsValid)
            {
                var existingAttendance = await _context.Attendances
                    .FirstOrDefaultAsync(a => a.Id == id);

                if (existingAttendance == null)
                {
                    return NotFound();
                }

                existingAttendance.StudentId = attendance.StudentId;
                existingAttendance.AttendanceDate = attendance.AttendanceDate.Date;
                existingAttendance.Status = attendance.Status;
                existingAttendance.Remarks = attendance.Remarks;

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));

            }

            await LoadStudents(attendance.StudentId);

            return View(attendance);
        }

        // Attendance Delete confirmation page
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var attendance = await _context.Attendances
                .Include(a => a.Student)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (attendance == null)
            {
                return NotFound();
            }

            return View(attendance);
        }

        // Attendance permanently delete karna
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var attendance = await _context.Attendances
                .FindAsync(id);

            if (attendance == null)
            {
                return NotFound();
            }

            _context.Attendances.Remove(attendance);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public async Task<IActionResult> BulkAttendance(
            int? courseId,
            DateTime? attendanceDate)
        {
            var selectedDate = attendanceDate?.Date
                ?? DateTime.Today;

            var studentsQuery = _context.Students
                .AsNoTracking()
                .AsQueryable();

            if (courseId.HasValue)
            {
                studentsQuery = studentsQuery.Where(
                    s => s.CourseId == courseId.Value);
            }

            var students = await studentsQuery
                .OrderBy(s => s.Name)
                .ToListAsync();

            var existingAttendance = await _context.Attendances
                .AsNoTracking()
                .Where(a => a.AttendanceDate >= selectedDate
                    && a.AttendanceDate < selectedDate.AddDays(1))
                .ToListAsync();

            var model = new MyFirstProject.ViewModels
                .BulkAttendanceViewModel
            {
                AttendanceDate = selectedDate,
                CourseId = courseId,

                Students = students.Select(s =>
                {
                    var existing = existingAttendance
                        .FirstOrDefault(a => a.StudentId == s.Id);

                    return new MyFirstProject.ViewModels
                        .BulkAttendanceStudentViewModel
                    {
                        StudentId = s.Id,
                        StudentName = s.Name,
                        CourseName = s.Course ?? "",
                        PhotoPath = s.PhotoPath,
                        Status = existing?.Status ?? "Present",
                        Remarks = existing?.Remarks,
                        AlreadyMarked = existing != null
                    };
                }).ToList()
            };

            ViewBag.Courses = new Microsoft.AspNetCore.Mvc.Rendering
                .SelectList(
                    await _context.Courses
                        .OrderBy(c => c.CourseName)
                        .ToListAsync(),
                    "Id",
                    "CourseName",
                    courseId);

            return View(model);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkAttendance(
            MyFirstProject.ViewModels.BulkAttendanceViewModel model)
        {
            var selectedDate = model.AttendanceDate.Date;

            if (!ModelState.IsValid ||
                selectedDate == DateTime.MinValue ||
                selectedDate > DateTime.Today)
            {
                TempData["ErrorMessage"] =
                    "Please select a valid attendance date.";

                return RedirectToAction(nameof(BulkAttendance),
                    new { courseId = model.CourseId });
            }

            var studentsQuery = _context.Students
                .AsNoTracking()
                .AsQueryable();

            if (model.CourseId.HasValue)
            {
                studentsQuery = studentsQuery.Where(
                    s => s.CourseId == model.CourseId.Value);
            }

            var validStudentIds = (await studentsQuery
                .Select(s => s.Id)
                .ToListAsync())
                .ToHashSet();

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            var existingStudentIds = (await _context.Attendances
                .Where(a => a.AttendanceDate >= selectedDate
                    && a.AttendanceDate < selectedDate.AddDays(1))
                .Select(a => a.StudentId)
                .ToListAsync())
                .ToHashSet();

            int savedCount = 0;
            int skippedCount = 0;

            foreach (var student in model.Students)
            {
                if (!validStudentIds.Contains(student.StudentId)
                    || existingStudentIds.Contains(student.StudentId))
                {
                    skippedCount++;
                    continue;
                }

                if (student.Status != "Present"
                    && student.Status != "Absent")
                {
                    skippedCount++;
                    continue;
                }

                var attendance = new MyFirstProject.Models.Attendance
                {
                    StudentId = student.StudentId,
                    AttendanceDate = selectedDate,
                    Status = student.Status,
                    Remarks = student.Remarks?.Trim()
                };

                _context.Attendances.Add(attendance);

                existingStudentIds.Add(student.StudentId);

                savedCount++;
            }

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                $"{savedCount} attendance record(s) saved successfully. " +
                $"{skippedCount} record(s) skipped.";

            return RedirectToAction(nameof(BulkAttendance),
                new
                {
                    courseId = model.CourseId,
                    attendanceDate = selectedDate.ToString("yyyy-MM-dd")
                });
        }

        [HttpGet]
        public async Task<IActionResult> ExportLowAttendanceToPdf(
            int? month,
            int? year,
            int? courseId)
        {
            var result = await LowAttendance(
                month, year, courseId);

            if (result is not ViewResult viewResult ||
                viewResult.Model is not MyFirstProject.ViewModels
                    .LowAttendanceViewModel model)
            {
                return result;
            }

            // Selected Course
            string courseName = "All Courses";

            if (model.CourseId.HasValue)
            {
                courseName = await _context.Courses
                    .Where(c => c.Id == model.CourseId.Value)
                    .Select(c => c.CourseName)
                    .FirstOrDefaultAsync()
                    ?? "Selected Course";
            }

            string reportMonth = new DateTime(
                model.Year, model.Month, 1)
                .ToString("MMMM yyyy");

            var document = QuestPDF.Fluent.Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(
                        QuestPDF.Helpers.PageSizes.A4.Landscape());

                    page.Margin(25);

                    page.DefaultTextStyle(x => x.FontSize(10));

                    // PDF Header
                    page.Header().Column(column =>
                    {
                        column.Item()
                            .Background("#DC3545")
                            .Padding(15)
                            .AlignCenter()
                            .Text("LOW ATTENDANCE ALERT REPORT")
                            .FontSize(22)
                            .Bold()
                            .FontColor("#FFFFFF");

                        column.Item()
                            .PaddingTop(8)
                            .AlignCenter()
                            .Text($"{reportMonth} | {courseName}")
                            .FontSize(13)
                            .SemiBold();

                        column.Item()
                            .PaddingBottom(12)
                            .AlignCenter()
                            .Text("MyFirstProject - Student Management System")
                            .FontSize(10)
                            .FontColor("#6C757D");
                    });

                    // PDF Content
                    page.Content().Column(column =>
                    {
                        column.Spacing(12);

                        // Summary Cards
                        column.Item().Row(row =>
                        {
                            row.Spacing(10);

                            row.RelativeItem()
                                .Background("#E7F1FF")
                                .Padding(12)
                                .Column(card =>
                                {
                                    card.Item()
                                        .Text("Total Students");

                                    card.Item()
                                        .Text(model.TotalStudents.ToString())
                                        .FontSize(22)
                                        .Bold()
                                        .FontColor("#0D6EFD");
                                });

                            row.RelativeItem()
                                .Background("#F8D7DA")
                                .Padding(12)
                                .Column(card =>
                                {
                                    card.Item()
                                        .Text("Low Attendance Students");

                                    card.Item()
                                        .Text(model.LowAttendanceCount.ToString())
                                        .FontSize(22)
                                        .Bold()
                                        .FontColor("#DC3545");
                                });

                            row.RelativeItem()
                                .Background("#FFF3CD")
                                .Padding(12)
                                .Column(card =>
                                {
                                    card.Item()
                                        .Text("Minimum Required");

                                    card.Item()
                                        .Text($"{model.MinimumAttendance:0}%")
                                        .FontSize(22)
                                        .Bold()
                                        .FontColor("#997404");
                                });
                        });

                        // Attendance Warning
                        if (model.LowAttendanceCount > 0)
                        {
                            column.Item()
                                .Background("#FFF3CD")
                                .Padding(12)
                                .Text(
                                    $"Attendance Warning: {model.LowAttendanceCount} student(s) have attendance below {model.MinimumAttendance:0}%.")
                                .Bold()
                                .FontColor("#664D03");
                        }
                        else
                        {
                            column.Item()
                                .Background("#D1E7DD")
                                .Padding(12)
                                .Text("No low attendance students found.")
                                .Bold()
                                .FontColor("#198754");
                        }

                        // Low Attendance Table
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(35);
                                columns.RelativeColumn(1.4f);
                                columns.RelativeColumn(1.6f);
                                columns.ConstantColumn(55);
                                columns.ConstantColumn(55);
                                columns.ConstantColumn(65);
                                columns.ConstantColumn(80);
                                columns.ConstantColumn(75);
                                columns.RelativeColumn(1.2f);
                            });

                            // Table Header
                            table.Header(header =>
                            {
                                void HeaderCell(string text)
                                {
                                    header.Cell()
                                        .Background("#343A40")
                                        .Border(0.5f)
                                        .BorderColor("#ADB5BD")
                                        .PaddingVertical(10)
                                        .PaddingHorizontal(3)
                                        .AlignCenter()
                                        .AlignMiddle()
                                        .Text(text)
                                        .FontSize(9)
                                        .Bold()
                                        .FontColor("#FFFFFF");
                                }

                                HeaderCell("S.No.");
                                HeaderCell("Student Name");
                                HeaderCell("Course");
                                HeaderCell("Present");
                                HeaderCell("Absent");
                                HeaderCell("Total Marked");
                                HeaderCell("Attendance %");
                                HeaderCell("Shortage (pp)");
                                HeaderCell("Status");
                            });

                            // Student Records
                            int serialNumber = 1;

                            foreach (var student in model.Students)
                            {
                                string rowColor =
                                    serialNumber % 2 == 0
                                    ? "#F8F9FA"
                                    : "#FFFFFF";

                                void BodyCell(
                                    string text,
                                    string background,
                                    string foreground = "#212529",
                                    bool bold = false)
                                {
                                    var textBlock = table.Cell()
                                        .Background(background)
                                        .Border(0.5f)
                                        .BorderColor("#DEE2E6")
                                        .PaddingVertical(10)
                                        .PaddingHorizontal(3)
                                        .AlignCenter()
                                        .AlignMiddle()
                                        .Text(text)
                                        .FontSize(9)
                                        .FontColor(foreground);

                                    if (bold)
                                    {
                                        textBlock.Bold();
                                    }
                                }

                                BodyCell(
                                    serialNumber.ToString(),
                                    rowColor);

                                BodyCell(
                                    student.StudentName,
                                    rowColor,
                                    "#212529",
                                    true);

                                BodyCell(
                                    student.CourseName,
                                    rowColor);

                                BodyCell(
                                    student.TotalPresent.ToString(),
                                    "#D1E7DD",
                                    "#198754",
                                    true);

                                BodyCell(
                                    student.TotalAbsent.ToString(),
                                    "#F8D7DA",
                                    "#DC3545",
                                    true);

                                BodyCell(
                                    student.TotalMarked.ToString(),
                                    rowColor,
                                    "#212529",
                                    true);

                                BodyCell(
                                    $"{student.AttendancePercentage:0.00}%",
                                    "#F8D7DA",
                                    "#DC3545",
                                    true);

                                BodyCell(
                                    $"{student.AttendanceShortage:0.00}",
                                    rowColor,
                                    "#DC3545",
                                    true);

                                BodyCell(
                                    "Low Attendance",
                                    "#F8D7DA",
                                    "#DC3545",
                                    true);

                                serialNumber++;
                            }

                            // Empty Report
                            if (model.Students.Count == 0)
                            {
                                table.Cell()
                                    .ColumnSpan(9)
                                    .Border(0.5f)
                                    .BorderColor("#DEE2E6")
                                    .Padding(20)
                                    .AlignCenter()
                                    .Text("No Low Attendance Students Found")
                                    .FontColor("#6C757D");
                            }
                        });

                        // Report Note
                        column.Item()
                            .Background("#F8F9FA")
                            .Padding(10)
                            .Text(
                                "Only students with marked attendance below the required percentage are displayed. Shortage is measured in percentage points (pp).")
                            .FontSize(9)
                            .FontColor("#6C757D");
                    });

                    // PDF Footer
                    page.Footer().Column(column =>
                    {
                        column.Item()
                            .PaddingBottom(5)
                            .LineHorizontal(1)
                            .LineColor("#DEE2E6");

                        column.Item().Row(row =>
                        {
                            row.RelativeItem()
                                .Text(
                                    $"Generated on: {DateTime.Now:dd MMM yyyy, hh:mm tt}")
                                .FontSize(9)
                                .FontColor("#6C757D");

                            row.RelativeItem()
                                .AlignRight()
                                .Text(text =>
                                {
                                    text.Span("Page ");
                                    text.CurrentPageNumber();
                                    text.Span(" of ");
                                    text.TotalPages();
                                });
                        });
                    });
                });
            });

            byte[] pdfBytes = document.GeneratePdf();

            string fileName =
                $"LowAttendance_{model.Year}_{model.Month:00}.pdf";

            return File(
                pdfBytes,
                "application/pdf",
                fileName);
        }


        [HttpGet]
        public async Task<IActionResult> ExportMonthlyAttendanceToPdf(
            int? month,
            int? year,
            int? courseId)
        {
            var result = await MonthlyAttendance(
                month, year, courseId);

            if (result is not ViewResult viewResult ||
                viewResult.Model is not MyFirstProject.ViewModels
                    .MonthlyAttendanceViewModel model)
            {
                return result;
            }

            string courseName = "All Courses";

            if (model.CourseId.HasValue)
            {
                courseName = await _context.Courses
                    .Where(c => c.Id == model.CourseId.Value)
                    .Select(c => c.CourseName)
                    .FirstOrDefaultAsync()
                    ?? "Selected Course";
            }

            string reportMonth = new DateTime(
                model.Year, model.Month, 1)
                .ToString("MMMM yyyy");

            var document = QuestPDF.Fluent.Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(QuestPDF.Helpers.PageSizes.A3.Landscape());
                    page.Margin(25);
                    page.DefaultTextStyle(x => x.FontSize(9));

                    // PDF Header
                    page.Header().Column(column =>
                    {
                        column.Item()
                            .Background("#0D6EFD")
                            .Padding(15)
                            .AlignCenter()
                            .Text("MONTHLY ATTENDANCE REPORT")
                            .FontSize(22)
                            .Bold()
                            .FontColor("#FFFFFF");

                        column.Item()
                            .PaddingTop(8)
                            .AlignCenter()
                            .Text($"{reportMonth} | {courseName}")
                            .FontSize(13)
                            .SemiBold();

                        column.Item()
                            .PaddingBottom(12)
                            .AlignCenter()
                            .Text("MyFirstProject - Student Management System")
                            .FontSize(10)
                            .FontColor("#6C757D");
                    });

                    page.Content().Column(column =>
                    {
                        column.Spacing(12);

                        // Summary Cards
                        column.Item().Row(row =>
                        {
                            row.Spacing(10);

                            row.RelativeItem()
                                .Background("#E7F1FF")
                                .Padding(12)
                                .Column(card =>
                                {
                                    card.Item().Text("Total Students");
                                    card.Item()
                                        .Text(model.TotalStudents.ToString())
                                        .FontSize(20)
                                        .Bold()
                                        .FontColor("#0D6EFD");
                                });

                            row.RelativeItem()
                                .Background("#D1E7DD")
                                .Padding(12)
                                .Column(card =>
                                {
                                    card.Item().Text("Total Present");
                                    card.Item()
                                        .Text(model.TotalPresent.ToString())
                                        .FontSize(20)
                                        .Bold()
                                        .FontColor("#198754");
                                });

                            row.RelativeItem()
                                .Background("#F8D7DA")
                                .Padding(12)
                                .Column(card =>
                                {
                                    card.Item().Text("Total Absent");
                                    card.Item()
                                        .Text(model.TotalAbsent.ToString())
                                        .FontSize(20)
                                        .Bold()
                                        .FontColor("#DC3545");
                                });

                            row.RelativeItem()
                                .Background("#CFF4FC")
                                .Padding(12)
                                .Column(card =>
                                {
                                    card.Item().Text("Overall Attendance");
                                    card.Item()
                                        .Text(
                                            $"{model.AverageAttendancePercentage:0.00}%")
                                        .FontSize(20)
                                        .Bold()
                                        .FontColor("#087990");
                                });
                        });

                        // Attendance Table
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(28);
                                columns.ConstantColumn(90);
                                columns.ConstantColumn(110);

                                for (int day = 1;
                                     day <= model.DaysInMonth;
                                     day++)
                                {
                                    columns.RelativeColumn();
                                }

                                columns.ConstantColumn(42);
                                columns.ConstantColumn(42);
                                columns.ConstantColumn(60);
                            });

                            // Table Header
                            table.Header(header =>
                            {
                                void HeaderCell(
                                    string text,
                                    string background = "#343A40",
                                    string foreground = "#FFFFFF")
                                {
                                    header.Cell()
                                        .Background(background)
                                        .Border(0.5f)
                                        .BorderColor("#ADB5BD")
                                        .PaddingVertical(8)
                                        .PaddingHorizontal(2)
                                        .AlignCenter()
                                        .AlignMiddle()
                                        .Text(text)
                                        .FontSize(8)
                                        .Bold()
                                        .FontColor(foreground);
                                }

                                HeaderCell("S.No.");
                                HeaderCell("Student Name");
                                HeaderCell("Course");

                                for (int day = 1;
                                     day <= model.DaysInMonth;
                                     day++)
                                {
                                    var date = new DateTime(
                                        model.Year,
                                        model.Month,
                                        day);

                                    if (date == DateTime.Today)
                                    {
                                        HeaderCell(
                                            day.ToString(),
                                            "#0D6EFD");
                                    }
                                    else if (date.DayOfWeek ==
                                             DayOfWeek.Sunday)
                                    {
                                        HeaderCell(
                                            day.ToString(),
                                            "#FFC107",
                                            "#212529");
                                    }
                                    else
                                    {
                                        HeaderCell(day.ToString());
                                    }
                                }

                                HeaderCell("Present");
                                HeaderCell("Absent");
                                HeaderCell("Attendance %");
                            });

                            // Table Body
                            int serialNumber = 1;

                            foreach (var student in model.Students)
                            {
                                string rowColor =
                                    serialNumber % 2 == 0
                                    ? "#F8F9FA"
                                    : "#FFFFFF";

                                void BodyCell(
                                    string text,
                                    string background,
                                    string foreground = "#212529",
                                    bool bold = false)
                                {
                                    var textBlock = table.Cell()
                                        .Background(background)
                                        .Border(0.5f)
                                        .BorderColor("#DEE2E6")
                                        .PaddingVertical(7)
                                        .PaddingHorizontal(2)
                                        .AlignCenter()
                                        .AlignMiddle()
                                        .Text(text)
                                        .FontSize(8)
                                        .FontColor(foreground);

                                    if (bold)
                                    {
                                        textBlock.Bold();
                                    }
                                }

                                BodyCell(
                                    serialNumber.ToString(),
                                    rowColor);

                                BodyCell(
                                    student.StudentName,
                                    rowColor,
                                    "#212529",
                                    true);

                                BodyCell(
                                    student.CourseName,
                                    rowColor);

                                for (int day = 1;
                                     day <= model.DaysInMonth;
                                     day++)
                                {
                                    string status =
                                        student.DailyAttendance
                                            .TryGetValue(
                                                day, out var value)
                                            ? value
                                            : "-";

                                    if (status == "P")
                                    {
                                        BodyCell(
                                            "P",
                                            "#D1E7DD",
                                            "#198754",
                                            true);
                                    }
                                    else if (status == "A")
                                    {
                                        BodyCell(
                                            "A",
                                            "#F8D7DA",
                                            "#DC3545",
                                            true);
                                    }
                                    else
                                    {
                                        BodyCell(
                                            "-",
                                            rowColor,
                                            "#6C757D");
                                    }
                                }

                                BodyCell(
                                    student.TotalPresent.ToString(),
                                    rowColor,
                                    "#198754",
                                    true);

                                BodyCell(
                                    student.TotalAbsent.ToString(),
                                    rowColor,
                                    "#DC3545",
                                    true);

                                if (student.TotalMarked == 0)
                                {
                                    BodyCell(
                                        "N/A",
                                        rowColor,
                                        "#6C757D");
                                }
                                else
                                {
                                    bool goodAttendance =
                                        student.AttendancePercentage >= 75;

                                    BodyCell(
                                        $"{student.AttendancePercentage:0.00}%",
                                        goodAttendance
                                            ? "#D1E7DD"
                                            : "#F8D7DA",
                                        goodAttendance
                                            ? "#198754"
                                            : "#DC3545",
                                        true);
                                }

                                serialNumber++;
                            }

                            // Empty Report
                            if (model.Students.Count == 0)
                            {
                                table.Cell()
                                    .ColumnSpan(
                                        (uint)(model.DaysInMonth + 6))
                                    .Padding(15)
                                    .AlignCenter()
                                    .Text("No students found.")
                                    .FontColor("#6C757D");
                            }
                        });

                        // Attendance Legend
                        column.Item().Row(row =>
                        {
                            row.Spacing(10);

                            row.AutoItem()
                                .Background("#D1E7DD")
                                .Padding(6)
                                .Text("P - Present")
                                .Bold()
                                .FontColor("#198754");

                            row.AutoItem()
                                .Background("#F8D7DA")
                                .Padding(6)
                                .Text("A - Absent")
                                .Bold()
                                .FontColor("#DC3545");

                            row.AutoItem()
                                .Background("#E9ECEF")
                                .Padding(6)
                                .Text("- Not Marked");

                            row.AutoItem()
                                .Background("#FFC107")
                                .Padding(6)
                                .Text("Sunday");

                            row.AutoItem()
                                .Background("#0D6EFD")
                                .Padding(6)
                                .Text("Current Date")
                                .FontColor("#FFFFFF");
                        });

                        column.Item()
                            .Text(
                                "Note: Attendance percentage is calculated " +
                                "using marked attendance records only.")
                            .FontSize(9)
                            .FontColor("#6C757D");
                    });

                    // PDF Footer
                    page.Footer()
                        .BorderTop(0.5f)
                        .BorderColor("#DEE2E6")
                        .PaddingTop(8)
                        .Row(row =>
                        {
                            row.RelativeItem()
                                .Text(
                                    $"Generated on: {DateTime.Now:dd MMM yyyy, hh:mm tt}")
                                .FontSize(9)
                                .FontColor("#6C757D");

                            row.RelativeItem()
                                .AlignCenter()
                                .Text("MyFirstProject")
                                .FontSize(9)
                                .Bold();

                            row.RelativeItem()
                                .AlignRight()
                                .Text(text =>
                                {
                                    text.Span("Page ");
                                    text.CurrentPageNumber();
                                    text.Span(" of ");
                                    text.TotalPages();
                                });
                        });
                });
            });

            byte[] pdfBytes = document.GeneratePdf();

            string fileName =
                $"Monthly_Attendance_{model.Year}_{model.Month:00}.pdf";

            return File(
                pdfBytes,
                "application/pdf",
                fileName);
        }


        [HttpGet]
        public async Task<IActionResult> ExportLowAttendanceToExcel(
            int? month,
            int? year,
            int? courseId)
        {
            var result = await LowAttendance(
                month, year, courseId);

            if (result is not ViewResult viewResult ||
                viewResult.Model is not MyFirstProject.ViewModels
                    .LowAttendanceViewModel model)
            {
                return result;
            }

            using var workbook = new ClosedXML.Excel.XLWorkbook();

            var worksheet = workbook.Worksheets.Add(
                "Low Attendance");

            const int lastColumn = 9;

            // Report Title
            worksheet.Range(1, 1, 1, lastColumn).Merge();

            worksheet.Cell(1, 1).Value =
                "LOW ATTENDANCE ALERT REPORT";

            var title = worksheet.Range(1, 1, 1, lastColumn);

            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 18;

            title.Style.Font.FontColor =
                ClosedXML.Excel.XLColor.White;

            title.Style.Fill.BackgroundColor =
                ClosedXML.Excel.XLColor.FromHtml("#DC3545");

            title.Style.Alignment.Horizontal =
                ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

            title.Style.Alignment.Vertical =
                ClosedXML.Excel.XLAlignmentVerticalValues.Center;

            worksheet.Row(1).Height = 35;

            // Month and Year
            worksheet.Range(2, 1, 2, lastColumn).Merge();

            worksheet.Cell(2, 1).Value =
                new DateTime(model.Year, model.Month, 1)
                    .ToString("MMMM yyyy");

            worksheet.Row(2).Style.Font.Bold = true;

            worksheet.Range(2, 1, 2, lastColumn)
                .Style.Alignment.Horizontal =
                ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

            // Selected Course
            string courseName = "All Courses";

            if (model.CourseId.HasValue)
            {
                courseName = await _context.Courses
                    .Where(c => c.Id == model.CourseId.Value)
                    .Select(c => c.CourseName)
                    .FirstOrDefaultAsync() ?? "Unknown Course";
            }

            worksheet.Range(3, 1, 3, lastColumn).Merge();

            worksheet.Cell(3, 1).Value =
                "Course: " + courseName;

            worksheet.Row(3).Style.Font.Bold = true;

            // Summary
            worksheet.Cell(5, 1).Value = "Total Students";
            worksheet.Cell(5, 2).Value = model.TotalStudents;

            worksheet.Cell(6, 1).Value = "Low Attendance Students";
            worksheet.Cell(6, 2).Value = model.LowAttendanceCount;

            worksheet.Cell(7, 1).Value = "Minimum Required";

            worksheet.Cell(7, 2).Value =
                model.MinimumAttendance / 100.0;

            worksheet.Cell(7, 2).Style.NumberFormat.Format =
                "0.00%";

            worksheet.Range(5, 1, 7, 1)
                .Style.Font.Bold = true;

            worksheet.Range(5, 1, 7, 2)
                .Style.Fill.BackgroundColor =
                ClosedXML.Excel.XLColor.FromHtml("#F8F9FA");

            worksheet.Cell(6, 2).Style.Font.FontColor =
                ClosedXML.Excel.XLColor.FromHtml("#DC3545");

            worksheet.Cell(6, 2).Style.Font.Bold = true;

            // Warning Message
            worksheet.Range(9, 1, 9, lastColumn).Merge();
            worksheet.Cell(9, 1).Value =
                model.LowAttendanceCount > 0
                ? $"Attendance Warning: {model.LowAttendanceCount} student(s) have attendance below {model.MinimumAttendance:0}%."
                : "No low attendance students found.";


            worksheet.Range(9, 1, 9, lastColumn)
                .Style.Fill.BackgroundColor =
                ClosedXML.Excel.XLColor.FromHtml(
                    model.LowAttendanceCount > 0
                    ? "#FFF3CD"
                    : "#D1E7DD");

            worksheet.Range(9, 1, 9, lastColumn)
                .Style.Font.FontColor =
                ClosedXML.Excel.XLColor.FromHtml(
                    model.LowAttendanceCount > 0
                    ? "#664D03"
                    : "#198754");


            worksheet.Row(9).Style.Font.Bold = true;
            worksheet.Row(9).Height = 25;

            // Table Headers
            int headerRow = 11;

            string[] headers =
            {
        "S.No.",
        "Student Name",
        "Course",
        "Present",
        "Absent",
        "Total Marked",
        "Attendance %",
        "Shortage (pp)",
        "Status"
    };

            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cell(headerRow, i + 1).Value =
                    headers[i];
            }

            var header = worksheet.Range(
                headerRow, 1, headerRow, lastColumn);

            header.Style.Font.Bold = true;

            header.Style.Font.FontColor =
                ClosedXML.Excel.XLColor.White;

            header.Style.Fill.BackgroundColor =
                ClosedXML.Excel.XLColor.FromHtml("#343A40");

            header.Style.Alignment.Horizontal =
                ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

            worksheet.Row(headerRow).Height = 26;

            // Student Records
            int row = headerRow + 1;
            int serialNumber = 1;

            foreach (var student in model.Students)
            {
                worksheet.Cell(row, 1).Value = serialNumber++;
                worksheet.Cell(row, 2).Value = student.StudentName;
                worksheet.Cell(row, 3).Value = student.CourseName;
                worksheet.Cell(row, 4).Value = student.TotalPresent;
                worksheet.Cell(row, 5).Value = student.TotalAbsent;
                worksheet.Cell(row, 6).Value = student.TotalMarked;

                worksheet.Cell(row, 7).Value =
                    student.AttendancePercentage / 100.0;

                worksheet.Cell(row, 7).Style.NumberFormat.Format =
                    "0.00%";

                worksheet.Cell(row, 8).Value =
                    student.AttendanceShortage;

                worksheet.Cell(row, 8).Style.NumberFormat.Format =
                    "0.00";

                worksheet.Cell(row, 9).Value =
                    "Low Attendance";

                // Alternate Row Color
                if (row % 2 == 0)
                {
                    worksheet.Range(row, 1, row, lastColumn)
                        .Style.Fill.BackgroundColor =
                        ClosedXML.Excel.XLColor.FromHtml("#F8F9FA");
                }

                // Present Color
                worksheet.Cell(row, 4).Style.Font.FontColor =
                    ClosedXML.Excel.XLColor.FromHtml("#198754");

                worksheet.Cell(row, 4).Style.Font.Bold = true;

                // Absent Color
                worksheet.Cell(row, 5).Style.Font.FontColor =
                    ClosedXML.Excel.XLColor.FromHtml("#DC3545");

                worksheet.Cell(row, 5).Style.Font.Bold = true;

                // Attendance and Shortage Color
                worksheet.Range(row, 7, row, 9)
                    .Style.Font.FontColor =
                    ClosedXML.Excel.XLColor.FromHtml("#DC3545");

                worksheet.Range(row, 7, row, 9)
                    .Style.Font.Bold = true;

                worksheet.Cell(row, 9)
                    .Style.Fill.BackgroundColor =
                    ClosedXML.Excel.XLColor.FromHtml("#F8D7DA");

                worksheet.Row(row).Height = 23;

                row++;
            }

            // Empty Result
            if (model.Students.Count == 0)
            {
                worksheet.Range(row, 1, row, lastColumn).Merge();

                worksheet.Cell(row, 1).Value =
                    "No Low Attendance Students Found";

                worksheet.Cell(row, 1).Style.Alignment.Horizontal =
                    ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

                worksheet.Row(row).Height = 25;

                row++;
            }
            else
            {
                worksheet.Range(
                    headerRow, 1, row - 1, lastColumn)
                    .SetAutoFilter();
            }

            // Table Borders
            var tableRange = worksheet.Range(
                headerRow, 1, row - 1, lastColumn);

            tableRange.Style.Border.OutsideBorder =
                ClosedXML.Excel.XLBorderStyleValues.Thin;

            tableRange.Style.Border.InsideBorder =
                ClosedXML.Excel.XLBorderStyleValues.Thin;

            // Footer Note
            worksheet.Range(row + 1, 1, row + 1, lastColumn)
                .Merge();

            worksheet.Cell(row + 1, 1).Value =
                "Only students with marked attendance below the required percentage are displayed. Shortage is measured in percentage points (pp).";

            worksheet.Row(row + 1).Style.Font.Italic = true;

            worksheet.Row(row + 1).Style.Font.FontSize = 10;


            // Column Widths
            worksheet.Column(1).Width = 25;
            worksheet.Column(2).Width = 20;
            worksheet.Column(3).Width = 24;
            worksheet.Column(4).Width = 10;
            worksheet.Column(5).Width = 10;
            worksheet.Column(6).Width = 15;
            worksheet.Column(7).Width = 16;
            worksheet.Column(8).Width = 16;
            worksheet.Column(9).Width = 18;

            // Default Excel Zoom
            worksheet.SheetView.ZoomScale = 85;


            worksheet.Range(headerRow, 4, row - 1, 9)
                .Style.Alignment.Horizontal =
                ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

            // Freeze Table Header Only
            worksheet.SheetView.FreezeRows(headerRow);

            // Download Excel File
            using var stream = new System.IO.MemoryStream();

            workbook.SaveAs(stream);

            string fileName =
                $"LowAttendance_{model.Year}_{model.Month:00}.xlsx";

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }

        [HttpGet]
        public async Task<IActionResult> ExportMonthlyAttendanceToExcel(
            int? month,
            int? year,
            int? courseId)
        {
            var result = await MonthlyAttendance(
                month, year, courseId);

            if (result is not ViewResult viewResult ||
                viewResult.Model is not MyFirstProject.ViewModels
                    .MonthlyAttendanceViewModel model)
            {
                return result;
            }

            using var workbook = new ClosedXML.Excel.XLWorkbook();

            var worksheet = workbook.Worksheets.Add(
                "Monthly Attendance");

            int lastColumn = model.DaysInMonth + 6;

            // Report Title
            worksheet.Range(1, 1, 1, lastColumn).Merge();

            worksheet.Cell(1, 1).Value =
                "MONTHLY ATTENDANCE REPORT";

            var title = worksheet.Range(1, 1, 1, lastColumn);

            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 18;
            title.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
            title.Style.Fill.BackgroundColor =
                ClosedXML.Excel.XLColor.FromHtml("#0D6EFD");

            title.Style.Alignment.Horizontal =
                ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

            worksheet.Row(1).Height = 32;

            // Month and Year
            worksheet.Range(2, 1, 2, lastColumn).Merge();

            worksheet.Cell(2, 1).Value =
                new DateTime(model.Year, model.Month, 1)
                    .ToString("MMMM yyyy");

            worksheet.Row(2).Style.Font.Bold = true;

            // Summary
            worksheet.Cell(4, 1).Value = "Total Students";
            worksheet.Cell(4, 2).Value = model.TotalStudents;

            worksheet.Cell(5, 1).Value = "Total Present";
            worksheet.Cell(5, 2).Value = model.TotalPresent;

            worksheet.Cell(6, 1).Value = "Total Absent";
            worksheet.Cell(6, 2).Value = model.TotalAbsent;

            worksheet.Cell(7, 1).Value = "Overall Attendance";

            worksheet.Cell(7, 2).Value =
                model.AverageAttendancePercentage / 100.0;

            worksheet.Cell(7, 2).Style.NumberFormat.Format =
                "0.00%";

            worksheet.Range(4, 1, 7, 1).Style.Font.Bold = true;

            // Table Headers
            int headerRow = 9;

            worksheet.Cell(headerRow, 1).Value = "S.No.";
            worksheet.Cell(headerRow, 2).Value = "Student Name";
            worksheet.Cell(headerRow, 3).Value = "Course";

            for (int day = 1; day <= model.DaysInMonth; day++)
            {
                worksheet.Cell(headerRow, day + 3).Value = day;
            }

            worksheet.Cell(headerRow, model.DaysInMonth + 4)
                .Value = "Present";

            worksheet.Cell(headerRow, model.DaysInMonth + 5)
                .Value = "Absent";

            worksheet.Cell(headerRow, model.DaysInMonth + 6)
                .Value = "Attendance %";

            var header = worksheet.Range(
                headerRow, 1, headerRow, lastColumn);

            header.Style.Font.Bold = true;

            header.Style.Font.FontColor =
                ClosedXML.Excel.XLColor.White;

            header.Style.Fill.BackgroundColor =
                ClosedXML.Excel.XLColor.FromHtml("#343A40");

            header.Style.Alignment.Horizontal =
                ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

            worksheet.Row(headerRow).Height = 25;

            // Sunday and Current Date Highlight
            for (int day = 1; day <= model.DaysInMonth; day++)
            {
                var date = new DateTime(
                    model.Year, model.Month, day);

                var cell = worksheet.Cell(headerRow, day + 3);

                if (date == DateTime.Today)
                {
                    cell.Style.Fill.BackgroundColor =
                        ClosedXML.Excel.XLColor.FromHtml("#0D6EFD");
                }
                else if (date.DayOfWeek == DayOfWeek.Sunday)
                {
                    cell.Style.Fill.BackgroundColor =
                        ClosedXML.Excel.XLColor.FromHtml("#FFC107");

                    cell.Style.Font.FontColor =
                        ClosedXML.Excel.XLColor.Black;
                }
            }

            // Student Attendance Records
            int row = headerRow + 1;
            int serialNumber = 1;

            foreach (var student in model.Students)
            {
                worksheet.Cell(row, 1).Value = serialNumber++;
                worksheet.Cell(row, 2).Value = student.StudentName;
                worksheet.Cell(row, 3).Value = student.CourseName;

                for (int day = 1; day <= model.DaysInMonth; day++)
                {
                    string status =
                        student.DailyAttendance.TryGetValue(
                            day, out var value)
                            ? value
                            : "-";

                    var cell = worksheet.Cell(row, day + 3);

                    cell.Value = status;

                    if (status == "P")
                    {
                        cell.Style.Fill.BackgroundColor =
                            ClosedXML.Excel.XLColor.FromHtml("#D1E7DD");

                        cell.Style.Font.FontColor =
                            ClosedXML.Excel.XLColor.FromHtml("#198754");

                        cell.Style.Font.Bold = true;
                    }
                    else if (status == "A")
                    {
                        cell.Style.Fill.BackgroundColor =
                            ClosedXML.Excel.XLColor.FromHtml("#F8D7DA");

                        cell.Style.Font.FontColor =
                            ClosedXML.Excel.XLColor.FromHtml("#DC3545");

                        cell.Style.Font.Bold = true;
                    }
                }

                worksheet.Cell(row, model.DaysInMonth + 4)
                    .Value = student.TotalPresent;

                worksheet.Cell(row, model.DaysInMonth + 5)
                    .Value = student.TotalAbsent;

                var percentageCell = worksheet.Cell(
                    row, model.DaysInMonth + 6);

                if (student.TotalMarked == 0)
                {
                    percentageCell.Value = "N/A";
                }
                else
                {
                    percentageCell.Value =
                        student.AttendancePercentage / 100.0;

                    percentageCell.Style.NumberFormat.Format =
                        "0.00%";

                    percentageCell.Style.Font.FontColor =
                        student.AttendancePercentage >= 75
                        ? ClosedXML.Excel.XLColor.FromHtml("#198754")
                        : ClosedXML.Excel.XLColor.FromHtml("#DC3545");
                }

                percentageCell.Style.Font.Bold = true;

                row++;
            }

            // Table Formatting
            var tableRange = worksheet.Range(
                headerRow, 1, row - 1, lastColumn);

            tableRange.Style.Border.OutsideBorder =
                ClosedXML.Excel.XLBorderStyleValues.Thin;

            tableRange.Style.Border.InsideBorder =
                ClosedXML.Excel.XLBorderStyleValues.Thin;

            tableRange.Style.Alignment.Horizontal =
                ClosedXML.Excel.XLAlignmentHorizontalValues.Center;

            tableRange.Style.Alignment.Vertical =
                ClosedXML.Excel.XLAlignmentVerticalValues.Center;

            worksheet.Column(1).Width = 23;
            worksheet.Column(2).Width = 25;
            worksheet.Column(3).Width = 25;

            for (int col = 4; col <= model.DaysInMonth + 3; col++)
            {
                worksheet.Column(col).Width = 5;
            }

            worksheet.Column(model.DaysInMonth + 4).Width = 12;
            worksheet.Column(model.DaysInMonth + 5).Width = 12;
            worksheet.Column(model.DaysInMonth + 6).Width = 18;

            // Freeze Headers and First Three Columns
            worksheet.SheetView.Freeze(headerRow, 3);

            // Attendance Legend
            worksheet.Cell(row + 2, 1).Value = "P - Present";
            worksheet.Cell(row + 3, 1).Value = "A - Absent";
            worksheet.Cell(row + 4, 1).Value = "- Not Marked";

            // Download Excel File
            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            string fileName =
                $"Monthly_Attendance_{model.Year}_{model.Month:00}.xlsx";

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }


        [HttpGet]
        public async Task<IActionResult> LowAttendance(
            int? month,
            int? year,
            int? courseId)
        {
            int selectedMonth = month ?? DateTime.Today.Month;
            int selectedYear = year ?? DateTime.Today.Year;

            const double minimumAttendance = 75;

            if (selectedMonth < 1 || selectedMonth > 12 ||
                selectedYear < 1900 || selectedYear > 9998)
            {
                return BadRequest("Invalid month or year.");
            }

            var startDate = new DateTime(
                selectedYear, selectedMonth, 1);

            var endDate = startDate.AddMonths(1);

            var studentsQuery = _context.Students
                .AsNoTracking()
                .AsQueryable();

            if (courseId.HasValue)
            {
                studentsQuery = studentsQuery.Where(
                    s => s.CourseId == courseId.Value);
            }

            var students = await studentsQuery
                .OrderBy(s => s.Name)
                .ToListAsync();

            var attendanceRecords = await _context.Attendances
                .AsNoTracking()
                .Where(a => a.AttendanceDate >= startDate &&
                            a.AttendanceDate < endDate)
                .ToListAsync();

            var model = new MyFirstProject.ViewModels
                .LowAttendanceViewModel
            {
                Month = selectedMonth,
                Year = selectedYear,
                CourseId = courseId,
                MinimumAttendance = minimumAttendance,
                TotalStudents = students.Count
            };

            foreach (var student in students)
            {
                var records = attendanceRecords
                    .Where(a => a.StudentId == student.Id)
                    .ToList();

                int totalPresent = records.Count(
                    a => a.Status == "Present");

                int totalAbsent = records.Count(
                    a => a.Status == "Absent");

                int totalMarked = totalPresent + totalAbsent;

                if (totalMarked == 0)
                {
                    continue;
                }

                double percentage =
                    totalPresent * 100.0 / totalMarked;

                if (percentage < minimumAttendance)
                {
                    model.Students.Add(
                        new MyFirstProject.ViewModels
                            .LowAttendanceStudentViewModel
                        {
                            StudentId = student.Id,
                            StudentName = student.Name,
                            CourseName = student.Course ?? "",
                            PhotoPath = student.PhotoPath,
                            TotalPresent = totalPresent,
                            TotalAbsent = totalAbsent,
                            AttendancePercentage =
                                Math.Round(percentage, 2),
                            AttendanceShortage =
                                Math.Round(
                                    minimumAttendance - percentage, 2)
                        });
                }
            }

            model.Students = model.Students
                .OrderBy(s => s.AttendancePercentage)
                .ThenBy(s => s.StudentName)
                .ToList();

            model.LowAttendanceCount = model.Students.Count;

            ViewBag.Courses = new Microsoft.AspNetCore.Mvc.Rendering
                .SelectList(
                    await _context.Courses
                        .OrderBy(c => c.CourseName)
                        .ToListAsync(),
                    "Id",
                    "CourseName",
                    courseId);

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> MonthlyAttendance(
            int? month,
            int? year,
            int? courseId)
        {
            int selectedMonth = month ?? DateTime.Today.Month;
            int selectedYear = year ?? DateTime.Today.Year;

            if (selectedMonth < 1 || selectedMonth > 12 ||
                selectedYear < 1900 || selectedYear > 9998)
            {
                return BadRequest("Invalid month or year.");
            }

            var startDate = new DateTime(
                selectedYear, selectedMonth, 1);

            var endDate = startDate.AddMonths(1);

            int daysInMonth = DateTime.DaysInMonth(
                selectedYear, selectedMonth);

            var studentsQuery = _context.Students
                .AsNoTracking()
                .AsQueryable();

            if (courseId.HasValue)
            {
                studentsQuery = studentsQuery.Where(
                    s => s.CourseId == courseId.Value);
            }

            var students = await studentsQuery
                .OrderBy(s => s.Name)
                .ToListAsync();

            var attendanceRecords = await _context.Attendances
                .AsNoTracking()
                .Where(a => a.AttendanceDate >= startDate
                    && a.AttendanceDate < endDate)
                .ToListAsync();

            var model = new MyFirstProject.ViewModels
                .MonthlyAttendanceViewModel
            {
                Month = selectedMonth,
                Year = selectedYear,
                CourseId = courseId,
                DaysInMonth = daysInMonth,
                TotalStudents = students.Count
            };

            foreach (var student in students)
            {
                var studentAttendance = attendanceRecords
                    .Where(a => a.StudentId == student.Id)
                    .ToList();

                var studentModel = new MyFirstProject.ViewModels
                    .MonthlyAttendanceStudentViewModel
                {
                    StudentId = student.Id,
                    StudentName = student.Name,
                    CourseName = student.Course ?? "",
                    PhotoPath = student.PhotoPath
                };

                for (int day = 1; day <= daysInMonth; day++)
                {
                    var record = studentAttendance
                        .FirstOrDefault(a =>
                            a.AttendanceDate.Day == day);

                    string status = record?.Status switch
                    {
                        "Present" => "P",
                        "Absent" => "A",
                        _ => "-"
                    };

                    studentModel.DailyAttendance[day] = status;

                    if (status == "P")
                    {
                        studentModel.TotalPresent++;
                    }
                    else if (status == "A")
                    {
                        studentModel.TotalAbsent++;
                    }
                }

                model.Students.Add(studentModel);
            }

            model.TotalPresent = model.Students
                .Sum(s => s.TotalPresent);

            model.TotalAbsent = model.Students
                .Sum(s => s.TotalAbsent);

            int totalMarked =
                model.TotalPresent + model.TotalAbsent;

            model.AverageAttendancePercentage =
                totalMarked == 0
                    ? 0
                    : Math.Round(
                        model.TotalPresent * 100.0 / totalMarked, 2);

            ViewBag.Courses = new Microsoft.AspNetCore.Mvc.Rendering
                .SelectList(
                    await _context.Courses
                        .OrderBy(c => c.CourseName)
                        .ToListAsync(),
                    "Id",
                    "CourseName",
                    courseId);

            return View(model);
        }


        // Attendance form open karna
        public async Task<IActionResult> Create()
        {
            await LoadStudents();
            return View();
        }

        // Attendance save karna
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Attendance attendance)
        {
            if (attendance.Status != "Present" &&
                attendance.Status != "Absent")
            {
                ModelState.AddModelError(
                    nameof(attendance.Status),
                    "Please select Present or Absent.");
            }

            bool studentExists = await _context.Students
                .AnyAsync(s => s.Id == attendance.StudentId);

            if (!studentExists)
            {
                ModelState.AddModelError(
                    nameof(attendance.StudentId),
                    "Please select a valid student.");
            }
            else if (ModelState.IsValid)
            {
                DateTime selectedDate = attendance.AttendanceDate.Date;

                bool alreadyMarked = await _context.Attendances
                    .AnyAsync(a =>
                        a.StudentId == attendance.StudentId &&
                        a.AttendanceDate >= selectedDate &&
                        a.AttendanceDate < selectedDate.AddDays(1));

                if (alreadyMarked)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Attendance for this student has already been marked for this date.");
                }
            }

            if (ModelState.IsValid)
            {
                attendance.AttendanceDate = attendance.AttendanceDate.Date;

                _context.Attendances.Add(attendance);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            await LoadStudents(attendance.StudentId);
            return View(attendance);
        }

        // Student dropdown load karna
        private async Task LoadStudents(int? selectedStudentId = null)
        {
            var students = await _context.Students
                .OrderBy(s => s.Name)
                .ToListAsync();

            ViewBag.Students = new SelectList(
                students,
                "Id",
                "Name",
                selectedStudentId);
        }

    }
}