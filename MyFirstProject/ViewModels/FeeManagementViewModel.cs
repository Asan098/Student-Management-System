
using System.Collections.Generic;
using System.Linq;

namespace MyFirstProject.ViewModels
{
    public class FeeManagementViewModel
    {
        // Summary Cards
        public int TotalStudents { get; set; }

        public decimal TotalFees { get; set; }

        public decimal CollectedFees { get; set; }

        public decimal PendingFees { get; set; }

        public int FullyPaidStudents { get; set; }

        public int PendingFeeStudents { get; set; }

        public int FeesNotSetStudents { get; set; }

        // Fee Collection Percentage
        public decimal CollectionPercentage =>
            TotalFees > 0
                ? Math.Round(
                    CollectedFees * 100 / TotalFees, 2)
                : 0;

        // Student Fee Records
        public List<StudentFeeViewModel> Students { get; set; }
            = new();
    }

    public class StudentFeeViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; }
            = string.Empty;

        public string CourseName { get; set; }
            = string.Empty;

        public string? PhotoPath { get; set; }

        // Student Fee Details
        public decimal? AgreedFees { get; set; }

        public decimal PaidFees { get; set; }

        public decimal? PendingFees =>
            AgreedFees.HasValue
                ? Math.Max(AgreedFees.Value - PaidFees, 0)
                : null;

        // Payment Status
        public string PaymentStatus =>
            !AgreedFees.HasValue
                ? "Fees Not Set"
                : PaidFees >= AgreedFees.Value
                    ? "Fully Paid"
                    : PaidFees > 0
                        ? "Partially Paid"
                        : "Unpaid";
    }
}
