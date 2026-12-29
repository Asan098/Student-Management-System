
using System.Collections.Generic;

namespace MyFirstProject.ViewModels
{
    public class LowAttendanceViewModel
    {
        public int Month { get; set; }

        public int Year { get; set; }

        public int? CourseId { get; set; }

        public double MinimumAttendance { get; set; } = 75;

        public int TotalStudents { get; set; }

        public int LowAttendanceCount { get; set; }

        public List<LowAttendanceStudentViewModel> Students
        { get; set; } = new();
    }

    public class LowAttendanceStudentViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = "";

        public string CourseName { get; set; } = "";

        public string? PhotoPath { get; set; }

        public int TotalPresent { get; set; }

        public int TotalAbsent { get; set; }

        public int TotalMarked =>
            TotalPresent + TotalAbsent;

        public double AttendancePercentage { get; set; }

        public double AttendanceShortage { get; set; }
    }
}
