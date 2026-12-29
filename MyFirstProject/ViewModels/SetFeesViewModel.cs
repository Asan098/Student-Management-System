
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MyFirstProject.ViewModels
{
    public class SetFeesViewModel
    {
        public int StudentId { get; set; }

        [BindNever]
        public string StudentName { get; set; }
            = string.Empty;

        [BindNever]
        public string CourseName { get; set; }
            = string.Empty;

        [BindNever]
        public string? PhotoPath { get; set; }

        // Original Course Fees
        [BindNever]
        public decimal? CourseFees { get; set; }

        // Already Collected Fees
        [BindNever]
        public decimal PaidFees { get; set; }

        // Current Agreed Fees saved in database
        [BindNever]
        public decimal? CurrentAgreedFees { get; set; }

        // Student's Final Agreed Fees
        [Required(ErrorMessage =
            "Please enter agreed fees.")]

        [Range(typeof(decimal), "0", "10000000",
            ErrorMessage =
            "Fees must be between 0 and 10000000.")]

        [Display(Name = "Agreed Fees")]
        public decimal? AgreedFees { get; set; }
    }
}
