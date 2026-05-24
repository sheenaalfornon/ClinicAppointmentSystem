// This file defines the clinic appointment model, including status options, properties, and serialization logic.

namespace ClinicAppointmentSystem.Models
{
    /// <summary>
    /// Appointment status options.
    /// </summary>
    public static class AppointmentStatus
    {
        public const string Scheduled = "Scheduled";
        public const string Completed = "Completed";
        public const string Cancelled = "Cancelled";
        public const string NoShow = "NoShow";

        public static readonly string[] All =
            { Scheduled, Completed, Cancelled, NoShow };
    }

    /// <summary>
    /// Core record model for a clinic appointment.
    /// </summary>
    public class ClinicAppointment
    {
        // ── Identity ──────────────────────────────────────────────────────────
        public string RecordId { get; set; } = string.Empty;

        // ── Domain Fields (≥ 4 required) ──────────────────────────────────────
        public string PatientName { get; set; } = string.Empty;   // 1
        public string DoctorName { get; set; } = string.Empty;   // 2
        public DateTime AppointmentDate { get; set; }                  // 3
        public string Reason { get; set; } = string.Empty;   // 4
        public string Status { get; set; } = AppointmentStatus.Scheduled; // 5

        // ── Audit / Lifecycle Fields ──────────────────────────────────────────
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; } = true;
        public string Checksum { get; set; } = string.Empty;

        // ── Helpers ───────────────────────────────────────────────────────────

        /// <summary>Returns a display-friendly one-line summary.</summary>
        public string ToDisplayString()
            => $"[{RecordId}] {PatientName,-22} | Dr. {DoctorName,-18} | " +
               $"{AppointmentDate:yyyy-MM-dd HH:mm} | {Status,-10} | {Reason}";

        /// <summary>Pipe-delimited serialization (10 fields).</summary>
        public string Serialize()
            => string.Join("|",
                RecordId,
                Escape(PatientName),
                Escape(DoctorName),
                AppointmentDate.ToString("o"),
                Escape(Reason),
                Status,
                CreatedAt.ToString("o"),
                UpdatedAt.ToString("o"),
                IsActive ? "1" : "0",
                Checksum);

        /// <summary>Reconstructs a record from one pipe-delimited line.</summary>
        public static ClinicAppointment? Deserialize(string line)
        {
            var p = line.Split('|');
            if (p.Length != 10) return null;

            return new ClinicAppointment
            {
                RecordId = p[0],
                PatientName = Unescape(p[1]),
                DoctorName = Unescape(p[2]),
                AppointmentDate = DateTime.Parse(p[3]),
                Reason = Unescape(p[4]),
                Status = p[5],
                CreatedAt = DateTime.Parse(p[6]),
                UpdatedAt = DateTime.Parse(p[7]),
                IsActive = p[8] == "1",
                Checksum = p[9]
            };
        }

        // Minimal pipe / newline escaping so we never break the format.
        private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("|", "\\p").Replace("\n", "\\n");
        private static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\p", "|").Replace("\\\\", "\\");
    }
}