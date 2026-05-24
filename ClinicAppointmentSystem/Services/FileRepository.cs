// This file contains all persistence operations including load, save, ID generation, and checksum.

using System.Security.Cryptography;
using System.Text;
using ClinicAppointmentSystem.Models;

namespace ClinicAppointmentSystem.Services
{
    public class FileRepository
    {
        private readonly string _dataFile;
        private readonly string _backupFile;
        private readonly AuditLogger _logger;

        // Simple in-memory list used as a cache for records loaded from the data file.
        // This is cleared and repopulated by `LoadAll()` so it mirrors the storage file on disk.
        private List<ClinicAppointment> _cache = new();

        public FileRepository(string dataFile, AuditLogger logger)
        {
            _dataFile = dataFile;
            _backupFile = dataFile + ".bak";
            _logger = logger;
        }

        // The next block of code contains storage initializations.

        /// <summary>Creates the data file with a header if it does not exist.</summary>
        public void InitialiseStorage()
        {
            if (!File.Exists(_dataFile))
            {
                File.WriteAllText(_dataFile,
                    "# ClinicAppointmentSystem Data File" + Environment.NewLine +
                    "# Format: RecordId|PatientName|DoctorName|AppointmentDate|Reason|Status|CreatedAt|UpdatedAt|IsActive|Checksum" + Environment.NewLine);
                _logger.Log(AuditAction.Startup, "Data file created.");
            }
            else
            {
                _logger.Log(AuditAction.Startup, "Existing data file found.");
            }
        }

        /// <summary>Loads all records from disk into the cache.</summary>
        public List<ClinicAppointment> LoadAll()
        {
            _cache.Clear();
            int malformed = 0;

            try
            {
                foreach (string line in File.ReadAllLines(_dataFile))
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                        continue;

                    var appt = ClinicAppointment.Deserialize(line);
                    if (appt == null)
                    {
                        malformed++;
                        _logger.LogError($"Malformed record line skipped: {line[..Math.Min(60, line.Length)]}...");
                        continue;
                    }

                    if (appt.Checksum != ComputeChecksum(appt))
                    {
                        _logger.Log(AuditAction.Error,
                            $"Checksum mismatch for record {appt.RecordId} – data may have been externally modified.",
                            appt.RecordId);
                    }

                    _cache.Add(appt);
                }

                _logger.Log(AuditAction.Read,
                    $"Loaded {_cache.Count} records from disk. Malformed lines skipped: {malformed}.");
            }
            catch (FileNotFoundException)
            {
                _logger.LogError($"Data file not found: {_dataFile}. Re-initialising.");
                InitialiseStorage();
            }
            catch (IOException ex)
            {
                _logger.LogError("IO error while loading records.", ex);
                throw;
            }

            return new List<ClinicAppointment>(_cache);
        }

        // Returns all active records.
        public List<ClinicAppointment> GetActive()
            => LoadAll().Where(a => a.IsActive).ToList();

        // Returns ALL records (including soft-deleted).
        public List<ClinicAppointment> GetAll()
            => LoadAll();

        // Finds a single record by ID (active or not).
        public ClinicAppointment? FindById(string id)
            => LoadAll().FirstOrDefault(a => a.RecordId.Equals(id, StringComparison.OrdinalIgnoreCase));

        // Assigns RecordId, timestamps, and checksum automatically.
        public ClinicAppointment Add(ClinicAppointment appt)
        {
            var all = LoadAll();

            appt.RecordId = GenerateId(all);
            appt.CreatedAt = DateTime.Now;
            appt.UpdatedAt = DateTime.Now;
            appt.IsActive = true;
            appt.Checksum = ComputeChecksum(appt);

            all.Add(appt);
            PersistAll(all);

            _logger.Log(AuditAction.Add,
                $"Patient='{appt.PatientName}' Doctor='{appt.DoctorName}' Date={appt.AppointmentDate:yyyy-MM-dd HH:mm} Status={appt.Status}",
                appt.RecordId);

            return appt;
        }

        // Updates an existing appointment record.
        public bool Update(ClinicAppointment updated)
        {
            var all = LoadAll();
            int idx = all.FindIndex(a => a.RecordId == updated.RecordId);
            if (idx < 0) return false;

            updated.UpdatedAt = DateTime.Now;
            updated.Checksum = ComputeChecksum(updated);
            all[idx] = updated;

            PersistAll(all);
            _logger.Log(AuditAction.Update,
                $"Patient='{updated.PatientName}' Status={updated.Status}",
                updated.RecordId);

            return true;
        }

