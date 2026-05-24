using ClinicAppointmentSystem.Models;
using ClinicAppointmentSystem.Services;

namespace ClinicAppointmentSystem.Controllers
{
    public class MenuController
    {
        // This controller class is responsible for displaying the menu, handling user input, and coordinating actions between the repository, logger, and report generator.
        private readonly FileRepository _repo;
        private readonly AuditLogger _logger;
        private readonly ReportGenerator _reporter;

        // This is the default constructor that initializes the repository, logger, and report generator.
        public MenuController()
        {
            string baseDir = AppContext.BaseDirectory;
            string dataDir = Path.Combine(baseDir, "data");
            string reportsDir = Path.Combine(baseDir, "data", "reports");

            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(reportsDir);

            string dataFile = Path.Combine(dataDir, "appointments.dat");
            string auditFile = Path.Combine(dataDir, "audit.log");

            _logger = new AuditLogger(auditFile);
            _repo = new FileRepository(dataFile, _logger);
            _reporter = new ReportGenerator(reportsDir, _logger);

            _repo.InitialiseStorage();
            _logger.Log(AuditAction.Startup, $"Application started. DataDir={dataDir}");
        }

        // This is the entry point for the menu system. It displays the main menu and handles user input to navigate to different functions.
        public void Run()
        {
            PrintBanner();

            bool running = true;
            while (running)
            {
                PrintMainMenu();
                string choice = Prompt("Select option").Trim();

                try
                {
                    switch (choice)
                    {
                        case "1": HandleAddRecord(); break;
                        case "2": HandleViewRecords(); break;
                        case "3": HandleSearchRecords(); break;
                        case "4": HandleUpdateRecord(); break;
                        case "5": HandleSoftDelete(); break;
                        case "6": HandleReports(); break;
                        case "7": HandleAuditLog(); break;
                        case "8": HandleAdvancedMenu(); break;
                        case "0":
                            _logger.Log(AuditAction.Shutdown, "User exited application.");
                            PrintInfo("Goodbye! All data has been saved.");
                            running = false;
                            break;
                        default:
                            PrintWarning($"'{choice}' is not a valid menu option.");
                            break;
                    }
                }
                catch (IOException ioEx)
                {
                    _logger.LogError("IO error in menu action.", ioEx);
                    PrintError($"File I/O error: {ioEx.Message}");
                }
                catch (Exception ex)
                {
                    _logger.LogError("Unexpected error in menu action.", ex);
                    PrintError($"Unexpected error: {ex.Message}");
                }
            }
        }

        // ============================
        //  1 – ADD NEW APPOINTMENT
        // ============================
        private void HandleAddRecord()
        {
            PrintSectionHeader("ADD NEW APPOINTMENT");

            // This is where we prompt the user for each field of the appointment record. I used the PromptValidated helper method to ensure that the input is valid according to the rules defined in the ValidationService.
            string patientName = PromptValidated("Patient Name",
                v => ValidationService.ValidateName(v, "Patient Name"));

            string doctorName = PromptValidated("Doctor Name",
                v => ValidationService.ValidateName(v, "Doctor Name"));

            DateTime apptDate = PromptValidatedDate();

            string reason = PromptValidated("Reason for Visit",
                v => ValidationService.ValidateReason(v));

            string status = PromptStatus();

            // This is a review step before saving, showing the entered information in a nice box format. The user can confirm or cancel before it gets saved to the file.
            Console.WriteLine();
            Console.WriteLine("  ┌─ Review ──────────────────────────────────────────────────┐");
            Console.WriteLine($"  │  Patient    : {patientName}");
            Console.WriteLine($"  │  Doctor     : {doctorName}");
            Console.WriteLine($"  │  Date/Time  : {apptDate:yyyy-MM-dd HH:mm}");
            Console.WriteLine($"  │  Reason     : {reason}");
            Console.WriteLine($"  │  Status     : {status}");
            Console.WriteLine("  └───────────────────────────────────────────────────────────┘");

            if (!Confirm("Save this appointment?")) { PrintInfo("Cancelled."); return; }

            var appt = new ClinicAppointment
            {
                PatientName = patientName.Trim(),
                DoctorName = doctorName.Trim(),
                AppointmentDate = apptDate,
                Reason = reason.Trim(),
                Status = status
            };

            var saved = _repo.Add(appt);
            PrintSuccess($"Appointment added successfully! ID: {saved.RecordId}  Checksum: {saved.Checksum}");
        }

