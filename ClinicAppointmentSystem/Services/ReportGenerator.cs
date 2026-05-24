// This file is for generating reports and saves them in the file.

using System.Text;
using ClinicAppointmentSystem.Models;

namespace ClinicAppointmentSystem.Services
{
    public class ReportGenerator
    {
        // The directory where report files will be saved.
        private readonly string _reportDir;
        private readonly AuditLogger _logger;

        // This constructor initializes the report generator with the specified report directory and audit logger.
        public ReportGenerator(string reportDir, AuditLogger logger)
        {
            _reportDir = reportDir;
            _logger = logger;
        }

        //  This method generates a comprehensive summary report of all clinic appointments, including overall statistics, breakdowns by status and doctor, and lists of upcoming and no-show appointments.
        public string GenerateSummaryReport(List<ClinicAppointment> all)
        {
            var active = all.Where(a => a.IsActive).ToList();
            var sb = new StringBuilder();
            string border = new string('=', 72);
            string line = new string('-', 72);

            // This block builds the report content using a StringBuilder, formatting the output with headers, sections, and tables for better readability.
            
            sb.AppendLine(border);
            sb.AppendLine("               CLINIC APPOINTMENT SYSTEM — SUMMARY REPORT");
            sb.AppendLine($"               Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine(border);
            sb.AppendLine();

            sb.AppendLine("  OVERALL STATISTICS");
            sb.AppendLine(line);
            sb.AppendLine($"  Total records (all)   : {all.Count}");
            sb.AppendLine($"  Active records        : {active.Count}");
            sb.AppendLine($"  Soft-deleted records  : {all.Count - active.Count}");
            sb.AppendLine();

            sb.AppendLine("  APPOINTMENTS BY STATUS");
            sb.AppendLine(line);
            foreach (var status in AppointmentStatus.All)
            {
                int cnt = active.Count(a => a.Status == status);
                sb.AppendLine($"  {status,-12} : {cnt,4}");
            }
            sb.AppendLine();

            sb.AppendLine("  APPOINTMENTS BY DOCTOR");
            sb.AppendLine(line);
            var byDoctor = active
                .GroupBy(a => a.DoctorName)
                .OrderByDescending(g => g.Count())
                .ToList();

            if (byDoctor.Count == 0)
            {
                sb.AppendLine("  (No active appointments)");
            }
            else
            {
                sb.AppendLine($"  {"Doctor",-28} {"Total",6}  {"Scheduled",10}  {"Completed",10}  {"Cancelled",10}");
                sb.AppendLine($"  {new string('-', 28)} {"------",6}  {"----------",10}  {"----------",10}  {"----------",10}");
                foreach (var g in byDoctor)
                {
                    sb.AppendLine($"  {g.Key,-28} {g.Count(),6}" +
                                  $"  {g.Count(a => a.Status == AppointmentStatus.Scheduled),10}" +
                                  $"  {g.Count(a => a.Status == AppointmentStatus.Completed),10}" +
                                  $"  {g.Count(a => a.Status == AppointmentStatus.Cancelled),10}");
                }
            }
            sb.AppendLine();

            sb.AppendLine("  UPCOMING APPOINTMENTS (NEXT 7 DAYS)");
            sb.AppendLine(line);
            var upcoming = active
                .Where(a => a.Status == AppointmentStatus.Scheduled &&
                            a.AppointmentDate >= DateTime.Now &&
                            a.AppointmentDate <= DateTime.Now.AddDays(7))
                .OrderBy(a => a.AppointmentDate)
                .ToList();

            if (upcoming.Count == 0)
            {
                sb.AppendLine("  No upcoming appointments in the next 7 days.");
            }
            else
            {
                sb.AppendLine($"  {"Date/Time",-18} {"Patient",-22} {"Doctor",-20} {"Reason"}");
                sb.AppendLine($"  {new string('-', 18)} {new string('-', 22)} {new string('-', 20)} {new string('-', 20)}");
                foreach (var a in upcoming)
                {
                    sb.AppendLine($"  {a.AppointmentDate,-18:yyyy-MM-dd HH:mm} {a.PatientName,-22} {a.DoctorName,-20} {Truncate(a.Reason, 24)}");
                }
            }
            sb.AppendLine();

            sb.AppendLine("  NO-SHOW APPOINTMENTS");
            sb.AppendLine(line);
            var noShows = active
                .Where(a => a.Status == AppointmentStatus.NoShow)
                .OrderByDescending(a => a.AppointmentDate)
                .ToList();

            if (noShows.Count == 0)
            {
                sb.AppendLine("  No no-show records.");
            }
            else
            {
                foreach (var a in noShows)
                    sb.AppendLine($"  {a.RecordId,-20} {a.PatientName,-22} {a.AppointmentDate:yyyy-MM-dd HH:mm}");
            }
            sb.AppendLine();
            sb.AppendLine(border);
            sb.AppendLine("  END OF REPORT");
            sb.AppendLine(border);

            string report = sb.ToString();
            string filename = SaveReport("summary", report);

            _logger.Log(AuditAction.Report, $"Summary report generated: {filename}");
            return filename;
        }

        // This method generates a detailed report of doctor workloads, showing each doctor's appointments, their statuses, and subtotals for completed and pending appointments.
        public string GenerateDoctorWorkloadReport(List<ClinicAppointment> all)
        {
            var active = all.Where(a => a.IsActive).ToList();
            var sb = new StringBuilder();
            string border = new string('=', 72);
            string line = new string('-', 72);

            sb.AppendLine(border);
            sb.AppendLine("              CLINIC APPOINTMENT SYSTEM — DOCTOR WORKLOAD REPORT");
            sb.AppendLine($"              Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine(border);

            var byDoctor = active
                .GroupBy(a => a.DoctorName)
                .OrderBy(g => g.Key)
                .ToList();

            if (byDoctor.Count == 0)
            {
                sb.AppendLine();
                sb.AppendLine("  No active appointment records found.");
            }
            else
            {
                foreach (var g in byDoctor)
                {
                    // For each doctor, this block formats a section of the report that lists their appointments in a table format, along with subtotals for completed and pending appointments.
                    sb.AppendLine();
                    sb.AppendLine($"  DR. {g.Key.ToUpper()}");
                    sb.AppendLine(line);
                    sb.AppendLine($"  {"ID",-22} {"Patient",-22} {"Date/Time",-18} {"Status",-12} {"Reason"}");
                    sb.AppendLine($"  {new string('-', 22)} {new string('-', 22)} {new string('-', 18)} {new string('-', 12)} {new string('-', 20)}");

                    foreach (var a in g.OrderBy(x => x.AppointmentDate))
                    {
                        sb.AppendLine($"  {a.RecordId,-22} {a.PatientName,-22} {a.AppointmentDate,-18:yyyy-MM-dd HH:mm} {a.Status,-12} {Truncate(a.Reason, 22)}");
                    }

                    sb.AppendLine();
                    sb.AppendLine($"  Subtotal: {g.Count()} appointment(s) | " +
                                  $"Completed: {g.Count(a => a.Status == AppointmentStatus.Completed)} | " +
                                  $"Pending: {g.Count(a => a.Status == AppointmentStatus.Scheduled)}");
                }
            }

            sb.AppendLine();
            sb.AppendLine(border);
            sb.AppendLine("  END OF REPORT");
            sb.AppendLine(border);

            string report = sb.ToString();
            string filename = SaveReport("doctor_workload", report);
            _logger.Log(AuditAction.Report, $"Doctor workload report generated: {filename}");
            return filename;
        }

        // This private helper method saves the generated report content to a text file in the specified report directory.
        private string SaveReport(string tag, string content)
        {
            string ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string filename = Path.Combine(_reportDir, $"report_{tag}_{ts}.txt");
            File.WriteAllText(filename, content);
            return filename;
        }

        // This private helper method truncates a string to a specified maximum length, adding an ellipsis if the string exceeds that length.
        private static string Truncate(string s, int max)
            => s.Length <= max ? s : s[..(max - 1)] + "…";
    }
}