using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DeepBridgeWindowsApp.CUDA;

namespace DeepBridgeWindowsApp.Dicom
{
    public class DicomImageProcessor
    {
        private static readonly CudaBatchProcessor batchProcessor = new CudaBatchProcessor();
        
        private static readonly HashSet<string> activeSlices = new HashSet<string>();
        
        private static readonly Dictionary<string, WeakReference<Bitmap>> bitmapCache = 
            new Dictionary<string, WeakReference<Bitmap>>();
            
        private const int MAX_ACTIVE_SLICES = 10;
        
        private static readonly object cacheLock = new object();

        public static Bitmap ConvertToBitmap(DicomMetadata metadata, int windowWidth = -1, int windowCenter = -1)
        {
            try
            {
                if (windowWidth == -1) windowWidth = metadata.WindowWidth;
                if (windowCenter == -1) windowCenter = metadata.WindowCenter;

                string sliceId = GetSliceId(metadata);
                string cacheKey = $"{sliceId}_{windowWidth}_{windowCenter}";
                
                lock (cacheLock)
                {
                    if (bitmapCache.TryGetValue(cacheKey, out var weakRef) && 
                        weakRef.TryGetTarget(out var cachedBitmap))
                    {
                        try
                        {
                            var clone = (Bitmap)cachedBitmap.Clone();
                            Console.WriteLine($"Cache hit for slice {sliceId}");
                            return clone;
                        }
                        catch
                        {
                            bitmapCache.Remove(cacheKey);
                        }
                    }
                }
                
                bool needCleanup = false;
                lock (activeSlices)
                {
                    if (activeSlices.Count >= MAX_ACTIVE_SLICES)
                    {
                        needCleanup = true;
                    }
                    activeSlices.Add(sliceId);
                }
                
                if (needCleanup)
                {
                    CleanupInactiveResources();
                }

                metadata.LoadPixelData();
                
                var inputData = metadata.PixelData.ToArray();
                
                batchProcessor.LoadDicomSliceToGPU(sliceId, inputData);
                
                var outputData = batchProcessor.ProcessSlice(
                    sliceId,
                    inputData,
                    windowCenter,
                    windowWidth,
                    metadata.BitsStored,
                    metadata.PixelRepresentation,
                    metadata.BitsAllocated,
                    metadata.RescaleSlope,
                    metadata.RescaleIntercept);

                var bitmap = new Bitmap(metadata.Columns, metadata.Rows, PixelFormat.Format32bppArgb);
                var bitmapData = bitmap.LockBits(
                    new Rectangle(0, 0, metadata.Columns, metadata.Rows),
                    ImageLockMode.WriteOnly,
                    PixelFormat.Format32bppArgb);

                try
                {
                    Marshal.Copy(outputData, 0, bitmapData.Scan0, outputData.Length);
                }
                finally
                {
                    bitmap.UnlockBits(bitmapData);
                }
                
                metadata.UnloadPixelData();
                
                lock (cacheLock)
                {
                    bitmapCache[cacheKey] = new WeakReference<Bitmap>(bitmap);
                }

                return bitmap;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur lors de la conversion DICOM: {ex.Message}");
                throw;
            }
        }
        
        private static void CleanupInactiveResources()
        {
            Console.WriteLine("Nettoyage des ressources inactives...");
            
            lock (cacheLock)
            {
                var keysToRemove = new List<string>();
                foreach (var kvp in bitmapCache)
                {
                    if (!kvp.Value.TryGetTarget(out _))
                    {
                        keysToRemove.Add(kvp.Key);
                    }
                }
                
                foreach (var key in keysToRemove)
                {
                    bitmapCache.Remove(key);
                }
                
                Console.WriteLine($"Nettoyé {keysToRemove.Count} bitmaps du cache");
            }
            
            batchProcessor.CleanupUnusedBuffers(activeSlices);
            
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        
        public static void PreloadSlices(DicomMetadata[] slices)
        {
            if (slices == null || slices.Length == 0)
                return;
                
            int count = Math.Min(slices.Length, MAX_ACTIVE_SLICES);
            var slicesToLoad = new Dictionary<string, byte[]>();
            
            Console.WriteLine($"Préchargement de {count} tranches DICOM sur {slices.Length} disponibles");
            
            for (int i = 0; i < count; i++)
            {
                var metadata = slices[i];
                string sliceId = GetSliceId(metadata);
                
                metadata.LoadPixelData();
                
                slicesToLoad[sliceId] = metadata.PixelData.ToArray();
                
                lock (activeSlices)
                {
                    activeSlices.Add(sliceId);
                }
                
                metadata.UnloadPixelData();
            }
            
            batchProcessor.PreloadBatch(slicesToLoad);
            Console.WriteLine($"Terminé le préchargement de {count} tranches DICOM en VRAM");
        }
        
        public static void ReleaseSlice(DicomMetadata metadata)
        {
            string sliceId = GetSliceId(metadata);
            
            lock (activeSlices)
            {
                activeSlices.Remove(sliceId);
            }
        }
        
        private static string GetSliceId(DicomMetadata metadata)
        {
            return $"{metadata.PatientID}_{metadata.Series}_{metadata.SliceLocation}";
        }

        public static void Cleanup()
        {
            try
            {
                lock (cacheLock)
                {
                    foreach (var weakRef in bitmapCache.Values)
                    {
                        if (weakRef.TryGetTarget(out var bitmap))
                        {
                            bitmap.Dispose();
                        }
                    }
                    bitmapCache.Clear();
                }
                
                batchProcessor?.Dispose();
                DicomMetadata.CleanupCache();
                
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                
                Console.WriteLine("Nettoyage complet des ressources terminé");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erreur lors du nettoyage: {ex.Message}");
            }
        }
    }
}
