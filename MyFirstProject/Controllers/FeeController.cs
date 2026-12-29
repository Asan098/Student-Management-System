
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyFirstProject.Data;
using MyFirstProject.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using ClosedXML.Excel;
using QuestPDF.Infrastructure;

namespace MyFirstProject.Controllers
{
    [Authorize(Roles = "Admin")]
    public class FeeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FeeController(ApplicationDbContext context)
        {
            _context = context;
        }


        // COLLECT STUDENT FEES - GET
        [HttpGet]
        public IActionResult CollectFees(int id)
        {
            var student = _context.Students
                .AsNoTracking()
                .FirstOrDefault(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            // Check whether agreed fees are configured
            if (!student.AgreedFees.HasValue)
            {
                TempData["ErrorMessage"] =
                    "Please set agreed fees before collecting payment.";

                return RedirectToAction(nameof(SetFees),
                    new { id = student.Id });
            }

            // Calculate already collected fees
            decimal paidFees = _context.FeePayments
                .AsNoTracking()
                .Where(f => f.StudentId == student.Id)
                .Sum(f => (decimal?)f.Amount) ?? 0m;

            // Check whether fees are fully paid
            if (paidFees >= student.AgreedFees.Value)
            {
                TempData["ErrorMessage"] =
                    "This student's fees are already fully paid.";

                return RedirectToAction(nameof(Index));
            }

            // Prepare collect fees form
            var model = new CollectFeesViewModel
            {
                StudentId = student.Id,
                PaymentRequestId = Guid.NewGuid(),
                StudentName = student.Name,
                CourseName = student.Course,
                PhotoPath = student.PhotoPath,
                AgreedFees = student.AgreedFees,
                PaidFees = paidFees,
                PaymentDate = DateTime.Today
            };

            return View(model);
        }


        // COLLECT STUDENT FEES - POST
        [HttpPost]

        [ValidateAntiForgeryToken]
        public IActionResult CollectFees(CollectFeesViewModel model)
        {
            try
            {
                using var transaction = _context.Database
                    .BeginTransaction(
                        System.Data.IsolationLevel.Serializable);

                var student = _context.Students
                    .FirstOrDefault(s => s.Id == model.StudentId);

                if (student == null)
                {
                    return NotFound();
                }

                // Check whether payment request is already processed
                if (model.PaymentRequestId.HasValue &&
                    model.PaymentRequestId.Value != Guid.Empty)
                {
                    bool paymentExists = _context.FeePayments
                        .AsNoTracking()
                        .Any(f => f.PaymentRequestId ==
                            model.PaymentRequestId);

                    if (paymentExists)
                    {
                        TempData["ErrorMessage"] =
                            "This payment request has already been processed. Duplicate payment is not allowed.";

                        return RedirectToAction(nameof(Index));
                    }
                }

                // Reload student information
                model.StudentName = student.Name;
                model.CourseName = student.Course;
                model.PhotoPath = student.PhotoPath;
                model.AgreedFees = student.AgreedFees;

                // Calculate already collected fees
                model.PaidFees = _context.FeePayments
                    .Where(f => f.StudentId == student.Id)
                    .Sum(f => (decimal?)f.Amount) ?? 0m;

                // Validate unique payment request ID
                if (!model.PaymentRequestId.HasValue ||
                    model.PaymentRequestId.Value == Guid.Empty)
                {
                    ModelState.AddModelError(
                        nameof(model.PaymentRequestId),
                        "Invalid payment request. Please reopen the payment form.");
                }

                // Validate agreed fees
                if (!student.AgreedFees.HasValue)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Please set agreed fees before collecting payment.");
                }

                // Validate payment amount
                if (model.Amount.HasValue)
                {
                    decimal amount = model.Amount.Value;

                    if (amount <= 0)
                    {
                        ModelState.AddModelError(
                            nameof(model.Amount),
                            "Payment amount must be greater than zero.");
                    }

                    if (decimal.Round(amount, 2) != amount)
                    {
                        ModelState.AddModelError(
                            nameof(model.Amount),
                            "Please enter a maximum of two decimal places.");
                    }

                    if (model.PendingFees.HasValue &&
                        amount > model.PendingFees.Value)
                    {
                        ModelState.AddModelError(
                            nameof(model.Amount),
                            "Payment amount cannot exceed pending fees.");
                    }
                }

                // Validate payment date
                if (model.PaymentDate.HasValue &&
                    model.PaymentDate.Value.Date > DateTime.Today)
                {
                    ModelState.AddModelError(
                        nameof(model.PaymentDate),
                        "Payment date cannot be in the future.");
                }

                // Validate payment mode
                var allowedPaymentModes = new[]
                {
            "Cash",
            "UPI",
            "Bank Transfer",
            "Card"
        };

                if (!allowedPaymentModes.Contains(model.PaymentMode))
                {
                    ModelState.AddModelError(
                        nameof(model.PaymentMode),
                        "Please select a valid payment mode.");
                }

                // Return form if validation fails
                if (!ModelState.IsValid)
                {
                    return View(model);
                }

                // Create payment record
                var payment = new MyFirstProject.Models.FeePayment
                {
                    StudentId = student.Id,
                    PaymentRequestId = model.PaymentRequestId,
                    Amount = model.Amount!.Value,
                    PaymentDate = model.PaymentDate!.Value.Date,
                    PaymentMode = model.PaymentMode,
                    TransactionReference =
                        model.TransactionReference?.Trim(),
                    Remarks = model.Remarks?.Trim(),
                    CreatedAt = DateTime.UtcNow
                };

                _context.FeePayments.Add(payment);

                _context.SaveChanges();

                transaction.Commit();

                TempData["SuccessMessage"] =
                    "Student fees collected successfully.";

                return RedirectToAction(nameof(Index));
            }

            // Handle duplicate payment and database deadlock
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sqlEx &&
                      (sqlEx.Number == 2601 ||
                       sqlEx.Number == 2627 ||
                       sqlEx.Number == 1205))
            {
                _context.ChangeTracker.Clear();

                TempData["ErrorMessage"] =
                    "Payment conflict detected. Please verify the collected fees before trying again.";

                return RedirectToAction(nameof(Index));
            }