        // Soft-deletes a record (IsActive = false).
        public bool SoftDelete(string id)
        {
            var all = LoadAll();
            var appt = all.FirstOrDefault(a => a.RecordId == id);
            if (appt == null) return false;

            appt.IsActive = false;
            appt.UpdatedAt = DateTime.Now;
            appt.Checksum = ComputeChecksum(appt);

            PersistAll(all);
            _logger.Log(AuditAction.SoftDelete, $"Soft-deleted.", id);
            return true;
        }

        // Hard-deletes a record (physically removes the line).
        public bool HardDelete(string id)
        {
            var all = LoadAll();
            int before = all.Count;
            all.RemoveAll(a => a.RecordId == id);
            if (all.Count == before) return false;

            PersistAll(all);
            _logger.Log(AuditAction.HardDelete, $"Permanently deleted.", id);
            return true;
        }

        // Restores a soft-deleted record.
        public bool Restore(string id)
        {
            var all = LoadAll();
            var appt = all.FirstOrDefault(a => a.RecordId == id);
            if (appt == null || appt.IsActive) return false;

            appt.IsActive = true;
            appt.UpdatedAt = DateTime.Now;
            appt.Checksum = ComputeChecksum(appt);

            PersistAll(all);
            _logger.Log(AuditAction.Restore, "Record restored.", id);
            return true;
        }

        // The next block of code contains search functionalities.

        public List<ClinicAppointment> SearchByPatient(string name)
            => GetActive().Where(a => a.PatientName.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList();

        public List<ClinicAppointment> SearchByDoctor(string name)
            => GetActive().Where(a => a.DoctorName.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList();

        public List<ClinicAppointment> SearchByStatus(string status)
            => GetActive().Where(a => a.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();

        public List<ClinicAppointment> SearchByDateRange(DateTime from, DateTime to)
            => GetActive().Where(a => a.AppointmentDate >= from && a.AppointmentDate <= to).ToList();

        
        // The next block of code contains low-level persistence operations.

        private void PersistAll(List<ClinicAppointment> records)
        {
            string tmpFile = _dataFile + ".tmp";
            try
            {
                // To backup current file
                if (File.Exists(_dataFile))
                    File.Copy(_dataFile, _backupFile, overwrite: true);

                using var sw = new StreamWriter(tmpFile, append: false);
                sw.WriteLine("# ClinicAppointmentSystem Data File");
                sw.WriteLine("# Format: RecordId|PatientName|DoctorName|AppointmentDate|Reason|Status|CreatedAt|UpdatedAt|IsActive|Checksum");

                foreach (var r in records)
                    sw.WriteLine(r.Serialize());

                sw.Flush();
                sw.Close();

                File.Move(tmpFile, _dataFile, overwrite: true);
            }
            catch (IOException ex)
            {
                _logger.LogError("Failed to persist records.", ex);

                if (File.Exists(_backupFile))
                    File.Copy(_backupFile, _dataFile, overwrite: true);
                throw;
            }
            finally
            {
                if (File.Exists(tmpFile))
                    try { File.Delete(tmpFile); } catch { }
            }
        }

        // ── Checksum ──────────────────────────────────────────────────────────

        // Computes MD5 of the core fields (excludes Checksum itself).
        // Returns 8-character hex digest.
        public static string ComputeChecksum(ClinicAppointment a)
        {
            string raw = $"{a.RecordId}{a.PatientName}{a.DoctorName}" +
                         $"{a.AppointmentDate:o}{a.Reason}{a.Status}" +
                         $"{a.CreatedAt:o}{a.IsActive}";

            byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(raw));
            return Convert.ToHexString(hash)[..8];
        }

        // The next block of code contains ID generation logic.

        private static string GenerateId(List<ClinicAppointment> existing)
        {
            // Format: APPT-yyyyMMdd-NNNN 
            string prefix = $"APPT-{DateTime.Now:yyyyMMdd}-";
            int max = existing
                .Where(a => a.RecordId.StartsWith(prefix))
                .Select(a =>
                {
                    var parts = a.RecordId.Split('-');
                    return parts.Length == 3 && int.TryParse(parts[2], out int n) ? n : 0;
                })
                .DefaultIfEmpty(0)
                .Max();

            return $"{prefix}{(max + 1):D4}";
        }
    }
}