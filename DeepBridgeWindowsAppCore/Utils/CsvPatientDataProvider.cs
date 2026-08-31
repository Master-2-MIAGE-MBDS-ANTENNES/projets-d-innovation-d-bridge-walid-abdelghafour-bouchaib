using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DeepBridgeWindowsApp.Dicom;

namespace DeepBridgeWindowsApp.Utils
{
    public class CsvPatientData
    {
        public string Code { get; set; }
        public int Age { get; set; }
        public string Sex { get; set; }
        public bool IsSymptomatic { get; set; }
        public bool HasAitOrStroke { get; set; }
        public string Comments { get; set; }
    }

    public static class CsvPatientDataProvider
    {
        private static readonly Dictionary<string, CsvPatientData> _patientDatabase = new Dictionary<string, CsvPatientData>(StringComparer.OrdinalIgnoreCase);
        private static bool _isLoaded = false;

        public static void Initialize(string csvPath = null)
        {
            if (_isLoaded) return;

            try
            {
                if (string.IsNullOrEmpty(csvPath))
                {
                    string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                    string relativePath = Path.Combine(baseDir, "..", "..", "..", "..", "resources", "BaseCarotideAnonymisée.csv");
                    if (File.Exists(relativePath))
                    {
                        csvPath = Path.GetFullPath(relativePath);
                    }
                    else
                    {
                        string altPath = @"c:\Users\User\OneDrive\Bureau\projet PFA c# cuda\resources\BaseCarotideAnonymisée.csv";
                        if (File.Exists(altPath)) csvPath = altPath;
                    }
                }

                if (!File.Exists(csvPath))
                {
                    Console.WriteLine($"[CsvPatientDataProvider] Fichier CSV introuvable: {csvPath}");
                    return;
                }

                var lines = File.ReadAllLines(csvPath);
                if (lines.Length <= 1) return;

                for (int i = 1; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var fields = ParseCsvLine(line);
                    if (fields.Count < 24) continue;

                    string code = fields[23].Trim('"', ' ');
                    if (string.IsNullOrEmpty(code)) continue;

                    int.TryParse(fields[5].Trim('"', ' '), out int age);
                    string sexRaw = fields[6].Trim('"', ' ');
                    string sex = (sexRaw == "1") ? "F" : "M";

                    string sPlusRaw = fields[7].Trim('"', ' ');
                    bool isSymptomatic = (sPlusRaw == "1");

                    string aitStrokeRaw = fields[15].Trim('"', ' ');
                    bool hasAitOrStroke = (aitStrokeRaw == "1");

                    string comments = fields[21].Trim('"', ' ');

                    var data = new CsvPatientData
                    {
                        Code = code,
                        Age = age > 0 ? age : 65,
                        Sex = sex,
                        IsSymptomatic = isSymptomatic,
                        HasAitOrStroke = hasAitOrStroke,
                        Comments = comments
                    };

                    _patientDatabase[code] = data;

                    string cleanCode = Regex.Replace(code, @"\.(cab|zip)$", "", RegexOptions.IgnoreCase);
                    _patientDatabase[cleanCode] = data;
                }

                _isLoaded = true;
                Console.WriteLine($"[CsvPatientDataProvider] Charge avec succes {_patientDatabase.Count} enregistrements patients.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CsvPatientDataProvider] Erreur chargement CSV: {ex.Message}");
            }
        }

        public static CsvPatientData LookupPatient(string folderPathOrCode)
        {
            if (!_isLoaded) Initialize();

            if (string.IsNullOrWhiteSpace(folderPathOrCode)) return null;

            string inputClean = folderPathOrCode.Trim();

            if (_patientDatabase.TryGetValue(inputClean, out var data)) return data;

            string leafFolder = Path.GetFileName(inputClean).Trim();
            if (!string.IsNullOrEmpty(leafFolder) && _patientDatabase.TryGetValue(leafFolder, out data)) return data;

            string parentDir = Path.GetDirectoryName(inputClean);
            if (!string.IsNullOrEmpty(parentDir))
            {
                string parentFolder = Path.GetFileName(parentDir).Trim();
                if (!string.IsNullOrEmpty(parentFolder) && _patientDatabase.TryGetValue(parentFolder, out data)) return data;
            }

            foreach (var kvp in _patientDatabase)
            {
                string csvCode = kvp.Key;
                if (string.IsNullOrEmpty(csvCode)) continue;

                if (inputClean.IndexOf(csvCode, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    csvCode.IndexOf(leafFolder, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    leafFolder.IndexOf(csvCode, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return kvp.Value;
                }
            }

            return null;
        }

        private static List<string> ParseCsvLine(string line)
        {
            var result = new List<string>();
            bool inQuotes = false;
            var current = new System.Text.StringBuilder();

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
            result.Add(current.ToString());
            return result;
        }
    }
}