        // ======================
        //  2 – VIEW RECORDS
        // ======================
        private void HandleViewRecords()
        {
            PrintSectionHeader("VIEW ALL ACTIVE APPOINTMENTS");
            _logger.Log(AuditAction.Read, "User viewed all active records.");

            var records = _repo.GetActive();

            if (records.Count == 0)
            {
                PrintInfo("No active appointments found.");
                return;
            }

            PrintRecordTable(records);
            PrintInfo($"Total: {records.Count} active appointment(s).");
        }

        // =========================
        //  3 – SEARCH / FILTER
        // =========================
        private void HandleSearchRecords()
        {
            PrintSectionHeader("SEARCH APPOINTMENTS");
            Console.WriteLine("  Search by:");
            Console.WriteLine("  [1] Patient Name");
            Console.WriteLine("  [2] Doctor Name");
            Console.WriteLine("  [3] Status");
            Console.WriteLine("  [4] Date Range");
            Console.WriteLine("  [0] Back");

            string choice = Prompt("Select").Trim();
            List<ClinicAppointment> results = new();
            string detail = string.Empty;

            switch (choice)
            {
                case "1":
                    string pn = Prompt("Enter patient name (partial match)").Trim();
                    results = _repo.SearchByPatient(pn);
                    detail = $"PatientName contains '{pn}'";
                    break;

                case "2":
                    string dn = Prompt("Enter doctor name (partial match)").Trim();
                    results = _repo.SearchByDoctor(dn);
                    detail = $"DoctorName contains '{dn}'";
                    break;

                case "3":
                    string st = PromptStatus();
                    results = _repo.SearchByStatus(st);
                    detail = $"Status='{st}'";
                    break;

                case "4":
                    DateTime from = PromptDate("Start date (yyyy-MM-dd)");
                    DateTime to = PromptDate("End   date (yyyy-MM-dd)");
                    if (to < from) { PrintWarning("End date must be after start date."); return; }
                    results = _repo.SearchByDateRange(from, to.AddDays(1).AddSeconds(-1));
                    detail = $"DateRange {from:yyyy-MM-dd} to {to:yyyy-MM-dd}";
                    break;

                case "0": return;
                default: PrintWarning("Invalid choice."); return;
            }

            _logger.Log(AuditAction.Search, $"Search: {detail} → {results.Count} results.");

            if (results.Count == 0)
            {
                PrintInfo("No matching appointments found.");
                return;
            }

            PrintRecordTable(results);
            PrintInfo($"Found {results.Count} record(s).");
        }

        // =======================
        //  4 – UPDATE RECORD
        // =======================
        private void HandleUpdateRecord()
        {
            PrintSectionHeader("UPDATE APPOINTMENT");

            string id = Prompt("Enter Record ID to update").Trim().ToUpper();
            var appt = _repo.FindById(id);

            if (appt == null) { PrintWarning($"Record '{id}' not found."); return; }
            if (!appt.IsActive) { PrintWarning("That record is soft-deleted. Restore it first."); return; }

            Console.WriteLine();
            Console.WriteLine($"  Current record:");
            Console.WriteLine($"  {appt.ToDisplayString()}");
            Console.WriteLine();

            Console.WriteLine("  Which field(s) do you want to update?");
            Console.WriteLine("  [1] Patient Name");
            Console.WriteLine("  [2] Doctor Name");
            Console.WriteLine("  [3] Appointment Date");
            Console.WriteLine("  [4] Reason");
            Console.WriteLine("  [5] Status");
            Console.WriteLine("  [6] All fields");
            Console.WriteLine("  [0] Cancel");

            string choice = Prompt("Select").Trim();
            if (choice == "0") { PrintInfo("Update cancelled."); return; }

            switch (choice)
            {
                case "1":
                    appt.PatientName = PromptValidated("New Patient Name",
                        v => ValidationService.ValidateName(v, "Patient Name"),
                        appt.PatientName);
                    break;
                case "2":
                    appt.DoctorName = PromptValidated("New Doctor Name",
                        v => ValidationService.ValidateName(v, "Doctor Name"),
                        appt.DoctorName);
                    break;
                case "3":
                    appt.AppointmentDate = PromptValidatedDate(appt.AppointmentDate);
                    break;
                case "4":
                    appt.Reason = PromptValidated("New Reason",
                        v => ValidationService.ValidateReason(v),
                        appt.Reason);
                    break;
                case "5":
                    appt.Status = PromptStatus(appt.Status);
                    break;
                case "6":
                    appt.PatientName = PromptValidated("Patient Name", v => ValidationService.ValidateName(v, "Patient Name"), appt.PatientName);
                    appt.DoctorName = PromptValidated("Doctor Name", v => ValidationService.ValidateName(v, "Doctor Name"), appt.DoctorName);
                    appt.AppointmentDate = PromptValidatedDate(appt.AppointmentDate);
                    appt.Reason = PromptValidated("Reason", v => ValidationService.ValidateReason(v), appt.Reason);
                    appt.Status = PromptStatus(appt.Status);
                    break;
                default:
                    PrintWarning("Invalid choice."); return;
            }

            var errors = ValidationService.ValidateRecord(appt);
            if (errors.Count > 0)
            {
                foreach (var e in errors) PrintError(e);
                _logger.Log(AuditAction.Error, $"Update failed validation for {id}.");
                return;
            }

            if (!Confirm("Save changes?")) { PrintInfo("Update cancelled."); return; }

            _repo.Update(appt);
            PrintSuccess($"Record {id} updated. New checksum: {FileRepository.ComputeChecksum(appt)}");
        }

