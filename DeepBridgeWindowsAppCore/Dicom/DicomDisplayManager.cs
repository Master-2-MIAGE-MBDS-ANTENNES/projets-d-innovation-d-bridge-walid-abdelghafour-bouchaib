using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DeepBridgeWindowsApp.DICOM;

namespace DeepBridgeWindowsApp.Dicom
{
    public class DicomDisplayManager : IDisposable
    {
        public DicomMetadata[] slices;
        public DicomMetadata globalView { get; private set; }
        public string DirectoryPath { get; private set; }
        
        private int currentSliceIndex;
        public int windowWidth { get; private set; }
        public int windowCenter { get; private set; }
        
        private const int PRELOAD_WINDOW_SIZE = 5;
        
        private const int CLEANUP_INTERVAL = 30000;
        
        private Timer cleanupTimer;
        
        private readonly object loadLock = new object();
        
        private bool isDisposed = false;

        public void PauseCleanup()
        {
            cleanupTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            Console.WriteLine("Cleanup timer paused");
        }
        
        public void ResumeCleanup()
        {
            cleanupTimer?.Change(CLEANUP_INTERVAL, CLEANUP_INTERVAL);
            Console.WriteLine("Cleanup timer resumed");
        }

        public DicomDisplayManager(DicomReader reader)
        {
            Console.WriteLine($"Initialisation du gestionnaire d'affichage DICOM avec {reader.Slices?.Length ?? 0} tranches");
            
            DirectoryPath = reader?.DirectoryPath;
            globalView = reader.GlobalView;
            slices = reader.Slices ?? Array.Empty<DicomMetadata>();
            currentSliceIndex = 0;
            windowWidth = slices.Length > 0 ? slices[0].WindowWidth : 0;
            windowCenter = slices.Length > 0 ? slices[0].WindowCenter : 0;
            
            if (slices.Length > 0)
            {
                PreloadSlicesAroundIndex(0);
            }
            
            cleanupTimer = new Timer(PerformPeriodicCleanup, null, CLEANUP_INTERVAL, CLEANUP_INTERVAL);
            
            LogMemoryStats();
        }
        
        private void LogMemoryStats()
        {
            Console.WriteLine("Statistiques mémoire:");
            Console.WriteLine($"  Nombre total de tranches: {slices.Length}");
            Console.WriteLine($"  Mémoire gérée utilisée: {GC.GetTotalMemory(false) / (1024 * 1024)}MB");
        }
        
        private void PerformPeriodicCleanup(object state)
        {
            if (isDisposed) return;
            
            Console.WriteLine("Exécution du nettoyage mémoire périodique");
            
            UnloadDistantSlices();
            
            GC.Collect();
            
            LogMemoryStats();
        }
        
        private void UnloadDistantSlices()
        {
            int windowStart = Math.Max(0, currentSliceIndex - PRELOAD_WINDOW_SIZE * 2);
            int windowEnd = Math.Min(slices.Length - 1, currentSliceIndex + PRELOAD_WINDOW_SIZE * 2);
            
            int unloadedCount = 0;
            
            for (int i = 0; i < slices.Length; i++)
            {
                if (i < windowStart || i > windowEnd)
                {
                    slices[i].UnloadPixelData();
                    DicomImageProcessor.ReleaseSlice(slices[i]);
                    unloadedCount++;
                }
            }
            
            Console.WriteLine($"Déchargé {unloadedCount} tranches éloignées de la mémoire");
        }

        public DicomMetadata GetSlice(int sliceIndex)
        {
            if (sliceIndex < 0 || sliceIndex >= slices.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(sliceIndex));
            }
            
            return slices[sliceIndex];
        }

        public Bitmap GetCurrentSliceImage(int windowWidth = -1, int windowCenter = -1)
        {
            if (isDisposed) throw new ObjectDisposedException(nameof(DicomDisplayManager));
            
            if (slices.Length == 0 || currentSliceIndex < 0 || currentSliceIndex >= slices.Length)
            {
                return null;
            }
            
            return DicomImageProcessor.ConvertToBitmap(slices[currentSliceIndex], windowWidth, windowCenter);
        }

        public Bitmap GetSliceImage(int sliceIndex, int windowWidth = -1, int windowCenter = -1)
        {
            if (isDisposed) throw new ObjectDisposedException(nameof(DicomDisplayManager));
            
            if (slices.Length == 0 || sliceIndex < 0 || sliceIndex >= slices.Length)
            {
                return null;
            }
            
            return DicomImageProcessor.ConvertToBitmap(slices[sliceIndex], windowWidth, windowCenter);
        }

        public Bitmap GetGlobalViewImage()
        {
            if (isDisposed) throw new ObjectDisposedException(nameof(DicomDisplayManager));
            
            return DicomImageProcessor.ConvertToBitmap(globalView);
        }

        public void SetSliceIndex(int index)
        {
            if (isDisposed) return;
            
            if (index >= 0 && index < slices.Length)
            {
                lock (loadLock)
                {
                    if (Math.Abs(index - currentSliceIndex) > 2)
                    {
                        PreloadSlicesAroundIndex(index);
                    }
                    
                    currentSliceIndex = index;
                }
            }
        }
        
        private void PreloadSlicesAroundIndex(int centerIndex)
        {
            if (isDisposed) return;
            
            int startIndex = Math.Max(0, centerIndex - PRELOAD_WINDOW_SIZE / 2);
            int endIndex = Math.Min(slices.Length - 1, centerIndex + PRELOAD_WINDOW_SIZE / 2);
            int count = endIndex - startIndex + 1;
            
            Console.WriteLine($"Préchargement des tranches {startIndex} à {endIndex}");
            
            var slicesToPreload = new DicomMetadata[count];
            for (int i = 0; i < count; i++)
            {
                slicesToPreload[i] = slices[startIndex + i];
            }
            
            DicomImageProcessor.PreloadSlices(slicesToPreload);
        }

        public int GetCurrentSliceIndex() => currentSliceIndex;
        public int GetTotalSlices() => slices.Length;
        
        public void Dispose()
        {
            if (isDisposed) return;
            
            Console.WriteLine("Libération des ressources du gestionnaire d'affichage DICOM");
            
            isDisposed = true;
            
            cleanupTimer?.Dispose();
            cleanupTimer = null;
            
            if (slices != null)
            {
                foreach (var slice in slices)
                {
                    slice.Dispose();
                }
            }
            
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}
