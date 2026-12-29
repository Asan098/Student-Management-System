
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MyFirstProject.Models
{
    public class Course
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter course name.")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage = "Course name must be between 2 and 100 characters.")]
        public string CourseName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter course duration.")]
        [StringLength(50,
            ErrorMessage = "Duration cannot exceed 50 characters.")]
        public string Duration { get; set; } = string.Empty;

        [Column(TypeName = "decimal(10,2)")]
        [Range(typeof(decimal), "0", "10000000",
        ErrorMessage = "Fees must be between 0 and 10000000.")]
        public decimal Fees { get; set; }
    }
}
