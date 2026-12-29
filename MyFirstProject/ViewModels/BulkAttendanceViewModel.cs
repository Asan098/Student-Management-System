
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MyFirstProject.ViewModels
{
    public class BulkAttendanceViewModel
    {
        [Required]
        [DataType(DataType.Date)]
        public DateTime AttendanceDate { get; set; }
            = DateTime.Today;

        public int? CourseId { get; set; }

        public List<BulkAttendanceStudentViewModel> Students
        { get; set; } = new();
    }

    public class BulkAttendanceStudentViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = "";

        public string CourseName { get; set; } = "";

        public string? PhotoPath { get; set; }

        [Required]
        public string Status { get; set; } = "Present";

        public string? Remarks { get; set; }

        public bool AlreadyMarked { get; set; }
    }
}
