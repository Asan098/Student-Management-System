
using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MyFirstProject.ViewModels
{
    public class CollectFeesViewModel
    {
        public int StudentId { get; set; }

        // Unique payment request ID
        [Required(ErrorMessage = "Payment request ID is required.")]
        public Guid? PaymentRequestId { get; set; }

        [BindNever]
        public string StudentName { get; set; }
            = string.Empty;

        [BindNever]
        public string CourseName { get; set; }
            = string.Empty;

        [BindNever]
        public string? PhotoPath { get; set; }

        // Student's Agreed Fees
        [BindNever]
        public decimal? AgreedFees { get; set; }

        // Already Collected Fees
        [BindNever]
        public decimal PaidFees { get; set; }

        // Remaining Pending Fees
        public decimal? PendingFees =>
            AgreedFees.HasValue
                ? Math.Max(0m, AgreedFees.Value - PaidFees)
                : null;

        // New Payment Amount
        [Required(ErrorMessage =
            "Please enter payment amount.")]
        [Range(typeof(decimal), "0.01", "10000000",
            ErrorMessage =
            "Please enter a valid payment amount.")]
        [Display(Name = "Payment Amount")]
        public decimal? Amount { get; set; }

        // Payment Date
        [Required(ErrorMessage =
            "Please select payment date.")]
        [DataType(DataType.Date)]
        [Display(Name = "Payment Date")]
        public DateTime? PaymentDate { get; set; }
            = DateTime.Today;

        // Payment Mode
        [Required(ErrorMessage =
            "Please select payment mode.")]
        [StringLength(30)]
        [Display(Name = "Payment Mode")]
        public string PaymentMode { get; set; }
            = string.Empty;

        // Transaction Reference
        [StringLength(100)]
        [Display(Name = "Transaction Reference")]
        public string? TransactionReference { get; set; }

        // Payment Remarks
        [StringLength(500)]
        public string? Remarks { get; set; }
    }
}
