
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MyFirstProject.Models
{
    public class Student
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter student name.")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage = "Name must be between 2 and 100 characters.")]
        public string Name { get; set; } = string.Empty;

        [Range(1, 120,
            ErrorMessage = "Age must be between 1 and 120.")]
        public int Age { get; set; }

        // Existing course name, kept for compatibility
        [Required(ErrorMessage = "Please select a course.")]
        [StringLength(100,
            ErrorMessage = "Course cannot exceed 100 characters.")]
        public string Course { get; set; } = string.Empty;

        // Link to the Courses table.
        // Nullable so existing Student records are preserved.
        public int? CourseId { get; set; }

        // Student's agreed course fees at admission
        [Column(TypeName = "decimal(10,2)")]
        [Range(typeof(decimal), "0", "10000000",
            ErrorMessage = "Please enter valid agreed fees.")]
        public decimal? AgreedFees { get; set; }

        [ForeignKey(nameof(CourseId))]
        [ValidateNever]
        public MyFirstProject.Models.Course? CourseDetails { get; set; }

        // Uploaded student's photo path
        [ValidateNever]
        public string? PhotoPath { get; set; }
    }
}