            // Handle direct SQL Server errors
            catch (SqlException ex)
                when (ex.Number == 2601 ||
                      ex.Number == 2627 ||
                      ex.Number == 1205)
            {
                _context.ChangeTracker.Clear();

                TempData["ErrorMessage"] =
                    "Payment conflict detected. Please verify the collected fees before trying again.";

                return RedirectToAction(nameof(Index));
            }
        }

        // SET STUDENT AGREED FEES - GET
        [HttpGet]
        public IActionResult SetFees(int id)
        {
            var student = _context.Students
                .AsNoTracking()
                .FirstOrDefault(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            // Get original course fees
            decimal? courseFees = null;

            if (student.CourseId.HasValue)
            {
                courseFees = _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == student.CourseId.Value)
                    .Select(c => (decimal?)c.Fees)
                    .FirstOrDefault();
            }
            else
            {
                courseFees = _context.Courses
                    .AsNoTracking()
                    .Where(c => c.CourseName == student.Course)
                    .Select(c => (decimal?)c.Fees)
                    .FirstOrDefault();
            }

            // Calculate already collected fees
            decimal paidFees = _context.FeePayments
                .AsNoTracking()
                .Where(f => f.StudentId == id)
                .Sum(f => (decimal?)f.Amount) ?? 0m;

            var model = new SetFeesViewModel
            {
                StudentId = student.Id,
                StudentName = student.Name,
                CourseName = student.Course,
                PhotoPath = student.PhotoPath,
                CourseFees = courseFees,
                PaidFees = paidFees,
                CurrentAgreedFees = student.AgreedFees,
                AgreedFees = student.AgreedFees
            };

            return View(model);
        }

        // SET STUDENT AGREED FEES - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetFees(SetFeesViewModel model)
        {
            using var transaction = _context.Database
                .BeginTransaction(
                    System.Data.IsolationLevel.Serializable);

            var student = _context.Students
                .FirstOrDefault(s => s.Id == model.StudentId);

            if (student == null)
            {
                return NotFound();
            }

            // Reload student details
            model.StudentName = student.Name;
            model.CourseName = student.Course;
            model.PhotoPath = student.PhotoPath;
            model.CurrentAgreedFees = student.AgreedFees;

            // Reload original course fees
            if (student.CourseId.HasValue)
            {
                model.CourseFees = _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == student.CourseId.Value)
                    .Select(c => (decimal?)c.Fees)
                    .FirstOrDefault();
            }
            else
            {
                model.CourseFees = _context.Courses
                    .AsNoTracking()
                    .Where(c => c.CourseName == student.Course)
                    .Select(c => (decimal?)c.Fees)
                    .FirstOrDefault();
            }

            // Calculate already collected fees
            model.PaidFees = _context.FeePayments
                .Where(f => f.StudentId == student.Id)
                .Sum(f => (decimal?)f.Amount) ?? 0m;

            // Validate agreed fees
            if (model.AgreedFees.HasValue)
            {
                decimal agreedFees = model.AgreedFees.Value;

                if (agreedFees < model.PaidFees)
                {
                    ModelState.AddModelError(
                        nameof(model.AgreedFees),
                        "Agreed fees cannot be less than already collected fees.");
                }

                if (decimal.Round(agreedFees, 2) != agreedFees)
                {
                    ModelState.AddModelError(
                        nameof(model.AgreedFees),
                        "Please enter fees with a maximum of two decimal places.");
                }
            }

            // Return form if validation fails
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Save agreed fees
            student.AgreedFees = model.AgreedFees;

            _context.SaveChanges();

            transaction.Commit();

            TempData["SuccessMessage"] =
                "Student agreed fees saved successfully.";

            return RedirectToAction(nameof(Index));
        }

        // EXPORT STUDENT PAYMENT HISTORY TO PDF
        [HttpGet]
        public IActionResult ExportPaymentHistoryToPdf(int id)
        {
            var student = _context.Students
                .AsNoTracking()
                .FirstOrDefault(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            var payments = _context.FeePayments
                .AsNoTracking()
                .Where(f => f.StudentId == id)
                .OrderByDescending(f => f.PaymentDate)
                .ThenByDescending(f => f.Id)
                .ToList();

            decimal paidFees = payments.Sum(f => f.Amount);

            decimal? pendingFees = student.AgreedFees.HasValue
                ? Math.Max(0m, student.AgreedFees.Value - paidFees)
                : null;

            string FormatFees(decimal? amount)
            {
                return amount.HasValue
                    ? $"INR {amount.Value:N2}"
                    : "Not Set";
            }

            string paymentStatus = !student.AgreedFees.HasValue
                ? "Fees Not Set"
                : paidFees >= student.AgreedFees.Value
                    ? "Fully Paid"
                    : paidFees > 0
                        ? "Partially Paid"
                        : "Unpaid";

            var generatedOn = DateTime.Now;

            var pdf = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(25);
                    page.PageColor(Colors.White);

                    page.DefaultTextStyle(x => x.FontSize(10));

                    // REPORT HEADER
                    page.Header().Column(column =>
                    {
                        column.Item().AlignCenter()
                            .Text("MyFirstProject")
                            .FontSize(25)
                            .Bold()
                            .FontColor(Colors.Blue.Darken2);

                        column.Item().AlignCenter()
                            .Text("Student Management System")
                            .FontSize(10)
                            .FontColor(Colors.Grey.Darken1);

                        column.Item().PaddingTop(8)
                            .AlignCenter()
                            .Text("STUDENT PAYMENT HISTORY REPORT")
                            .FontSize(17)
                            .Bold();

                        column.Item().PaddingVertical(10)
                            .LineHorizontal(1)
                            .LineColor(Colors.Blue.Lighten2);
                    });

                    // REPORT CONTENT
                    page.Content().Column(column =>
                    {
                        column.Spacing(10);

                        // STUDENT INFORMATION
                        column.Item().Row(row =>
                        {
                            row.RelativeItem().Column(left =>
                            {
                                left.Item()
                                    .Text($"Student Name: {student.Name}")
                                    .Bold();

                                left.Item().PaddingTop(4)
                                    .Text($"Course: {student.Course}");
                            });

                            row.RelativeItem().AlignRight()
                                .Column(right =>
                                {
                                    right.Item()
                                        .Text($"Student ID: #{student.Id}")
                                        .Bold();

                                    right.Item().PaddingTop(4)
                                        .Text($"Status: {paymentStatus}");
                                });
                        });

                        // FEE SUMMARY CARDS
                        column.Item().Row(row =>
                        {
                            row.Spacing(10);

                            void SummaryCard(
                                string label,
                                string value,
                                string color)
                            {
                                row.RelativeItem()
                                    .Border(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Background(Colors.Grey.Lighten5)
                                    .Padding(12)
                                    .Column(card =>
                                    {
                                        card.Item().AlignCenter()
                                            .Text(label)
                                            .FontSize(10);

                                        card.Item().PaddingTop(6)
                                            .AlignCenter()
                                            .Text(value)
                                            .FontSize(15)
                                            .Bold()
                                            .FontColor(color);
                                    });
                            }

                            SummaryCard(
                                "Agreed Fees",
                                FormatFees(student.AgreedFees),
                                Colors.Blue.Darken2);

                            SummaryCard(
                                "Paid Fees",
                                FormatFees(paidFees),
                                Colors.Green.Darken2);

                            SummaryCard(
                                "Pending Fees",
                                FormatFees(pendingFees),
                                Colors.Red.Darken2);

                            SummaryCard(
                                "Total Payments",
                                payments.Count.ToString(),
                                Colors.Cyan.Darken2);
                        });

                        // PAYMENT HISTORY TABLE
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(45);
                                columns.ConstantColumn(65);
                                columns.RelativeColumn(1.3f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.3f);
                                columns.RelativeColumn(1.1f);
                                columns.RelativeColumn(1.5f);
                                columns.RelativeColumn(2.2f);
                            });

                            string[] headers =
                            {
                        "S.No.",
                        "Payment ID",
                        "Receipt Number",
                        "Payment Date",
                        "Amount",
                        "Payment Mode",
                        "Transaction Reference",
                        "Remarks"
                    };

                            table.Header(header =>
                            {
                                foreach (var title in headers)
                                {
                                    header.Cell()
                                        .Background(Colors.Blue.Darken2)
                                        .Padding(7)
                                        .AlignCenter()
                                        .Text(title)
                                        .FontSize(9)
                                        .Bold()
                                        .FontColor(Colors.White);
                                }
                            });

                            int serialNo = 1;

                            foreach (var payment in payments)
                            {
                                var background = serialNo % 2 == 0
                                    ? Colors.Grey.Lighten4
                                    : Colors.White;

                                void AddCell(
                                    string value,
                                    bool isAmount = false)
                                {
                                    var text = table.Cell()
                                        .Background(background)
                                        .BorderBottom(1)
                                        .BorderColor(Colors.Grey.Lighten2)
                                        .Padding(7)
                                        .Text(value)
                                        .FontSize(9);

                                    if (isAmount)
                                    {
                                        text.Bold()
                                            .FontColor(
                                                Colors.Green.Darken2);
                                    }
                                }

                                AddCell(serialNo.ToString());

                                AddCell($"#{payment.Id}");

                                AddCell($"REC-{payment.Id:D6}");

                                AddCell(
                                    payment.PaymentDate
                                        .ToString("dd MMM yyyy"));

                                AddCell(
                                    FormatFees(payment.Amount), true);

                                AddCell(payment.PaymentMode);

                                AddCell(
                                    string.IsNullOrWhiteSpace(
                                        payment.TransactionReference)
                                        ? "Not Provided"
                                        : payment.TransactionReference);

                                AddCell(
                                    string.IsNullOrWhiteSpace(
                                        payment.Remarks)
                                        ? "Not Provided"
                                        : payment.Remarks);

                                serialNo++;
                            }

                            // EMPTY PAYMENT HISTORY
                            if (payments.Count == 0)
                            {
                                table.Cell().ColumnSpan(8)
                                    .Background(Colors.Amber.Lighten4)
                                    .Padding(15)
                                    .AlignCenter()
                                    .Text("No Payment Records Found")
                                    .Bold();
                            }
                        });

                        // TOTAL COLLECTED FEES
                        column.Item()
                            .Background(Colors.Green.Lighten5)
                            .Border(1)
                            .BorderColor(Colors.Green.Lighten2)
                            .Padding(12)
                            .Row(row =>
                            {
                                row.RelativeItem()
                                    .Text("TOTAL COLLECTED FEES")
                                    .Bold()
                                    .FontColor(Colors.Green.Darken2);

                                row.RelativeItem().AlignRight()
                                    .Text(FormatFees(paidFees))
                                    .FontSize(15)
                                    .Bold()
                                    .FontColor(Colors.Green.Darken2);
                            });
                    });

                    // REPORT FOOTER
                    page.Footer().Column(column =>
                    {
                        column.Item()
                            .LineHorizontal(1)
                            .LineColor(Colors.Grey.Lighten2);

                        column.Item().PaddingTop(7)
                            .Row(row =>
                            {
                                row.RelativeItem()
                                    .Text(
                                        $"Generated On: {generatedOn:dd MMM yyyy hh:mm tt}")
                                    .FontSize(9)
                                    .FontColor(Colors.Grey.Darken1);

                                row.RelativeItem().AlignCenter()
                                    .Text("Computer-generated report")
                                    .FontSize(9);

                                row.RelativeItem().AlignRight()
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
            }).GeneratePdf();

            return File(
                pdf,
                "application/pdf",
                $"PaymentHistory_Student_{student.Id}.pdf"
            );
        }

        // EXPORT STUDENT PAYMENT HISTORY TO EXCEL
        [HttpGet]
        public IActionResult ExportPaymentHistoryToExcel(int id)
        {
            var student = _context.Students
                .AsNoTracking()
                .FirstOrDefault(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            var payments = _context.FeePayments
                .AsNoTracking()
                .Where(f => f.StudentId == id)
                .OrderByDescending(f => f.PaymentDate)
                .ThenByDescending(f => f.Id)
                .ToList();

            decimal paidFees = payments.Sum(f => f.Amount);

            decimal? pendingFees = student.AgreedFees.HasValue
                ? Math.Max(0m, student.AgreedFees.Value - paidFees)
                : null;

            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add("Payment History");

            // REPORT TITLE
            worksheet.Range("A1:H1").Merge();
            worksheet.Cell("A1").Value = "MyFirstProject";

            worksheet.Range("A1:H1").Style
                .Fill.BackgroundColor = XLColor.FromHtml("#185C37");

            worksheet.Range("A1:H1").Style
                .Font.FontColor = XLColor.White;

            worksheet.Range("A1:H1").Style.Font.Bold = true;
            worksheet.Range("A1:H1").Style.Font.FontSize = 22;

            worksheet.Range("A1:H1").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Row(1).Height = 35;

            // REPORT SUBTITLE
            worksheet.Range("A2:H2").Merge();

            worksheet.Cell("A2").Value =
                "STUDENT PAYMENT HISTORY REPORT";

            worksheet.Range("A2:H2").Style.Font.Bold = true;
            worksheet.Range("A2:H2").Style.Font.FontSize = 14;

            worksheet.Range("A2:H2").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Row(2).Height = 28;

            // STUDENT INFORMATION
            worksheet.Range("A4:D4").Merge();
            worksheet.Cell("A4").Value =
                $"Student Name: {student.Name}";

            worksheet.Range("E4:H4").Merge();
            worksheet.Cell("E4").Value =
                $"Student ID: #{student.Id}";

            worksheet.Range("A5:D5").Merge();
            worksheet.Cell("A5").Value =
                $"Course: {student.Course}";

            worksheet.Range("E5:H5").Merge();
            worksheet.Cell("E5").Value =
                $"Generated On: {DateTime.Now:dd MMM yyyy hh:mm tt}";

            worksheet.Range("A4:H5").Style.Font.Bold = true;

            // FEE SUMMARY
            worksheet.Range("A7:B7").Merge();
            worksheet.Cell("A7").Value = "Agreed Fees";

            worksheet.Range("C7:D7").Merge();
            worksheet.Cell("C7").Value = "Paid Fees";

            worksheet.Range("E7:F7").Merge();
            worksheet.Cell("E7").Value = "Pending Fees";

            worksheet.Range("G7:H7").Merge();
            worksheet.Cell("G7").Value = "Total Payments";

            worksheet.Range("A8:B8").Merge();
            worksheet.Range("C8:D8").Merge();
            worksheet.Range("E8:F8").Merge();
            worksheet.Range("G8:H8").Merge();

            if (student.AgreedFees.HasValue)
            {
                worksheet.Cell("A8").Value =
                    student.AgreedFees.Value;
            }
            else
            {
                worksheet.Cell("A8").Value = "Not Set";
            }

            worksheet.Cell("C8").Value = paidFees;

            if (pendingFees.HasValue)
            {
                worksheet.Cell("E8").Value = pendingFees.Value;
            }
            else
            {
                worksheet.Cell("E8").Value = "Not Set";
            }

            worksheet.Cell("G8").Value = payments.Count;

            worksheet.Range("A7:H8").Style.Font.Bold = true;

            worksheet.Range("A7:H8").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Range("A7:H7").Style.Fill.BackgroundColor =
                XLColor.FromHtml("#E8F5E9");

            worksheet.Range("A8:H8").Style.Font.FontSize = 15;

            worksheet.Cell("A8").Style.Font.FontColor =
                XLColor.FromHtml("#2563EB");

            worksheet.Cell("C8").Style.Font.FontColor =
                XLColor.FromHtml("#198754");

            worksheet.Cell("E8").Style.Font.FontColor =
                XLColor.FromHtml("#DC3545");

            worksheet.Cell("G8").Style.Font.FontColor =
                XLColor.FromHtml("#0891B2");

            string currencyFormat = "\"₹\"#,##0.00";

            worksheet.Cell("A8").Style.NumberFormat.Format =
                currencyFormat;

            worksheet.Cell("C8").Style.NumberFormat.Format =
                currencyFormat;

            worksheet.Cell("E8").Style.NumberFormat.Format =
                currencyFormat;

            worksheet.Row(7).Height = 24;
            worksheet.Row(8).Height = 30;

            // TABLE HEADERS
            int headerRow = 10;

            string[] headers =
            {
        "S.No.",
        "Payment ID",
        "Receipt Number",
        "Payment Date",
        "Amount",
        "Payment Mode",
        "Transaction Reference",
        "Remarks"
    };

            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cell(headerRow, i + 1).Value =
                    headers[i];
            }

            var headerRange = worksheet.Range(
                headerRow, 1, headerRow, 8);

            headerRange.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#185C37");

            headerRange.Style.Font.FontColor = XLColor.White;
            headerRange.Style.Font.Bold = true;

            headerRange.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Row(headerRow).Height = 28;

            // PAYMENT RECORDS
            int row = headerRow + 1;
            int serialNo = 1;

            foreach (var payment in payments)
            {
                worksheet.Cell(row, 1).Value = serialNo++;
                worksheet.Cell(row, 2).Value = payment.Id;

                worksheet.Cell(row, 3).Value =
                    $"REC-{payment.Id:D6}";

                worksheet.Cell(row, 4).Value =
                    payment.PaymentDate;

                worksheet.Cell(row, 4).Style.NumberFormat.Format =
                    "dd MMM yyyy";

                worksheet.Cell(row, 5).Value = payment.Amount;

                worksheet.Cell(row, 5).Style.NumberFormat.Format =
                    currencyFormat;

                worksheet.Cell(row, 5).Style.Font.FontColor =
                    XLColor.FromHtml("#198754");

                worksheet.Cell(row, 5).Style.Font.Bold = true;

                worksheet.Cell(row, 6).Value =
                    payment.PaymentMode;

                worksheet.Cell(row, 7).Value =
                    string.IsNullOrWhiteSpace(payment.TransactionReference)
                        ? "Not Provided"
                        : payment.TransactionReference;

                worksheet.Cell(row, 8).Value =
                    string.IsNullOrWhiteSpace(payment.Remarks)
                        ? "Not Provided"
                        : payment.Remarks;

                var dataRange = worksheet.Range(row, 1, row, 8);

                if (row % 2 == 0)
                {
                    dataRange.Style.Fill.BackgroundColor =
                        XLColor.FromHtml("#F3F7F5");
                }

                dataRange.Style.Border.BottomBorder =
                    XLBorderStyleValues.Thin;

                dataRange.Style.Border.BottomBorderColor =
                    XLColor.FromHtml("#E5E7EB");

                worksheet.Cell(row, 7).Style.Alignment.WrapText = true;
                worksheet.Cell(row, 8).Style.Alignment.WrapText = true;

                worksheet.Row(row).AdjustToContents();

                row++;
            }

            // NO PAYMENT RECORDS
            if (payments.Count == 0)
            {
                worksheet.Range(row, 1, row, 8).Merge();

                worksheet.Cell(row, 1).Value =
                    "No Payment Records Found";

                worksheet.Range(row, 1, row, 8)
                    .Style.Fill.BackgroundColor =
                        XLColor.FromHtml("#FFF3CD");

                worksheet.Range(row, 1, row, 8)
                    .Style.Alignment.Horizontal =
                        XLAlignmentHorizontalValues.Center;

                worksheet.Range(row, 1, row, 8)
                    .Style.Font.Bold = true;

                worksheet.Row(row).Height = 30;

                row++;
            }
            else
            {
                worksheet.Range(headerRow, 1, row - 1, 8)
                    .SetAutoFilter();
            }

            // TOTAL COLLECTED FEES
            worksheet.Range(row, 1, row, 4).Merge();

            worksheet.Cell(row, 1).Value =
                "TOTAL COLLECTED FEES";

            worksheet.Cell(row, 5).Value = paidFees;

            worksheet.Cell(row, 5).Style.NumberFormat.Format =
                currencyFormat;

            worksheet.Range(row, 1, row, 8).Style.Font.Bold = true;

            worksheet.Range(row, 1, row, 8)
                .Style.Fill.BackgroundColor =
                    XLColor.FromHtml("#D1FAE5");

            worksheet.Cell(row, 5).Style.Font.FontColor =
                XLColor.FromHtml("#198754");

            worksheet.Row(row).Height = 28;

            // COLUMN WIDTHS
            worksheet.Column(1).Width = 10;
            worksheet.Column(2).Width = 15;
            worksheet.Column(3).Width = 20;
            worksheet.Column(4).Width = 19;
            worksheet.Column(5).Width = 18;
            worksheet.Column(6).Width = 20;
            worksheet.Column(7).Width = 28;
            worksheet.Column(8).Width = 40;

            // FINAL FORMATTING
            worksheet.SheetView.FreezeRows(headerRow);
            worksheet.SheetView.ZoomScale = 75;

            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"PaymentHistory_Student_{student.Id}.xlsx"
            );
        }

        // DOWNLOAD FEE PAYMENT RECEIPT
        [HttpGet]
        public IActionResult DownloadReceipt(int id)
        {
            var model = _context.FeePayments
                .AsNoTracking()
                .Where(f => f.Id == id && f.Student != null)
                .Select(f => new FeeReceiptViewModel
                {
                    PaymentId = f.Id,
                    StudentId = f.StudentId,
                    StudentName = f.Student!.Name,
                    CourseName = f.Student!.Course,
                    Amount = f.Amount,
                    PaymentDate = f.PaymentDate,
                    PaymentMode = f.PaymentMode,
                    TransactionReference = f.TransactionReference,
                    Remarks = f.Remarks,
                    CreatedAt = f.CreatedAt
                })
                .FirstOrDefault();

            if (model == null)
            {
                return NotFound();
            }

            var pdf = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(35);
                    page.PageColor(Colors.White);

                    page.DefaultTextStyle(x => x.FontSize(11));

                    // RECEIPT HEADER
                    page.Header().Column(column =>
                    {
                        column.Item().AlignCenter()
                            .Text("MyFirstProject")
                            .FontSize(26)
                            .Bold()
                            .FontColor(Colors.Blue.Darken2);

                        column.Item().AlignCenter()
                            .Text("Student Management System")
                            .FontSize(11)
                            .FontColor(Colors.Grey.Darken1);

                        column.Item().PaddingTop(15)
                            .AlignCenter()
                            .Text("FEE PAYMENT RECEIPT")
                            .FontSize(19)
                            .Bold();

                        column.Item().PaddingVertical(12)
                            .LineHorizontal(1)
                            .LineColor(Colors.Blue.Lighten2);
                    });

                    // RECEIPT CONTENT
                    page.Content().PaddingTop(10).Column(column =>
                    {
                        column.Spacing(12);

                        column.Item().Row(row =>
                        {
                            row.RelativeItem().Column(left =>
                            {
                                left.Item().Text("Receipt Number")
                                    .FontColor(Colors.Grey.Darken1);

                                left.Item().Text(model.ReceiptNumber)
                                    .Bold().FontSize(15);
                            });

                            row.RelativeItem().AlignRight().Column(right =>
                            {
                                right.Item().Text("Payment Date")
                                    .FontColor(Colors.Grey.Darken1);

                                right.Item()
                                    .Text(model.PaymentDate.ToString("dd MMM yyyy"))
                                    .Bold();
                            });
                        });

                        // STUDENT INFORMATION
                        column.Item()
                            .Background(Colors.Blue.Darken2)
                            .Padding(10)
                            .Text("STUDENT INFORMATION")
                            .Bold()
                            .FontColor(Colors.White);

                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1);
                                columns.RelativeColumn(2);
                            });

                            void AddRow(string label, string value)
                            {
                                table.Cell()
                                    .BorderBottom(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(10)
                                    .Text(label)
                                    .SemiBold();

                                table.Cell()
                                    .BorderBottom(1)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(10)
                                    .Text(value);
                            }

                            AddRow("Student ID", $"#{model.StudentId}");
                            AddRow("Student Name (Current)", model.StudentName);
                            AddRow("Course (Current)", model.CourseName);
                            AddRow("Payment ID", $"#{model.PaymentId}");
                            AddRow("Payment Mode", model.PaymentMode);

                            AddRow("Transaction Reference",
                                string.IsNullOrWhiteSpace(model.TransactionReference)
                                    ? "Not Provided"
                                    : model.TransactionReference);

                            AddRow("Remarks",
                                string.IsNullOrWhiteSpace(model.Remarks)
                                    ? "Not Provided"
                                    : model.Remarks);
                        });

                        // AMOUNT RECEIVED
                        column.Item()
                            .PaddingTop(10)
                            .Background(Colors.Green.Lighten5)
                            .Border(1)
                            .BorderColor(Colors.Green.Lighten2)
                            .Padding(20)
                            .Column(amount =>
                            {
                                amount.Item().AlignCenter()
                                    .Text("TOTAL AMOUNT RECEIVED")
                                    .FontSize(12)
                                    .Bold()
                                    .FontColor(Colors.Green.Darken2);

                                amount.Item().PaddingTop(8)
                                    .AlignCenter()
                                    .Text($"INR {model.Amount:N2}")
                                    .FontSize(30)
                                    .Bold()
                                    .FontColor(Colors.Green.Darken3);
                            });

                        column.Item().PaddingTop(15)
                            .AlignCenter()
                            .Text("Thank you for your payment.")
                            .FontSize(12)
                            .SemiBold();

                        column.Item().AlignCenter()
                            .Text("This receipt represents an individual fee payment.")
                            .FontSize(10)
                            .FontColor(Colors.Grey.Darken1);
                    });

                    // RECEIPT FOOTER
                    page.Footer().Column(column =>
                    {
                        column.Item()
                            .LineHorizontal(1)
                            .LineColor(Colors.Grey.Lighten2);

                        column.Item().PaddingTop(8)
                            .AlignCenter()
                            .Text("This is a computer-generated receipt.")
                            .FontSize(10)
                            .FontColor(Colors.Grey.Darken1);

                        column.Item().PaddingTop(5)
                            .AlignCenter()
                            .Text(text =>
                            {
                                text.Span("Page ");
                                text.CurrentPageNumber();
                                text.Span(" of ");
                                text.TotalPages();
                            });
                    });
                });
            }).GeneratePdf();

            return File(
                pdf,
                "application/pdf",
                $"{model.ReceiptNumber}.pdf"
            );
        }

        // STUDENT PAYMENT HISTORY
        [HttpGet]
        public IActionResult PaymentHistory(int id)
        {
            var student = _context.Students
                .AsNoTracking()
                .FirstOrDefault(s => s.Id == id);

            if (student == null)
            {
                return NotFound();
            }

            // Get student payment records
            var payments = _context.FeePayments
                .AsNoTracking()
                .Where(f => f.StudentId == id)
                .OrderByDescending(f => f.PaymentDate)
                .ThenByDescending(f => f.Id)
                .ToList();

            // Prepare payment history model
            var model = new PaymentHistoryViewModel
            {
                StudentId = student.Id,
                StudentName = student.Name,
                CourseName = student.Course,
                PhotoPath = student.PhotoPath,
                AgreedFees = student.AgreedFees,
                PaidFees = payments.Sum(f => f.Amount),
                Payments = payments
            };

            return View(model);
        }

        // COMMON PENDING FEES REPORT DATA
        private PendingFeesViewModel GetPendingFeesReport(
            string? search, int? courseId)
        {
            search = search?.Trim();

            var query = _context.Students.AsNoTracking();

            // SEARCH BY STUDENT NAME
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(s => s.Name.Contains(search));
            }

            // FILTER BY COURSE
            if (courseId.HasValue)
            {
                query = query.Where(s =>
                    s.CourseId == courseId.Value ||
                    (s.CourseId == null &&
                     _context.Courses.Any(c =>
                         c.Id == courseId.Value &&
                         c.CourseName == s.Course)));
            }

            // GET STUDENT FEE DETAILS
            var students = query
                .Select(s => new StudentFeeViewModel
                {
                    StudentId = s.Id,
                    StudentName = s.Name,
                    CourseName = s.Course,
                    PhotoPath = s.PhotoPath,
                    AgreedFees = s.AgreedFees,

                    PaidFees = _context.FeePayments
                        .Where(f => f.StudentId == s.Id)
                        .Sum(f => (decimal?)f.Amount) ?? 0m
                })
                .ToList();

            // ONLY STUDENTS WITH PENDING FEES
            var pendingStudents = students
                .Where(s =>
                    s.AgreedFees.HasValue &&
                    s.PendingFees > 0)
                .OrderByDescending(s => s.PendingFees)
                .ThenBy(s => s.StudentName)
                .ThenBy(s => s.StudentId)
                .ToList();

            // PREPARE REPORT
            var model = new PendingFeesViewModel
            {
                TotalStudents = students.Count,

                PendingFeeStudents = pendingStudents.Count,

                FeesNotSetStudents = students.Count(
                    s => !s.AgreedFees.HasValue),

                TotalAgreedFees = students.Sum(
                    s => s.AgreedFees ?? 0m),

                TotalCollectedFees = students.Sum(
                    s => s.PaidFees),

                TotalPendingFees = pendingStudents.Sum(
                    s => s.PendingFees ?? 0m),

                Search = search,

                CourseId = courseId,

                Students = pendingStudents
            };

            // COURSE DROPDOWN
            return model;
        }

        // PENDING FEES REPORT
        [HttpGet]
        public IActionResult PendingFees(string? search, int? courseId)
        {
            var model = GetPendingFeesReport(search, courseId);

            // COURSE DROPDOWN
            ViewBag.Courses = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
                _context.Courses
                    .AsNoTracking()
                    .OrderBy(c => c.CourseName)
                    .ToList(),
                "Id",
                "CourseName",
                courseId);

            return View(model);
        }

        // EXPORT PENDING FEES REPORT TO EXCEL
        [HttpGet]
        public IActionResult ExportPendingFeesToExcel(
            string? search, int? courseId)
        {
            var model = GetPendingFeesReport(search, courseId);

            string courseName = "All Courses";

            if (courseId.HasValue)
            {
                courseName = _context.Courses
                    .AsNoTracking()
                    .Where(c => c.Id == courseId.Value)
                    .Select(c => c.CourseName)
                    .FirstOrDefault() ?? "Unknown Course";
            }

            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add(
                "Pending Fees Report");

            string currencyFormat = "\"₹\"#,##0.00";

            // COLUMN WIDTHS
            worksheet.Column(1).Width = 10;
            worksheet.Column(2).Width = 15;
            worksheet.Column(3).Width = 25;
            worksheet.Column(4).Width = 26;
            worksheet.Column(5).Width = 20;
            worksheet.Column(6).Width = 20;
            worksheet.Column(7).Width = 20;
            worksheet.Column(8).Width = 22;

            // MAIN TITLE
            worksheet.Range("A1:H1").Merge();

            worksheet.Cell("A1").Value = "MyFirstProject";

            var title = worksheet.Range("A1:H1");

            title.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#185C37");

            title.Style.Font.FontColor = XLColor.White;
            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 22;

            title.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            title.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            worksheet.Row(1).Height = 38;

            // REPORT TITLE
            worksheet.Range("A2:H2").Merge();

            worksheet.Cell("A2").Value =
                "PENDING FEES REPORT";

            worksheet.Range("A2:H2").Style.Font.Bold = true;
            worksheet.Range("A2:H2").Style.Font.FontSize = 16;

            worksheet.Range("A2:H2").Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            worksheet.Row(2).Height = 30;

            // FILTER INFORMATION
            worksheet.Range("A4:D4").Merge();
            worksheet.Range("E4:H4").Merge();
            worksheet.Range("A5:H5").Merge();

            worksheet.Cell("A4").Value =
                $"Course: {courseName}";

            worksheet.Cell("E4").Value =
                $"Search: {(string.IsNullOrWhiteSpace(model.Search)
                    ? "All Students" : model.Search)}";

            worksheet.Cell("A5").Value =
                $"Generated On: {DateTime.Now:dd MMM yyyy hh:mm tt}";

            worksheet.Range("A4:H5").Style.Font.Bold = true;
            worksheet.Range("A4:H5").Style.Alignment.WrapText = true;

            worksheet.Row(4).Height = 30;
            worksheet.Row(5).Height = 22;

            // SUMMARY CARD HELPER
            void AddSummary(
                string labelRange,
                string valueRange,
                string label,
                decimal value,
                string color,
                bool isCurrency = false)
            {
                var labelCell = worksheet.Range(labelRange);
                var valueCell = worksheet.Range(valueRange);

                labelCell.Merge();
                valueCell.Merge();

                labelCell.FirstCell().Value = label;
                valueCell.FirstCell().Value = value;

                labelCell.Style.Fill.BackgroundColor =
                    XLColor.FromHtml("#E8F5E9");

                labelCell.Style.Font.Bold = true;

                valueCell.Style.Font.Bold = true;
                valueCell.Style.Font.FontSize = 16;

                valueCell.Style.Font.FontColor =
                    XLColor.FromHtml(color);

                labelCell.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                valueCell.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                valueCell.Style.Alignment.Vertical =
                    XLAlignmentVerticalValues.Center;

                if (isCurrency)
                {
                    valueCell.Style.NumberFormat.Format =
                        currencyFormat;
                }
            }

            // SUMMARY CARDS
            AddSummary(
                "A7:B7", "A8:B8",
                "Total Students",
                model.TotalStudents,
                "#0D6EFD");

            AddSummary(
                "C7:D7", "C8:D8",
                "Pending Fee Students",
                model.PendingFeeStudents,
                "#DC3545");

            AddSummary(
                "E7:F7", "E8:F8",
                "Fees Not Set",
                model.FeesNotSetStudents,
                "#D97706");

            AddSummary(
                "G7:H7", "G8:H8",
                "Total Pending Fees",
                model.TotalPendingFees,
                "#DC3545",
                true);

            AddSummary(
                "A10:D10", "A11:D11",
                "Total Agreed Fees",
                model.TotalAgreedFees,
                "#7C3AED",
                true);

            AddSummary(
                "E10:H10", "E11:H11",
                "Total Collected Fees",
                model.TotalCollectedFees,
                "#198754",
                true);

            worksheet.Row(7).Height = 24;
            worksheet.Row(8).Height = 32;
            worksheet.Row(10).Height = 24;
            worksheet.Row(11).Height = 32;

            int headerRow = 13;

            // FEES NOT SET WARNING
            if (model.FeesNotSetStudents > 0)
            {
                worksheet.Range("A13:H13").Merge();

                worksheet.Cell("A13").Value =
                    $"Warning: {model.FeesNotSetStudents} student(s) " +
                    "have no agreed fees configured. " +
                    "Their unknown balances are excluded.";

                var warning = worksheet.Range("A13:H13");

                warning.Style.Fill.BackgroundColor =
                    XLColor.FromHtml("#FFF3CD");

                warning.Style.Font.FontColor =
                    XLColor.FromHtml("#856404");

                warning.Style.Font.Bold = true;
                warning.Style.Alignment.WrapText = true;

                worksheet.Row(13).Height = 32;

                headerRow = 15;
            }

            // TABLE HEADERS
            string[] headers =
            {
        "S.No.",
        "Student ID",
        "Student Name",
        "Course",
        "Agreed Fees",
        "Paid Fees",
        "Pending Fees",
        "Payment Status"
    };

            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cell(headerRow, i + 1).Value =
                    headers[i];
            }

            var headerRange = worksheet.Range(
                headerRow, 1, headerRow, 8);

            headerRange.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#185C37");

            headerRange.Style.Font.FontColor = XLColor.White;
            headerRange.Style.Font.Bold = true;

            headerRange.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            headerRange.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            worksheet.Row(headerRow).Height = 30;

            int row = headerRow + 1;
            int serialNo = 1;

            // STUDENT RECORDS
            foreach (var student in model.Students)
            {
                worksheet.Cell(row, 1).Value = serialNo++;
                worksheet.Cell(row, 2).Value = student.StudentId;
                worksheet.Cell(row, 3).Value = student.StudentName;
                worksheet.Cell(row, 4).Value = student.CourseName;

                worksheet.Cell(row, 5).Value =
                    student.AgreedFees ?? 0m;

                worksheet.Cell(row, 6).Value =
                    student.PaidFees;

                worksheet.Cell(row, 7).Value =
                    student.PendingFees ?? 0m;

                worksheet.Cell(row, 8).Value =
                    student.PaymentStatus;

                worksheet.Range(row, 5, row, 7)
                    .Style.NumberFormat.Format = currencyFormat;

                var dataRange = worksheet.Range(row, 1, row, 8);

                if (row % 2 == 0)
                {
                    dataRange.Style.Fill.BackgroundColor =
                        XLColor.FromHtml("#F3F7F5");
                }

                dataRange.Style.Border.BottomBorder =
                    XLBorderStyleValues.Thin;

                dataRange.Style.Border.BottomBorderColor =
                    XLColor.FromHtml("#E5E7EB");

                dataRange.Style.Alignment.Vertical =
                    XLAlignmentVerticalValues.Center;

                worksheet.Cell(row, 3).Style.Alignment.WrapText = true;
                worksheet.Cell(row, 4).Style.Alignment.WrapText = true;

                // PAID FEES COLOR
                worksheet.Cell(row, 6).Style.Font.FontColor =
                    XLColor.FromHtml("#198754");

                // PENDING FEES COLOR
                worksheet.Cell(row, 7).Style.Font.FontColor =
                    XLColor.FromHtml("#DC3545");

                worksheet.Cell(row, 7).Style.Font.Bold = true;

                // PAYMENT STATUS COLOR
                if (student.PaidFees > 0)
                {
                    worksheet.Cell(row, 8).Style.Fill.BackgroundColor =
                        XLColor.FromHtml("#FFF3CD");

                    worksheet.Cell(row, 8).Style.Font.FontColor =
                        XLColor.FromHtml("#856404");
                }
                else
                {
                    worksheet.Cell(row, 8).Style.Fill.BackgroundColor =
                        XLColor.FromHtml("#F8D7DA");

                    worksheet.Cell(row, 8).Style.Font.FontColor =
                        XLColor.FromHtml("#842029");
                }

                worksheet.Cell(row, 8).Style.Font.Bold = true;

                worksheet.Row(row).AdjustToContents();

                worksheet.Row(row).Height =
                    Math.Max(26, worksheet.Row(row).Height);

                row++;
            }

            // EMPTY REPORT
            if (model.Students.Count == 0)
            {
                worksheet.Range(row, 1, row, 8).Merge();

                worksheet.Cell(row, 1).Value =
                    "No Pending Fee Records Found";

                var emptyRange = worksheet.Range(row, 1, row, 8);

                emptyRange.Style.Fill.BackgroundColor =
                    XLColor.FromHtml("#D1FAE5");

                emptyRange.Style.Font.FontColor =
                    XLColor.FromHtml("#198754");

                emptyRange.Style.Font.Bold = true;

                emptyRange.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                worksheet.Row(row).Height = 32;

                row++;
            }
            else
            {
                // ENABLE COLUMN FILTERS
                worksheet.Range(
                    headerRow, 1, row - 1, 8)
                    .SetAutoFilter();
            }

            // TOTAL PENDING FEES
            worksheet.Range(row, 1, row, 6).Merge();

            worksheet.Cell(row, 1).Value =
                "TOTAL PENDING FEES";

            worksheet.Cell(row, 7).Value =
                model.TotalPendingFees;

            worksheet.Cell(row, 7).Style.NumberFormat.Format =
                currencyFormat;

            var totalRange = worksheet.Range(row, 1, row, 8);

            totalRange.Style.Fill.BackgroundColor =
                XLColor.FromHtml("#F8D7DA");

            totalRange.Style.Font.FontColor =
                XLColor.FromHtml("#842029");

            totalRange.Style.Font.Bold = true;

            worksheet.Row(row).Height = 30;

            // FREEZE HEADERS
            worksheet.SheetView.FreezeRows(headerRow);

            worksheet.SheetView.ZoomScale = 85;

            // DOWNLOAD EXCEL FILE
            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"PendingFeesReport_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
        }

        // STUDENT FEE MANAGEMENT
        [HttpGet]
        public IActionResult Index()
        {
            var students = _context.Students
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .ThenBy(s => s.Id)
                .Select(s => new StudentFeeViewModel
                {
                    StudentId = s.Id,

                    StudentName = s.Name,

                    CourseName = s.Course,

                    PhotoPath = s.PhotoPath,

                    AgreedFees = s.AgreedFees,

                    PaidFees = _context.FeePayments
                        .Where(f => f.StudentId == s.Id)
                        .Sum(f => (decimal?)f.Amount) ?? 0m
                })
                .ToList();

            var model = new FeeManagementViewModel
            {
                TotalStudents = students.Count,

                TotalFees = students
                    .Sum(s => s.AgreedFees ?? 0m),

                CollectedFees = students
                    .Sum(s => s.PaidFees),

                PendingFees = students
                    .Sum(s => s.PendingFees ?? 0m),

                FullyPaidStudents = students
                    .Count(s => s.PaymentStatus == "Fully Paid"),

                PendingFeeStudents = students
                    .Count(s => s.PendingFees > 0),

                FeesNotSetStudents = students
                    .Count(s => !s.AgreedFees.HasValue),

                Students = students
            };

            return View(model);
        }
    }
}