        // ======================
        //  5 – SOFT DELETE
        // ======================
        private void HandleSoftDelete()
        {
            PrintSectionHeader("DELETE APPOINTMENT (SOFT)");

            string id = Prompt("Enter Record ID to soft-delete").Trim().ToUpper();
            var appt = _repo.FindById(id);

            if (appt == null) { PrintWarning($"Record '{id}' not found."); return; }
            if (!appt.IsActive) { PrintWarning("Record is already inactive."); return; }

            Console.WriteLine($"\n  Record: {appt.ToDisplayString()}");

            if (!Confirm($"Soft-delete record {id}? (Can be restored later)"))
            { PrintInfo("Cancelled."); return; }

            _repo.SoftDelete(id);
            PrintSuccess($"Record {id} has been soft-deleted (marked inactive).");
        }

        // ===================
        //  6 – REPORTS
        // ===================
        private void HandleReports()
        {
            PrintSectionHeader("GENERATE REPORT");
            Console.WriteLine("  [1] Summary Report  (counts, upcoming, no-shows)");
            Console.WriteLine("  [2] Doctor Workload Report");
            Console.WriteLine("  [0] Back");

            string choice = Prompt("Select").Trim();
            var all = _repo.GetAll();

            string? path = null;
            switch (choice)
            {
                case "1": path = _reporter.GenerateSummaryReport(all); break;
                case "2": path = _reporter.GenerateDoctorWorkloadReport(all); break;
                case "0": return;
                default: PrintWarning("Invalid choice."); return;
            }

            // This displays the generated report content in the console after saving it to a file, so the user can see it immediately without having to open the file separately.
            Console.WriteLine();
            Console.WriteLine(File.ReadAllText(path));
            PrintSuccess($"Report saved to: {path}");
        }

        // ===================
        //  7 – AUDIT LOG
        // ===================
        private void HandleAuditLog()
        {
            PrintSectionHeader("AUDIT LOG (LAST 30 ENTRIES)");
            _logger.Log(AuditAction.Read, "User viewed audit log.");

            var entries = _logger.GetRecentEntries(30);
            if (entries.Count == 0) { PrintInfo("Audit log is empty."); return; }

            foreach (var e in entries)
                Console.WriteLine("  " + e);
        }

        // ===============================================================
        //  8 – ADVANCED MENU (Hard Delete / Restore / View Deleted)
        // ===============================================================
        private void HandleAdvancedMenu()
        {
            PrintSectionHeader("ADVANCED OPTIONS");
            Console.WriteLine("  [1] Hard Delete (permanent removal)");
            Console.WriteLine("  [2] Restore Soft-Deleted Record");
            Console.WriteLine("  [3] View All Records (including deleted)");
            Console.WriteLine("  [0] Back");

            string choice = Prompt("Select").Trim();

            switch (choice)
            {
                case "1": HandleHardDelete(); break;
                case "2": HandleRestore(); break;
                case "3": HandleViewAll(); break;
                case "0": break;
                default: PrintWarning("Invalid choice."); break;
            }
        }

        private void HandleHardDelete()
        {
            PrintSectionHeader("HARD DELETE — PERMANENT");
            PrintWarning("WARNING: Hard delete cannot be undone!");

            string id = Prompt("Enter Record ID to permanently delete").Trim().ToUpper();
            var appt = _repo.FindById(id);

            if (appt == null) { PrintWarning($"Record '{id}' not found."); return; }

            Console.WriteLine($"\n  Record: {appt.ToDisplayString()}");

            if (!Confirm($"PERMANENTLY DELETE record {id}? This CANNOT be undone!"))
            { PrintInfo("Cancelled."); return; }

            // This is for double confirmation to prevent accidental hard deletes. The user must type the ID again to confirm.
            string verify = Prompt("Type the Record ID again to confirm");
            if (!verify.Trim().Equals(id, StringComparison.OrdinalIgnoreCase))
            { PrintWarning("ID does not match. Hard delete cancelled."); return; }

            _repo.HardDelete(id);
            PrintSuccess($"Record {id} has been permanently deleted.");
        }

