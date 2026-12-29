
using MyFirstProject.Models;
using System.Collections.Generic;

namespace MyFirstProject.ViewModels
{
    public class DashboardViewModel
    {
        public int TotalStudents { get; set; }

        public int TotalCourses { get; set; }

        // Current Month Low Attendance Students
        public int LowAttendanceCount { get; set; }

        public double AverageAge { get; set; }

        // All courses ki fees ka total
        public decimal TotalFees { get; set; }

        public List<Student> RecentStudents { get; set; } = new();

        public List<CourseSummary> CourseSummaries { get; set; } = new();
    }

    public class CourseSummary
    {
        public string CourseName { get; set; } = string.Empty;

        public int StudentCount { get; set; }

        public decimal Fees { get; set; }
    }
}
