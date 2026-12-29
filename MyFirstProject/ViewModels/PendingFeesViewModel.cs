using System.Collections.Generic;

namespace MyFirstProject.ViewModels
{
    public class PendingFeesViewModel
    {
        // SUMMARY CARDS
        public int TotalStudents { get; set; }

        public int PendingFeeStudents { get; set; }

        public int FeesNotSetStudents { get; set; }

        public decimal TotalAgreedFees { get; set; }

        public decimal TotalCollectedFees { get; set; }

        public decimal TotalPendingFees { get; set; }

        // SEARCH AND FILTER
        public string? Search { get; set; }

        public int? CourseId { get; set; }

        // STUDENT RECORDS
        public List<StudentFeeViewModel> Students { get; set; }
            = new List<StudentFeeViewModel>();
    }
}