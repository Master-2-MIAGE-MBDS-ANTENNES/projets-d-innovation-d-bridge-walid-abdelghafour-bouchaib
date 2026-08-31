using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FellowOakDicom;

namespace DeepBridgeWindowsApp.Dicom
{
    public sealed class DicomFolderScanResult
    {
        internal DicomFolderScanResult(
            string rootPath,
            IReadOnlyList<DicomSeriesInfo> series,
            int ignoredFileCount)
        {
            RootPath = rootPath;
            Series = series;
            IgnoredFileCount = ignoredFileCount;
        }

        public string RootPath { get; }

        public IReadOnlyList<DicomSeriesInfo> Series { get; }

        public int IgnoredFileCount { get; }

        public int ImageFileCount => Series.Sum(item => item.FileCount);

        public int ScannedFileCount => ImageFileCount + IgnoredFileCount;
    }

    public sealed class DicomSeriesInfo
    {
        internal DicomSeriesInfo(
            string patientId,
            string patientName,
            string patientSex,
            string studyInstanceUid,
            string seriesInstanceUid,
            int? seriesNumber,
            string seriesDescription,
            string modality,
            int rows,
            int columns,
            IReadOnlyList<string> filePaths,
            IReadOnlyList<int?> instanceNumbers,
            IReadOnlyList<double?> sliceLocations)
        {
            PatientId = patientId;
            PatientName = patientName;
            PatientSex = patientSex;
            StudyInstanceUid = studyInstanceUid;
            SeriesInstanceUid = seriesInstanceUid;
            SeriesNumber = seriesNumber;
            SeriesDescription = seriesDescription;
            Modality = modality;
            Rows = rows;
            Columns = columns;
            FilePaths = filePaths;
            InstanceNumbers = instanceNumbers;
            SliceLocations = sliceLocations;
        }

        public string PatientId { get; }

        public string PatientName { get; }

        public string PatientSex { get; }

        public string StudyInstanceUid { get; }

        public string SeriesInstanceUid { get; }

        public int? SeriesNumber { get; }

        public string SeriesDescription { get; }

        public string Modality { get; }

        public int Rows { get; }

        public int Columns { get; }

        public IReadOnlyList<string> FilePaths { get; }

        public IReadOnlyList<int?> InstanceNumbers { get; }

        public IReadOnlyList<double?> SliceLocations { get; }

        public int FileCount => FilePaths.Count;
    }

