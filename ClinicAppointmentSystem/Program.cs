//  This file is the application entry point for Clinic Appointment Management System.

using ClinicAppointmentSystem.Controllers;

namespace ClinicAppointmentSystem
{
    internal class Program
    {
        static void Main(string[] args)
        {
            // This ensures that any unhandled exceptions are caught and logged in a user-friendly way, preventing the application from crashing without feedback.
            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n[FATAL] An unhandled exception occurred:");
                Console.WriteLine(e.ExceptionObject?.ToString());
                Console.ResetColor();
            };

            try
            {
                var controller = new MenuController();
                controller.Run();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\n[FATAL] Application failed to start: {ex.Message}");
                Console.ResetColor();
                Environment.Exit(1);
            }
        }
    }
}