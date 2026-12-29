
namespace MyFirstProject.ViewModels
{
    public class AttendanceReportViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = string.Empty;

        public int TotalDays { get; set; }

        public int PresentDays { get; set; }

        public int AbsentDays { get; set; }

        public double AttendancePercentage { get; set; }
    }
}
 