        private void HandleRestore()
        {
            PrintSectionHeader("RESTORE SOFT-DELETED RECORD");

            // This shows the list of soft-deleted records so the user can choose which one to restore.
            var deleted = _repo.GetAll().Where(a => !a.IsActive).ToList();
            if (deleted.Count == 0) { PrintInfo("No soft-deleted records found."); return; }

            PrintRecordTable(deleted, showInactive: true);

            string id = Prompt("Enter Record ID to restore").Trim().ToUpper();
            if (!_repo.Restore(id))
            {
                PrintWarning($"Could not restore '{id}'. Either not found or already active.");
                return;
            }
            PrintSuccess($"Record {id} has been restored.");
        }

        private void HandleViewAll()
        {
            PrintSectionHeader("ALL RECORDS (INCLUDING DELETED)");
            _logger.Log(AuditAction.Read, "User viewed all records including soft-deleted.");

            var all = _repo.GetAll();
            if (all.Count == 0) { PrintInfo("No records found."); return; }

            PrintRecordTable(all, showInactive: true);
            int active = all.Count(a => a.IsActive);
            int deleted = all.Count - active;
            PrintInfo($"Total: {all.Count}  |  Active: {active}  |  Soft-deleted: {deleted}");
        }

        // The following are the display helpers.
        // I used patorjk website, typed the word clinic, and copied the ASCII art for the banner.
        // ASCII Font: Coder Mini
        private void PrintBanner()
        {
            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine();
            Console.WriteLine("              ▄▄▄▄▄▄▄ ▄▄▄      ▄▄▄▄▄ ▄▄▄    ▄▄▄ ▄▄▄▄▄  ▄▄▄▄▄▄▄   ");
            Console.WriteLine("             ███▀▀▀▀▀ ███       ███  ████▄  ███  ███  ███▀▀▀▀▀   ");
            Console.WriteLine("             ███      ███       ███  ███▀██▄███  ███  ███        ");
            Console.WriteLine("             ███      ███       ███  ███  ▀████  ███  ███        ");
            Console.WriteLine("             ▀███████ ████████ ▄███▄ ███    ███ ▄███▄ ▀███████   ");
            Console.WriteLine();
            Console.WriteLine("                     APPOINTMENT MANAGEMENT SYSTEM               ");
            Console.WriteLine();
            Console.WriteLine("-----------------------------------------------------------------------------");
            Console.ResetColor();
            Console.WriteLine();
        }

        private void PrintMainMenu()
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("MAIN MENU");
            Console.ResetColor();
            Console.WriteLine("1 - Add Appointment");
            Console.WriteLine("2 - View All Active Appointments");
            Console.WriteLine("3 - Search / Filter Appointments");
            Console.WriteLine("4 - Update Appointment");
            Console.WriteLine("5 - Delete Appointment (Soft Delete)");
            Console.WriteLine("6 - Generate Report");
            Console.WriteLine("7 - View Audit Log");
            Console.WriteLine("8 - Advanced Options (Hard Delete / Restore)");
            Console.WriteLine("0 - Exit");
            Console.WriteLine();
        }

