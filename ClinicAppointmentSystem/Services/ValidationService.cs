// This file provides centralized validation logic for clinic appointment data fields and records.

using ClinicAppointmentSystem.Models;

namespace ClinicAppointmentSystem.Services
{
    public static class ValidationService
    {
        // ── Field-level validators ────────────────────────────────────────────

        /// <summary>Validates a non-blank name field.</summary>
        public static (bool ok, string error) ValidateName(string value, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value))
                return (false, $"{fieldName} cannot be empty.");

            if (value.Trim().Length < 2)
                return (false, $"{fieldName} must be at least 2 characters.");

            if (value.Length > 100)
                return (false, $"{fieldName} must not exceed 100 characters.");

            // Allow letters, spaces, hyphens, apostrophes, dots
            foreach (char c in value.Trim())
            {
                if (!char.IsLetter(c) && c != ' ' && c != '-' && c != '\'' && c != '.')
                    return (false, $"{fieldName} contains invalid character '{c}'. Only letters, spaces, hyphens, apostrophes, and dots are allowed.");
            }

            return (true, string.Empty);
        }

        /// <summary>Validates the appointment date/time string.</summary>
        public static (bool ok, string error, DateTime parsed) ValidateAppointmentDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return (false, "Appointment date cannot be empty.", default);

            if (!DateTime.TryParse(value, out DateTime dt))
                return (false, $"'{value}' is not a valid date/time. Use format: yyyy-MM-dd HH:mm", default);

            if (dt < DateTime.Now.AddMinutes(-5))
                return (false, "Appointment date cannot be in the past.", default);

            if (dt > DateTime.Now.AddYears(2))
                return (false, "Appointment date cannot be more than 2 years in the future.", default);

            return (true, string.Empty, dt);
        }

        /// <summary>Validates a free-text reason field.</summary>
        public static (bool ok, string error) ValidateReason(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return (false, "Reason cannot be empty.");

            if (value.Trim().Length < 3)
                return (false, "Reason must be at least 3 characters.");

            if (value.Length > 250)
                return (false, "Reason must not exceed 250 characters.");

            return (true, string.Empty);
        }

        /// <summary>Validates status against the allowed enum.</summary>
        public static (bool ok, string error) ValidateStatus(string value)
        {
            if (!AppointmentStatus.All.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                return (false,
                    $"Invalid status '{value}'. Allowed values: {string.Join(", ", AppointmentStatus.All)}");
            }
            return (true, string.Empty);
        }

        /// <summary>Validates a full ClinicAppointment object.</summary>
        public static List<string> ValidateRecord(ClinicAppointment appt)
        {
            var errors = new List<string>();

            var (ok1, e1) = ValidateName(appt.PatientName, "Patient Name");
            if (!ok1) errors.Add(e1);

            var (ok2, e2) = ValidateName(appt.DoctorName, "Doctor Name");
            if (!ok2) errors.Add(e2);

            // AppointmentDate is already a DateTime at this point, just range-check
            if (appt.AppointmentDate == default)
                errors.Add("Appointment date is missing.");

            var (ok3, e3) = ValidateReason(appt.Reason);
            if (!ok3) errors.Add(e3);

            var (ok4, e4) = ValidateStatus(appt.Status);
            if (!ok4) errors.Add(e4);

            return errors;
        }
    }
}