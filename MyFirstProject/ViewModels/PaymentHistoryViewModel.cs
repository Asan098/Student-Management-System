using System;
using System.Collections.Generic;
using System.Linq;
using MyFirstProject.Models;

namespace MyFirstProject.ViewModels
{
    public class PaymentHistoryViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = string.Empty;

        public string CourseName { get; set; } = string.Empty;

        public string? PhotoPath { get; set; }

        public decimal? AgreedFees { get; set; }

        public decimal PaidFees { get; set; }

        public decimal? PendingFees =>
            AgreedFees.HasValue
                ? Math.Max(0m, AgreedFees.Value - PaidFees)
                : null;

        public int TotalPayments => Payments.Count;

        public decimal CollectionPercentage =>
            AgreedFees.HasValue && AgreedFees.Value > 0
                ? Math.Round(
                    PaidFees / AgreedFees.Value * 100, 2)
                : 0m;

        public string PaymentStatus =>
            !AgreedFees.HasValue
                ? "Fees Not Set"
                : PaidFees >= AgreedFees.Value
                    ? "Fully Paid"
                    : PaidFees > 0
                        ? "Partially Paid"
                        : "Unpaid";

        public List<FeePayment> Payments { get; set; }
            = new List<FeePayment>();
    }
}