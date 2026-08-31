using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DeepBridgeWindowsApp.Dicom;
using FellowOakDicom;

namespace DeepBridgeWindowsApp
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            AllocConsole();

            Console.WriteLine("Initialisation de l'application DeepBridge...");

            new DicomSetupBuilder()
                .RegisterServices(services => services.AddFellowOakDicom())
                .Build();
            
            DisplayMemoryInfo();

            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            
            Application.ApplicationExit += (sender, e) => {
                Console.WriteLine("Nettoyage des ressources GPU...");
                DicomImageProcessor.Cleanup();
            };
            
            Application.Run(new MainForm());
        }
        
        private static void DisplayMemoryInfo()
        {
            Console.WriteLine("Informations mémoire système:");
            Console.WriteLine($"Mémoire totale RAM: {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024 * 1024.0):F2}GB");
            Console.WriteLine($"Mémoire maximum .NET: {GC.MaxGeneration + 1} générations");
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool AllocConsole();
    }
}
