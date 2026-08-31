using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EvilDICOM.Core.Helpers;
using EvilDICOM.Core;
using EvilDICOM.Network.DIMSE.IOD;
using System.Net.Mime;
using System.Runtime.CompilerServices;

namespace DeepBridgeWindowsApp.Dicom
{
    public class DicomMetadata : IDisposable
    {
        public string PatientID { get; set; }
        public string PatientName { get; set; }
        public string PatientSex { get; set; }
        public string Modality { get; set; }
        public int Series { get; set; }
        public string SeriesTime { get; set; }
        public string ContentTime { get; set; }
        
        public int Rows { get; set; }
        public int Columns { get; set; }
        public int WindowCenter { get; set; }
        public int WindowWidth { get; set; }
        public double SliceThickness { get; set; }
        public double SliceLocation { get; set; }
        public double PixelSpacing { get; set; }
        
        private List<byte> pixelData;
        private string pixelDataCachePath;
        private bool isPixelDataLoaded = false;
        
        public int BitsAllocated { get; set; }
        public int BitsStored { get; set; }
        public int HighBit { get; set; }
        public int PixelRepresentation { get; set; }
        public double RescaleIntercept { get; set; }
        public double RescaleSlope { get; set; }
        public int? PixelPaddingValue { get; set; }
        
        private static readonly string TempCacheDir = Path.Combine(
            Path.GetTempPath(), 
            "DeepBridgeCache",
            Guid.NewGuid().ToString());
            
        static DicomMetadata()
        {
            if (!Directory.Exists(TempCacheDir))
            {
                Directory.CreateDirectory(TempCacheDir);
            }
            
            AppDomain.CurrentDomain.ProcessExit += (s, e) => CleanupCache();
        }
        
        public DicomMetadata(DICOMObject dicomObject)
        {
            PatientID = dicomObject.FindFirst(TagHelper.PatientID)?.DData?.ToString();
            PatientName = dicomObject.FindFirst(TagHelper.PatientName)?.DData?.ToString();
            PatientSex = dicomObject.FindFirst(TagHelper.PatientSex)?.DData?.ToString();
            Modality = dicomObject.FindFirst(TagHelper.Modality)?.DData?.ToString();
            Series = Convert.ToInt32(dicomObject.FindFirst(TagHelper.SeriesNumber)?.DData ?? 0);
            SeriesTime = dicomObject.FindFirst(TagHelper.SeriesTime)?.DData?.ToString();
            ContentTime = dicomObject.FindFirst(TagHelper.ContentTime)?.DData?.ToString();
            Rows = Convert.ToInt32(dicomObject.FindFirst(TagHelper.Rows)?.DData ?? 0);
            Columns = Convert.ToInt32(dicomObject.FindFirst(TagHelper.Columns)?.DData ?? 0);
            WindowCenter = Convert.ToInt32(dicomObject.FindFirst(TagHelper.WindowCenter)?.DData ?? 0);
            WindowWidth = Convert.ToInt32(dicomObject.FindFirst(TagHelper.WindowWidth)?.DData ?? 0);
            SliceThickness = Convert.ToDouble(dicomObject.FindFirst(TagHelper.SliceThickness)?.DData ?? 0);
            SliceLocation = Convert.ToDouble(dicomObject.FindFirst(TagHelper.SliceLocation)?.DData ?? 0);
            
            var pixelSpacingTag = dicomObject.FindFirst(TagHelper.PixelSpacing);
            if (pixelSpacingTag?.DData != null)
            {
                try
                {
                    var parts = pixelSpacingTag.DData.ToString().Split('\\');
                    PixelSpacing = parts.Length > 0 ? double.Parse(parts[0]) : 1.0;
                }
                catch
                {
                    PixelSpacing = 1.0;
                }
            }
            else
            {
                PixelSpacing = 1.0;
            }
            
            BitsAllocated = Convert.ToInt32(dicomObject.FindFirst(TagHelper.BitsAllocated)?.DData ?? 16);
            BitsStored = Convert.ToInt32(dicomObject.FindFirst(TagHelper.BitsStored)?.DData ?? 12);
            HighBit = Convert.ToInt32(dicomObject.FindFirst(TagHelper.HighBit)?.DData ?? 11);
            PixelRepresentation = Convert.ToInt32(dicomObject.FindFirst(TagHelper.PixelRepresentation)?.DData ?? 0);
            RescaleIntercept = Convert.ToDouble(dicomObject.FindFirst(TagHelper.RescaleIntercept)?.DData ?? 0.0);
            RescaleSlope = Convert.ToDouble(dicomObject.FindFirst(TagHelper.RescaleSlope)?.DData ?? 1.0);
            PixelPaddingValue = dicomObject.FindFirst(TagHelper.PixelPaddingValue)?.DData != null
                ? Convert.ToInt32(dicomObject.FindFirst(TagHelper.PixelPaddingValue).DData)
                : null;
                
            pixelData = (List<byte>)dicomObject.FindFirst(TagHelper.PixelData).DData_;
            CachePixelData();
            
            UnloadPixelData();
        }

        public List<byte> PixelData 
        { 
            get 
            {
                if (!isPixelDataLoaded)
                {
                    LoadPixelData();
                }
                return pixelData;
            }
        }
        
        public void LoadPixelData()
        {
            if (isPixelDataLoaded) return;
            
            lock (this)
            {
                if (!isPixelDataLoaded && File.Exists(pixelDataCachePath))
                {
                    pixelData = new List<byte>(File.ReadAllBytes(pixelDataCachePath));
                    isPixelDataLoaded = true;
                    Console.WriteLine($"Loaded pixel data for slice {SliceLocation} from cache");
                }
            }
        }
        
        public void UnloadPixelData()
        {
            if (!isPixelDataLoaded) return;
            
            lock (this)
            {
                pixelData = null;
                isPixelDataLoaded = false;
                GC.Collect();
                Console.WriteLine($"Unloaded pixel data for slice {SliceLocation} from memory");
            }
        }
        
        private void CachePixelData()
        {
            string filename = $"{PatientID ?? "unknown"}_{Series}_{SliceLocation:F2}.bin";
            pixelDataCachePath = Path.Combine(TempCacheDir, filename);
            
            try
            {
                File.WriteAllBytes(pixelDataCachePath, pixelData.ToArray());
                Console.WriteLine($"Cached pixel data for slice {SliceLocation} to disk");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error caching pixel data: {ex.Message}");
                isPixelDataLoaded = true;
                return;
            }
        }
        
        public static void CleanupCache()
        {
            try
            {
                if (Directory.Exists(TempCacheDir))
                {
                    Directory.Delete(TempCacheDir, true);
                    Console.WriteLine("Cleaned up DICOM pixel data cache");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error cleaning up cache: {ex.Message}");
            }
        }

        public void PrintInfo()
        {
            Console.WriteLine($"Series: {Series}");
            Console.WriteLine($"Series Time: {SeriesTime}");
            Console.WriteLine($"Modality: {Modality}");
            Console.WriteLine($"Rows: {Rows}");
            Console.WriteLine($"Columns: {Columns}");
            Console.WriteLine($"Window Center: {WindowCenter}");
            Console.WriteLine($"Window Width: {WindowWidth}");
            Console.WriteLine($"Slice Thickness: {SliceThickness}");
            Console.WriteLine($"Slice Location: {SliceLocation}");
            Console.WriteLine($"Pixel Spacing: {PixelSpacing} x {PixelSpacing}");
            Console.WriteLine($"Pixel Data Loaded: {isPixelDataLoaded}");
        }
        
        public void Dispose()
        {
            UnloadPixelData();
        }
    }
}