    public sealed class FoDicomFolderScanner
    {
        public async Task<DicomFolderScanResult> ScanAsync(
            string folderPath,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
                throw new ArgumentException("Le chemin du dossier est obligatoire.", nameof(folderPath));

            string rootPath = Path.GetFullPath(folderPath);
            if (!Directory.Exists(rootPath))
                throw new DirectoryNotFoundException($"Le dossier DICOM est introuvable : {rootPath}");

            var groupedFiles = new Dictionary<string, List<ScannedImage>>(StringComparer.OrdinalIgnoreCase);
            int ignoredFileCount = 0;

            foreach (string filePath in EnumerateFilesRecursively(rootPath, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    DicomFile dicomFile = await DicomFile
                        .OpenAsync(filePath, FileReadOption.SkipLargeTags)
                        .ConfigureAwait(false);

                    cancellationToken.ThrowIfCancellationRequested();

                    DicomDataset dataset = dicomFile.Dataset;
                    int rows = GetInt32(dataset, DicomTag.Rows) ?? 0;
                    int columns = GetInt32(dataset, DicomTag.Columns) ?? 0;

                    if (rows <= 0 || columns <= 0)
                    {
                        ignoredFileCount++;
                        continue;
                    }

                    var image = new ScannedImage
                    {
                        FilePath = filePath,
                        PatientId = GetString(dataset, DicomTag.PatientID),
                        PatientName = GetString(dataset, DicomTag.PatientName),
                        PatientSex = GetString(dataset, DicomTag.PatientSex),
                        StudyInstanceUid = GetString(dataset, DicomTag.StudyInstanceUID),
                        SeriesInstanceUid = GetString(dataset, DicomTag.SeriesInstanceUID),
                        SeriesNumber = GetInt32(dataset, DicomTag.SeriesNumber),
                        SeriesDescription = GetString(dataset, DicomTag.SeriesDescription),
                        Modality = GetString(dataset, DicomTag.Modality),
                        Rows = rows,
                        Columns = columns,
                        InstanceNumber = GetInt32(dataset, DicomTag.InstanceNumber),
                        SliceLocation = GetDouble(dataset, DicomTag.SliceLocation),
                    };

                    string groupKey = BuildGroupKey(image.SeriesInstanceUid, filePath);
                    if (!groupedFiles.TryGetValue(groupKey, out List<ScannedImage> seriesFiles))
                    {
                        seriesFiles = new List<ScannedImage>();
                        groupedFiles.Add(groupKey, seriesFiles);
                    }

                    seriesFiles.Add(image);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    ignoredFileCount++;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            var series = groupedFiles.Values
                .Select(BuildSeriesInfo)
                .OrderBy(item => item.PatientName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(item => item.StudyInstanceUid, StringComparer.Ordinal)
                .ThenBy(item => item.SeriesNumber ?? int.MaxValue)
                .ThenBy(item => item.SeriesDescription, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();

            return new DicomFolderScanResult(
                rootPath,
                Array.AsReadOnly(series),
                ignoredFileCount);
        }

        private static IEnumerable<string> EnumerateFilesRecursively(
            string rootPath,
            CancellationToken cancellationToken)
        {
            var directories = new Stack<string>();
            directories.Push(rootPath);

            while (directories.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string currentDirectory = directories.Pop();

                string[] files;
                try
                {
                    files = Directory.GetFiles(currentDirectory);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                }
                catch
                {
                    files = Array.Empty<string>();
                }

                foreach (string file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    yield return file;
                }

                string[] children;
                try
                {
                    children = Directory.GetDirectories(currentDirectory);
                    Array.Sort(children, StringComparer.OrdinalIgnoreCase);
                }
                catch
                {
                    children = Array.Empty<string>();
                }

                for (int index = children.Length - 1; index >= 0; index--)
                    directories.Push(children[index]);
            }
        }

        private static DicomSeriesInfo BuildSeriesInfo(List<ScannedImage> files)
        {
            ScannedImage[] orderedFiles = files
                .OrderBy(item => item.SliceLocation.HasValue ? 0 : 1)
                .ThenBy(item => item.SliceLocation ?? double.MaxValue)
                .ThenBy(item => item.InstanceNumber.HasValue ? 0 : 1)
                .ThenBy(item => item.InstanceNumber ?? int.MaxValue)
                .ThenBy(item => item.FilePath, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new DicomSeriesInfo(
                FirstText(orderedFiles, item => item.PatientId),
                FirstText(orderedFiles, item => item.PatientName),
                FirstText(orderedFiles, item => item.PatientSex),
                FirstText(orderedFiles, item => item.StudyInstanceUid),
                FirstText(orderedFiles, item => item.SeriesInstanceUid),
                orderedFiles.Select(item => item.SeriesNumber).FirstOrDefault(value => value.HasValue),
                FirstText(orderedFiles, item => item.SeriesDescription),
                FirstText(orderedFiles, item => item.Modality),
                orderedFiles.Select(item => item.Rows).FirstOrDefault(value => value > 0),
                orderedFiles.Select(item => item.Columns).FirstOrDefault(value => value > 0),
                Array.AsReadOnly(orderedFiles.Select(item => item.FilePath).ToArray()),
                Array.AsReadOnly(orderedFiles.Select(item => item.InstanceNumber).ToArray()),
                Array.AsReadOnly(orderedFiles.Select(item => item.SliceLocation).ToArray()));
        }

        private static string FirstText(
            IEnumerable<ScannedImage> files,
            Func<ScannedImage, string> selector)
        {
            return files.Select(selector).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))
                ?? string.Empty;
        }

        private static string BuildGroupKey(string seriesInstanceUid, string filePath)
        {
            if (!string.IsNullOrWhiteSpace(seriesInstanceUid))
                return $"uid:{seriesInstanceUid}";

            string directory = Path.GetDirectoryName(filePath) ?? string.Empty;
            return $"folder:{Path.GetFullPath(directory)}";
        }

        private static string GetString(DicomDataset dataset, DicomTag tag)
        {
            try
            {
                return dataset.TryGetString(tag, out string value)
                    ? (value ?? string.Empty).Trim()
                    : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static int? GetInt32(DicomDataset dataset, DicomTag tag)
        {
            try
            {
                return dataset.TryGetSingleValue(tag, out int value) ? value : null;
            }
            catch
            {
                return null;
            }
        }

        private static double? GetDouble(DicomDataset dataset, DicomTag tag)
        {
            try
            {
                return dataset.TryGetSingleValue(tag, out double value) ? value : null;
            }
            catch
            {
                return null;
            }
        }

        private sealed class ScannedImage
        {
            public string FilePath { get; set; } = string.Empty;
            public string PatientId { get; set; } = string.Empty;
            public string PatientName { get; set; } = string.Empty;
            public string PatientSex { get; set; } = string.Empty;
            public string StudyInstanceUid { get; set; } = string.Empty;
            public string SeriesInstanceUid { get; set; } = string.Empty;
            public int? SeriesNumber { get; set; }
            public string SeriesDescription { get; set; } = string.Empty;
            public string Modality { get; set; } = string.Empty;
            public int Rows { get; set; }
            public int Columns { get; set; }
            public int? InstanceNumber { get; set; }
            public double? SliceLocation { get; set; }
        }
    }
}
