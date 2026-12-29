using System;

namespace MyFirstProject.ViewModels
{
    public class FeeReceiptViewModel
    {
        public int PaymentId { get; set; }

        public string ReceiptNumber =>
            $"REC-{PaymentId:D6}";

        public int StudentId { get; set; }

        public string StudentName { get; set; }
            = string.Empty;

        public string CourseName { get; set; }
            = string.Empty;

        public decimal Amount { get; set; }

        public DateTime PaymentDate { get; set; }

        public string PaymentMode { get; set; }
            = string.Empty;

        public string? TransactionReference { get; set; }

        public string? Remarks { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}