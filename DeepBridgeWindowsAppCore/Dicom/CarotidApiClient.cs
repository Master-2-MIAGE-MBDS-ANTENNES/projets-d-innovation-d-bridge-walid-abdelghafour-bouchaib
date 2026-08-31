using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Globalization;

namespace DeepBridgeWindowsApp.Dicom
{
    public class CarotidApiClient : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;

        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };

        public CarotidApiClient(string baseUrl = "http://localhost:8000")
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(120)
            };
        }

        public async Task<HealthResponse> HealthCheckAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync($"{_baseUrl}/api/health");
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<HealthResponse>(json, _jsonOptions);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CarotidApiClient] Health check failed: {ex.Message}");
                return null;
            }
        }

        public async Task<AnalysisResponse> AnalyzeAsync(Bitmap image, float confidence = 0.25f)
        {
            using var content = CreateImageContent(image);
            var url = $"{_baseUrl}/api/analyze?confidence={confidence.ToString("F2", CultureInfo.InvariantCulture)}";
            var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<AnalysisResponse>(json, _jsonOptions);
        }

        public async Task<StenosisResponse> ComputeStenosisAsync(
            AnalysisResponse analysisResult,
            double pixelSpacingMm = 1.0)
        {
            var requestBody = new StenosisRequest
            {
                MaskBase64 = analysisResult.Segmentation?.MaskBase64 ?? "",
                Detections = analysisResult.Detections ?? new List<Detection>(),
                PixelSpacing = pixelSpacingMm,
                ImageWidth = analysisResult.ImageSizeInfo?.Width ?? 512,
                ImageHeight = analysisResult.ImageSizeInfo?.Height ?? 512,
            };

            var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_baseUrl}/api/stenosis", content);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<StenosisResponse>(responseJson, _jsonOptions);
        }

        public async Task<RecommendationResponse> GetRecommendationAsync(
            StenosisResponse stenosisResult,
            PatientContext patientContext)
        {
            var requestBody = new RecommendationRequest
            {
                Stenosis = stenosisResult,
                PatientContext = patientContext,
            };

            var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_baseUrl}/api/recommend", content);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<RecommendationResponse>(responseJson, _jsonOptions);
        }

        public static Bitmap DrawDetections(Bitmap originalImage, DetectionResponse detections)
        {
            if (detections?.Detections == null || detections.Detections.Count == 0)
                return (Bitmap)originalImage.Clone();

            var result = (Bitmap)originalImage.Clone();
            using var g = Graphics.FromImage(result);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            foreach (var det in detections.Detections)
            {
                Color boxColor = det.ClassName.Contains("gauche")
                    ? Color.FromArgb(200, 0, 200, 255)
                    : Color.FromArgb(200, 255, 100, 0);

                using var pen = new Pen(boxColor, 3f);
                using var brush = new SolidBrush(Color.FromArgb(40, boxColor));
                using var textBrush = new SolidBrush(Color.White);
                using var bgBrush = new SolidBrush(Color.FromArgb(180, boxColor));

                var bbox = det.Bbox;
                var rect = new RectangleF(
                    (float)bbox.X1, (float)bbox.Y1,
                    (float)(bbox.X2 - bbox.X1), (float)(bbox.Y2 - bbox.Y1)
                );

                g.FillRectangle(brush, rect);
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);

                string label = $"{det.ClassName} ({det.Confidence:P0})";
                using var font = new Font("Segoe UI", 10f, FontStyle.Bold);
                var textSize = g.MeasureString(label, font);

                var labelRect = new RectangleF(
                    rect.X, rect.Y - textSize.Height - 4,
                    textSize.Width + 8, textSize.Height + 4
                );
                g.FillRectangle(bgBrush, labelRect);
                g.DrawString(label, font, textBrush, labelRect.X + 4, labelRect.Y + 2);

                float cx = (float)det.Center.X;
                float cy = (float)det.Center.Y;
                g.FillEllipse(new SolidBrush(boxColor), cx - 4, cy - 4, 8, 8);
            }

            return result;
        }

        public static Bitmap DrawSegmentation(Bitmap originalImage, SegmentationResponse segmentation)
        {
            if (segmentation == null || string.IsNullOrEmpty(segmentation.MaskBase64))
                return (Bitmap)originalImage.Clone();

            var result = (Bitmap)originalImage.Clone();

            byte[] maskBytes = Convert.FromBase64String(segmentation.MaskBase64);
            using var maskStream = new MemoryStream(maskBytes);
            using var maskBitmap = new Bitmap(maskStream);
            using var resizedMask = new Bitmap(maskBitmap, result.Width, result.Height);

            using var g = Graphics.FromImage(result);

            for (int y = 0; y < result.Height; y++)
            {
                for (int x = 0; x < result.Width; x++)
                {
                    var maskPixel = resizedMask.GetPixel(x, y);
                    if (maskPixel.R > 127)
                    {
                        var originalPixel = result.GetPixel(x, y);
                        int r = Math.Min(255, originalPixel.R + 80);
                        int g2 = Math.Max(0, originalPixel.G - 20);
                        int b = Math.Max(0, originalPixel.B - 20);
                        result.SetPixel(x, y, Color.FromArgb(originalPixel.A, r, g2, b));
                    }
                }
            }

            return result;
        }

        public static Bitmap DrawAnalysis(Bitmap originalImage, AnalysisResponse analysis)
        {
            var result = (Bitmap)originalImage.Clone();

            if (analysis?.Segmentation != null)
            {
                var segResult = DrawSegmentation(result, analysis.Segmentation);
                result.Dispose();
                result = segResult;
            }

            if (analysis?.Detections != null && analysis.Detections.Count > 0)
            {
                var detResponse = new DetectionResponse
                {
                    Detections = analysis.Detections,
                    NumDetections = analysis.NumDetections
                };
                var detResult = DrawDetections(result, detResponse);
                result.Dispose();
                result = detResult;
            }

            return result;
        }

        private MultipartFormDataContent CreateImageContent(Bitmap image)
        {
            var content = new MultipartFormDataContent();
            var ms = new MemoryStream();
            image.Save(ms, ImageFormat.Png);
            ms.Position = 0;

            var imageContent = new StreamContent(ms);
            imageContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
            content.Add(imageContent, "file", "slice.png");

            return content;
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }

    public class BoundingBox
    {
        [JsonPropertyName("x1")] public double X1 { get; set; }
        [JsonPropertyName("x2")] public double X2 { get; set; }
        [JsonPropertyName("y1")] public double Y1 { get; set; }
        [JsonPropertyName("y2")] public double Y2 { get; set; }
    }

    public class Point2D
    {
        [JsonPropertyName("x")] public double X { get; set; }
        [JsonPropertyName("y")] public double Y { get; set; }
    }

    public class Detection
    {
        [JsonPropertyName("class_name")] public string ClassName { get; set; }
        [JsonPropertyName("class_id")] public int ClassId { get; set; }
        [JsonPropertyName("confidence")] public double Confidence { get; set; }
        [JsonPropertyName("bbox")] public BoundingBox Bbox { get; set; }
        [JsonPropertyName("center")] public Point2D Center { get; set; }
    }

    public class ImageSize
    {
        [JsonPropertyName("width")] public int Width { get; set; }
        [JsonPropertyName("height")] public int Height { get; set; }
    }

    public class DetectionResponse
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("detections")] public List<Detection> Detections { get; set; }
        [JsonPropertyName("num_detections")] public int NumDetections { get; set; }
        [JsonPropertyName("image_size")] public ImageSize ImageSizeInfo { get; set; }
        [JsonPropertyName("confidence_threshold_used")] public double ConfidenceThresholdUsed { get; set; }
        [JsonPropertyName("processing_time_ms")] public double ProcessingTimeMs { get; set; }
    }

    public class SegmentationResponse
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("mask_base64")] public string MaskBase64 { get; set; }
        [JsonPropertyName("mask_size")] public ImageSize MaskSize { get; set; }
        [JsonPropertyName("carotid_area_pixels")] public int CarotidAreaPixels { get; set; }
        [JsonPropertyName("carotid_area_percentage")] public double CarotidAreaPercentage { get; set; }
        [JsonPropertyName("processing_time_ms")] public double ProcessingTimeMs { get; set; }
    }

    public class AnalysisResponse
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("detections")] public List<Detection> Detections { get; set; }
        [JsonPropertyName("num_detections")] public int NumDetections { get; set; }
        [JsonPropertyName("segmentation")] public SegmentationResponse Segmentation { get; set; }
        [JsonPropertyName("image_size")] public ImageSize ImageSizeInfo { get; set; }
        [JsonPropertyName("total_processing_time_ms")] public double TotalProcessingTimeMs { get; set; }
    }

    public class ModelStatus
    {
        [JsonPropertyName("name")] public string Name { get; set; }
        [JsonPropertyName("loaded")] public bool Loaded { get; set; }
        [JsonPropertyName("path")] public string Path { get; set; }
        [JsonPropertyName("type")] public string Type { get; set; }
    }

    public class HealthResponse
    {
        [JsonPropertyName("status")] public string Status { get; set; }
        [JsonPropertyName("models")] public List<ModelStatus> Models { get; set; }
        [JsonPropertyName("gpu_available")] public bool GpuAvailable { get; set; }
        [JsonPropertyName("gpu_name")] public string GpuName { get; set; }
    }

    public class CarotidStenosis
    {
        [JsonPropertyName("side")] public string Side { get; set; }
        [JsonPropertyName("nascet_percent")] public double NascetPercent { get; set; }
        [JsonPropertyName("ecst_percent")] public double EcstPercent { get; set; }
        [JsonPropertyName("severity")] public string Severity { get; set; }
        [JsonPropertyName("residual_lumen_mm")] public double ResidualLumenMm { get; set; }
        [JsonPropertyName("reference_diameter_mm")] public double ReferenceDiameterMm { get; set; }
        [JsonPropertyName("bulb_diameter_mm")] public double BulbDiameterMm { get; set; }
        [JsonPropertyName("stenosed_area_pixels")] public int StenosedAreaPixels { get; set; }
        [JsonPropertyName("confidence")] public double Confidence { get; set; }
        [JsonPropertyName("notes")] public string Notes { get; set; }
    }

    public class StenosisRequest
    {
        [JsonPropertyName("mask_base64")] public string MaskBase64 { get; set; }
        [JsonPropertyName("detections")] public List<Detection> Detections { get; set; }
        [JsonPropertyName("pixel_spacing")] public double PixelSpacing { get; set; } = 1.0;
        [JsonPropertyName("image_width")] public int ImageWidth { get; set; } = 512;
        [JsonPropertyName("image_height")] public int ImageHeight { get; set; } = 512;
    }

    public class StenosisResponse
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("right_carotid")] public CarotidStenosis RightCarotid { get; set; }
        [JsonPropertyName("left_carotid")] public CarotidStenosis LeftCarotid { get; set; }
        [JsonPropertyName("combined_involvement_percent")] public double CombinedInvolvementPercent { get; set; }
        [JsonPropertyName("processing_time_ms")] public double ProcessingTimeMs { get; set; }
    }

    public class PatientContext
    {
        [JsonPropertyName("age")] public int Age { get; set; } = 65;
        [JsonPropertyName("sex")] public string Sex { get; set; } = "M";
        [JsonPropertyName("symptomatic")] public bool Symptomatic { get; set; }
        [JsonPropertyName("recent_tia")] public bool RecentTia { get; set; }
        [JsonPropertyName("recent_stroke")] public bool RecentStroke { get; set; }
        [JsonPropertyName("amaurosis_fugax")] public bool AmauorosisFugax { get; set; }
        [JsonPropertyName("hypertension")] public bool Hypertension { get; set; }
        [JsonPropertyName("diabetes")] public bool Diabetes { get; set; }
        [JsonPropertyName("smoking")] public bool Smoking { get; set; }
        [JsonPropertyName("dyslipidemia")] public bool Dyslipidemia { get; set; }
        [JsonPropertyName("coronary_disease")] public bool CoronaryDisease { get; set; }
        [JsonPropertyName("heart_failure")] public bool HeartFailure { get; set; }
        [JsonPropertyName("renal_insufficiency")] public bool RenalInsufficiency { get; set; }
        [JsonPropertyName("contralateral_occlusion")] public bool ContralateralOcclusion { get; set; }
        [JsonPropertyName("surgical_risk_score")] public int SurgicalRiskScore { get; set; }
        [JsonPropertyName("patient_id")] public string PatientId { get; set; } = "";
        [JsonPropertyName("patient_name")] public string PatientName { get; set; } = "";
    }

    public class RecommendationRequest
    {
        [JsonPropertyName("stenosis")] public StenosisResponse Stenosis { get; set; }
        [JsonPropertyName("patient_context")] public PatientContext PatientContext { get; set; }
    }

    public class RecommendationResponse
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("surgery_recommended")] public bool SurgeryRecommended { get; set; }
        [JsonPropertyName("recommendation_label")] public string RecommendationLabel { get; set; }
        [JsonPropertyName("urgency")] public string Urgency { get; set; }
        [JsonPropertyName("procedure")] public string Procedure { get; set; }
        [JsonPropertyName("success_rate_percent")] public double SuccessRatePercent { get; set; }
        [JsonPropertyName("complication_risk_percent")] public double ComplicationRiskPercent { get; set; }
        [JsonPropertyName("stroke_risk_medical_5y")] public double StrokeRiskMedical5y { get; set; }
        [JsonPropertyName("arguments_for")] public List<string> ArgumentsFor { get; set; }
        [JsonPropertyName("arguments_against")] public List<string> ArgumentsAgainst { get; set; }
        [JsonPropertyName("justification")] public string Justification { get; set; }
        [JsonPropertyName("right_stenosis_text")] public string RightStenosisText { get; set; }
        [JsonPropertyName("left_stenosis_text")] public string LeftStenosisText { get; set; }
        [JsonPropertyName("combined_involvement_percent")] public double CombinedInvolvementPercent { get; set; }
        [JsonPropertyName("guidelines_reference")] public string GuidelinesReference { get; set; }
        [JsonPropertyName("confidence_level")] public string ConfidenceLevel { get; set; }
        [JsonPropertyName("recommend_multidisciplinary")] public bool RecommendMultidisciplinary { get; set; }
    }
}
