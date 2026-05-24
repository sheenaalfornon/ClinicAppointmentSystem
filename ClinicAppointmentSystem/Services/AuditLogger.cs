// This file handles logging of system actions and errors into an audit log file.

namespace ClinicAppointmentSystem.Services
{
    public enum AuditAction
    {
        Startup,
        Add,
        Read,
        Search,
        Update,
        SoftDelete,
        HardDelete,
        Restore,
        Report,
        Error,
        Shutdown
    }

    public class AuditLogger
    {
        private readonly string _logPath;
        private readonly object _lock = new object();

        public AuditLogger(string logPath)
        {
            _logPath = logPath;
        }

        // ── Public API ────────────────────────────────────────────────────────

        // Logs any action with optional detail text.
        public void Log(AuditAction action, string detail = "", string recordId = "")
        {
            string entry = BuildEntry(action, detail, recordId);
            WriteEntry(entry);
        }

        // Convenience: log an error with optional exception.
        public void LogError(string message, Exception? ex = null)
        {
            string detail = ex == null ? message : $"{message} | Exception: {ex.GetType().Name}: {ex.Message}";
            Log(AuditAction.Error, detail);
        }

        // Returns last N lines of the audit log for display.
        public List<string> GetRecentEntries(int count = 50)
        {
            try
            {
                if (!File.Exists(_logPath)) return new List<string>();
                var lines = File.ReadAllLines(_logPath);
                return lines.Skip(Math.Max(0, lines.Length - count)).ToList();
            }
            catch
            {
                return new List<string> { "[Unable to read audit log]" };
            }
        }

        // The next block of methods are private helpers for formatting and writing log entries.

        private string BuildEntry(AuditAction action, string detail, string recordId)
        {
            string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string id = string.IsNullOrWhiteSpace(recordId) ? "-" : recordId;
            string det = string.IsNullOrWhiteSpace(detail) ? "-" : detail;

            return $"{ts} | {action,-11} | RecordId={id,-14} | {det}";
        }

        private void WriteEntry(string entry)
        {
            lock (_lock)
            {
                try
                {
                    File.AppendAllText(_logPath, entry + Environment.NewLine);
                }
                catch
                {
                    // This is so audit logging should never throw exceptions that could crash the app. If we can't write to the log, we just silently ignore it.
                    Console.Error.WriteLine($"[AUDIT-FAIL] Could not write to log: {entry}");
                }
            }
        }
    }
}