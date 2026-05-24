# Clinic Appointment Management System

**Student:** Sheena Alfornon  
**Subject:** 09175 - APPSDEV
**System:** Clinic Appointments (Option 1)

---

## How to Run

### Requirements
- Install .NET 8 or higher: https://dotnet.microsoft.com/download

### Steps
1. Clone or download this repository
2. Open terminal inside the `ClinicAppointmentSystem` folder
3. Run this command: dotnet run

---

## Features
- Add, View, Search, Update, and Delete appointments
- Soft delete (recoverable) and Hard delete (permanent)
- Audit logging — every action is recorded with timestamp
- MD5 Checksum to detect file tampering
- Report generation (Summary and Doctor Workload)
- All data saved to files and persists after restart

---

## Menu Options
- [1] Add Appointment
- [2] View All Active Appointments
- [3] Search / Filter Appointments
- [4] Update Appointment
- [5] Delete Appointment (Soft)
- [6] Generate Report
- [7] View Audit Log
- [8] Advanced Options (Hard Delete / Restore)
- [0] Exit

---

## Project Structure
ClinicAppointmentSystem/
├── Program.cs
├── Controllers/
│   └── MenuController.cs
├── Models/
│   └── ClinicAppointment.cs
└── Services/
    ├── AuditLogger.cs
    ├── FileRepository.cs
    ├── ReportGenerator.cs
    └── ValidationService.cs

---

## Record Fields
| Field | Description |
|---|---|
| RecordId | Auto-generated (APPT-yyyyMMdd-NNNN) |
| PatientName | Name of the patient |
| DoctorName | Name of the doctor |
| AppointmentDate | Date and time of appointment |
| Reason | Reason for visit |
| Status | Scheduled / Completed / Cancelled / NoShow |
| CreatedAt | Date record was created |
| UpdatedAt | Date record was last updated |
| IsActive | False if soft-deleted |
| Checksum | MD5 hash to verify data integrity |
