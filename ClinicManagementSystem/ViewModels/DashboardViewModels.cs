using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalPatients { get; set; }
    public int TotalDoctors { get; set; }
    public int TotalAppointments { get; set; }
    public int Pending { get; set; }
    public int Approved { get; set; }
    public int Rescheduled { get; set; }
    public int Completed { get; set; }
    public int Cancelled { get; set; }
    public int TodayCount { get; set; }
    public int NewPatientsThisMonth { get; set; }
    /// <summary>Requests the front desk must act on: Pending, not waiting for the patient (doctor proposals), overdue ones included.</summary>
    public List<Appointment> PendingRequests { get; set; } = new();
    public int DeskRequestCount { get; set; }
    public DateTime Now { get; set; }
    public List<Appointment> RecentAppointments { get; set; } = new();
    public List<Appointment> UpcomingAppointments { get; set; } = new();
    public List<ActivityLog> RecentActivities { get; set; } = new();
    public string[] MonthLabels { get; set; } = Array.Empty<string>();
    public int[] MonthlyTotals { get; set; } = Array.Empty<int>();
    public int[] MonthlyCompleted { get; set; } = Array.Empty<int>();
    public bool IsAdmin { get; set; }
}

public class DoctorDashboardViewModel
{
    public Doctor Doctor { get; set; } = null!;
    public List<Appointment> TodayAppointments { get; set; } = new();
    public List<Appointment> UpcomingAppointments { get; set; } = new();
    /// <summary>Approved/Rescheduled visits from earlier days whose consultation was never done.</summary>
    public List<Appointment> OverdueAppointments { get; set; } = new();
    public int PendingCount { get; set; }
    public int CompletedThisMonth { get; set; }
    public int TotalPatients { get; set; }
    public int DraftConsultations { get; set; }
    public List<DoctorSchedule> Schedules { get; set; } = new();
    public DateTime Now { get; set; }
}

public class PatientDashboardViewModel
{
    public Patient Patient { get; set; } = null!;
    public Appointment? NextAppointment { get; set; }
    public List<Appointment> RecentAppointments { get; set; } = new();
    public int TotalAppointments { get; set; }
    public int PendingCount { get; set; }
    public int CompletedCount { get; set; }
    public int ReleasedSummaries { get; set; }
}

public class GlobalSearchViewModel
{
    public string Query { get; set; } = string.Empty;
    public List<Patient> Patients { get; set; } = new();
    public List<Doctor> Doctors { get; set; } = new();
    public List<Appointment> Appointments { get; set; } = new();
}

public record NotificationItem(string Icon, string Color, string Text, string Url, DateTime? When);
