using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EvilDICOM.Core.Helpers;
using EvilDICOM.Core.Interfaces;
using EvilDICOM.Core;
using System.IO;
using System.Xml.Linq;
using DeepBridgeWindowsApp.Dicom;
using System.Diagnostics;

namespace DeepBridgeWindowsApp.DICOM
{
    public class DicomReader : IDisposable
    {
        private readonly string directoryPath;
        private readonly string[] selectedFiles;
        public string DirectoryPath => directoryPath;
        public DicomMetadata[] Slices { get; private set; }
        public DicomMetadata GlobalView { get; private set; }
        
        private const int BATCH_LOAD_SIZE = 10;

        public DicomReader(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                throw new ArgumentException("Le dossier DICOM est obligatoire.", nameof(directoryPath));

            this.directoryPath = Path.GetFullPath(directoryPath);
        }

        public DicomReader(IEnumerable<string> filePaths, string sourceDirectory)
        {
            if (filePaths == null)
                throw new ArgumentNullException(nameof(filePaths));

            selectedFiles = filePaths
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(Path.GetFullPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (selectedFiles.Length == 0)
                throw new FileNotFoundException("Aucun fichier DICOM valide n'a été fourni.");

            directoryPath = !string.IsNullOrWhiteSpace(sourceDirectory)
                ? Path.GetFullPath(sourceDirectory)
                : Path.GetDirectoryName(selectedFiles[0]) ?? string.Empty;
        }

        private string[] GetValidatedDicomFiles()
        {
            var dicomFiles = selectedFiles != null
                ? selectedFiles.Where(File.Exists).ToArray()
                : Directory.GetFiles(directoryPath, "*.dcm");

            if (dicomFiles.Length == 0)
                throw new FileNotFoundException("Aucun fichier DICOM exploitable n'a été trouvé.");

            return dicomFiles;
        }

        public void LoadGlobalView()
        {
            var dicomFiles = GetValidatedDicomFiles();
            var firstDicom = DICOMObject.Read(dicomFiles[0]);
            GlobalView = new DicomMetadata(firstDicom);
        }

        public void LoadAllFiles()
        {
            var stopwatch = Stopwatch.StartNew();
            
            var dicomFiles = GetValidatedDicomFiles();
            Console.WriteLine($"Found {dicomFiles.Length} DICOM files.");

            var firstDicom = DICOMObject.Read(dicomFiles[0]);
            GlobalView = new DicomMetadata(firstDicom);

            Console.WriteLine("Prétraitement des fichiers DICOM...");
            var fileInfo = new List<(string FilePath, double SliceLocation, int SourceIndex)>();
            
            for (int sourceIndex = 0; sourceIndex < dicomFiles.Length; sourceIndex++)
            {
                var file = dicomFiles[sourceIndex];
                var dcm = DICOMObject.Read(file);
                var sliceLocation = TryReadSliceLocation(dcm, out double location)
                    ? location
                    : double.NaN;
                fileInfo.Add((file, sliceLocation, sourceIndex));
            }
            
            var sortedFiles = fileInfo
                .OrderBy(f => double.IsNaN(f.SliceLocation) ? 1 : 0)
                .ThenBy(f => f.SliceLocation)
                .ThenBy(f => f.SourceIndex)
                .Select(f => f.FilePath)
                .ToArray();
            
            Slices = new DicomMetadata[sortedFiles.Length];
            
            for (int batchStart = 0; batchStart < sortedFiles.Length; batchStart += BATCH_LOAD_SIZE)
            {
                int batchSize = Math.Min(BATCH_LOAD_SIZE, sortedFiles.Length - batchStart);
                Console.WriteLine($"Chargement du lot {batchStart / BATCH_LOAD_SIZE + 1}/{(sortedFiles.Length + BATCH_LOAD_SIZE - 1) / BATCH_LOAD_SIZE}...");
                
                for (int i = 0; i < batchSize; i++)
                {
                    int currentIndex = batchStart + i;
                    var dicomObject = DICOMObject.Read(sortedFiles[currentIndex]);
                    Slices[currentIndex] = new DicomMetadata(dicomObject);
                }
                
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            
            stopwatch.Stop();
            Console.WriteLine($"Chargement terminé en {stopwatch.ElapsedMilliseconds/1000.0:F1} secondes");
            Console.WriteLine($"Consommation mémoire après chargement: {GC.GetTotalMemory(true) / (1024*1024)} MB");
        }

        private static bool TryReadSliceLocation(DICOMObject dicomObject, out double value)
        {
            object rawValue = dicomObject.FindFirst(TagHelper.SliceLocation)?.DData;
            if (rawValue is IConvertible convertible)
            {
                try
                {
                    value = convertible.ToDouble(System.Globalization.CultureInfo.InvariantCulture);
                    return true;
                }
                catch
                {
                }
            }

            value = 0;
            return false;
        }
        
        public void Dispose()
        {
            if (Slices != null)
            {
                foreach (var slice in Slices)
                {
                    slice?.Dispose();
                }
                Slices = null;
            }
            
            GlobalView?.Dispose();
            GlobalView = null;
            
            GC.Collect();
        }
    }
}
