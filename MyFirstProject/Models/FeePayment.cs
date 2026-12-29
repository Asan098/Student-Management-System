
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MyFirstProject.Models
{
    public class FeePayment
    {
        public int Id { get; set; }

        // Unique payment request ID
        public Guid? PaymentRequestId { get; set; }

        // Student Relationship
        [Required(ErrorMessage = "Please select a student.")]
        public int StudentId { get; set; }

        [ForeignKey(nameof(StudentId))]
        [ValidateNever]
        public Student? Student { get; set; }

        // Payment Amount
        [Required(ErrorMessage = "Please enter payment amount.")]
        [Range(typeof(decimal), "0.01", "99999999.99",
            ErrorMessage = "Please enter a valid payment amount.")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        // Payment Date
        [Required(ErrorMessage = "Please select payment date.")]
        [DataType(DataType.Date)]
        public DateTime PaymentDate { get; set; } = DateTime.Today;

        // Payment Mode
        [Required(ErrorMessage = "Please select payment mode.")]
        [StringLength(30)]
        public string PaymentMode { get; set; } = string.Empty;

        // Transaction Reference
        [StringLength(100)]
        public string? TransactionReference { get; set; }

        // Additional Remarks
        [StringLength(500)]
        public string? Remarks { get; set; }

        // Record Creation Time
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
