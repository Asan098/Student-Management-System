
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MyFirstProject.Models;

namespace MyFirstProject.Data
{
    public class ApplicationDbContext
        : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Existing tables
        public DbSet<Student> Students => Set<Student>();

        public DbSet<Course> Courses => Set<Course>();

        // New attendance table
        public DbSet<Attendance> Attendances => Set<Attendance>();

        // New fee payment table
        public DbSet<FeePayment> FeePayments => Set<FeePayment>();

        // Protect fee payment history from accidental deletion
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Prevent duplicate payment requests
            builder.Entity<FeePayment>()
                .HasIndex(f => f.PaymentRequestId)
                .IsUnique()
                .HasFilter("[PaymentRequestId] IS NOT NULL");

            builder.Entity<FeePayment>()
                .HasOne(f => f.Student)
                .WithMany()
                .HasForeignKey(f => f.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