        private void PrintSectionHeader(string title)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"--- {title} ---");
            Console.ResetColor();
        }

        private void PrintRecordTable(List<ClinicAppointment> records, bool showInactive = false)
        {
            Console.WriteLine();
            Console.WriteLine("  ID                     Patient               Doctor              Date/Time         Status     Active  Reason");
            Console.WriteLine("  -------------------------------------------------------------------------------------------------------------");

            foreach (var a in records.OrderBy(x => x.AppointmentDate))
            {
                if (!showInactive && !a.IsActive) continue;

                ConsoleColor col = ConsoleColor.Gray;
                if (a.Status == AppointmentStatus.Completed) col = ConsoleColor.Green;
                else if (a.Status == AppointmentStatus.Cancelled) col = ConsoleColor.DarkRed;
                else if (a.Status == AppointmentStatus.NoShow) col = ConsoleColor.DarkYellow;
                if (!a.IsActive) col = ConsoleColor.DarkGray;

                Console.ForegroundColor = col;

                string id = (a.RecordId ?? "").PadRight(22);
                string patient = (a.PatientName ?? "").PadRight(22);
                string doctor = (a.DoctorName ?? "").PadRight(20);
                string date = a.AppointmentDate.ToString("yyyy-MM-dd HH:mm").PadRight(18);
                string status = a.Status.ToString().PadRight(11);
                string active = (a.IsActive ? "Yes" : "No").PadRight(6);
                string reason = Truncate(a.Reason ?? string.Empty, 28);

                Console.WriteLine("  " + id + patient + doctor + date + status + active + "  " + reason);
                Console.ResetColor();
            }
            Console.WriteLine();
        }

        // This is the input helper that prompts the user for input with an optional current value. If the user presses Enter without typing anything, it returns the current value (if provided) or an empty string.
        private string Prompt(string label, string? currentValue = null)
        {
            string suffix = currentValue != null ? $" [{currentValue}]" : "";
            Console.Write($"  {label}{suffix}: ");
            string? input = Console.ReadLine();
            if (currentValue != null && string.IsNullOrWhiteSpace(input))
                return currentValue;
            return input ?? string.Empty;
        }

        // This is a more advanced input helper that takes a validator function. It keeps prompting the user until they enter a valid input according to the validator. 
        private string PromptValidated(string label,
            Func<string, (bool ok, string error)> validator,
            string? currentValue = null)
        {
            while (true)
            {
                string input = Prompt(label, currentValue);
                if (currentValue != null && string.IsNullOrWhiteSpace(input))
                    input = currentValue;

                var (ok, err) = validator(input);
                if (ok) return input.Trim();
                PrintError(err);
            }
        }

        // This is a specialized input helper for prompting a date and time. It uses the ValidationService to validate the input and keeps prompting until a valid date is entered.
        private DateTime PromptValidatedDate(DateTime? current = null)
        {
            string hint = current.HasValue ? current.Value.ToString("yyyy-MM-dd HH:mm") : null!;

            while (true)
            {
                string input = Prompt("Appointment Date (yyyy-MM-dd HH:mm)", hint);
                if (current.HasValue && string.IsNullOrWhiteSpace(input))
                    return current.Value;

                var (ok, err, dt) = ValidationService.ValidateAppointmentDate(input);
                if (ok) return dt;
                PrintError(err);
            }
        }

        // This is a simpler version of the date prompt that only accepts a date without time. It's used in the search by date range function.
        private DateTime PromptDate(string label)
        {
            while (true)
            {
                string input = Prompt(label);
                if (DateTime.TryParse(input, out DateTime dt)) return dt;
                PrintError("Invalid date format. Use yyyy-MM-dd.");
            }
        }

        // This is a specialized input helper for prompting the appointment status. It shows the available options and validates the input against those options.
        private string PromptStatus(string? current = null)
        {
            string options = string.Join(", ", AppointmentStatus.All);
            Console.WriteLine($"  Status options: {options}");
            string defaultVal = current ?? AppointmentStatus.Scheduled;
            Console.WriteLine($"  Press Enter to accept the default: '{defaultVal}', or type one of the options above.");

            while (true)
            {
                string input = Prompt($"Status", defaultVal);

                if (string.IsNullOrWhiteSpace(input) && current != null) return current;

                var (ok, err) = ValidationService.ValidateStatus(input);
                if (ok) return input.Trim();
                PrintError(err);
            }
        }

        // This is a simple confirmation helper that asks the user a yes/no question and returns true for yes and false for no. It accepts 'y' or 'n' (case-insensitive) as valid inputs. 
        private bool Confirm(string question)
        {
            Console.Write($"\n  {question} (y/n): ");
            string? ans = Console.ReadLine();
            return ans?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;
        }

        /*
            COLOR CODED OUTPUT:
            1. Green - Success
            2. Red - Error
            3. Yellow - Warning
            4. Cyan - For printing informations
        */
        private void PrintSuccess(string msg) { Console.ForegroundColor = ConsoleColor.Green; Console.WriteLine($"\n  ✔ {msg}"); Console.ResetColor(); }
        private void PrintError(string msg) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine($"\n  ✘ {msg}"); Console.ResetColor(); }
        private void PrintWarning(string msg) { Console.ForegroundColor = ConsoleColor.Yellow; Console.WriteLine($"\n  ⚠ {msg}"); Console.ResetColor(); }
        private void PrintInfo(string msg) { Console.ForegroundColor = ConsoleColor.Cyan; Console.WriteLine($"\n  ℹ {msg}"); Console.ResetColor(); }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (max <= 0) return string.Empty;
            if (s.Length <= max) return s;

            int take = Math.Max(0, max - 3);
            return s.Substring(0, take) + "...";
        }
    }
}