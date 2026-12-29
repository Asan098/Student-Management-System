
using System;
using System.Collections.Generic;

namespace MyFirstProject.ViewModels
{
    public class MonthlyAttendanceViewModel
    {
        public int Month { get; set; }
            = DateTime.Today.Month;

        public int Year { get; set; }
            = DateTime.Today.Year;

        public int? CourseId { get; set; }

        public int DaysInMonth { get; set; }

        public int TotalStudents { get; set; }

        public int TotalPresent { get; set; }

        public int TotalAbsent { get; set; }

        public double AverageAttendancePercentage { get; set; }

        public List<MonthlyAttendanceStudentViewModel> Students
        { get; set; } = new();
    }

    public class MonthlyAttendanceStudentViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = "";

        public string CourseName { get; set; } = "";

        public string? PhotoPath { get; set; }

        public Dictionary<int, string> DailyAttendance
        { get; set; } = new();

        public int TotalPresent { get; set; }

        public int TotalAbsent { get; set; }

        public int TotalMarked
            => TotalPresent + TotalAbsent;

        public double AttendancePercentage
            => TotalMarked == 0
                ? 0
                : Math.Round(
                    TotalPresent * 100.0 / TotalMarked, 2);
    }
}
