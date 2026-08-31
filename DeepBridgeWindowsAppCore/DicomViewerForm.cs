using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using EvilDICOM.Core.Helpers;
using EvilDICOM.Core;
using DeepBridgeWindowsApp.DICOM;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Policy;
using DeepBridgeWindowsApp.Dicom;

namespace DeepBridgeWindowsApp
{
    public partial class DicomViewerForm : Form
    {
        private readonly DicomDisplayManager displayManager;
        private PictureBox mainPictureBox;
        private PictureBox globalViewPictureBox;
        private TrackBar sliceTrackBar;
        private TrackBar windowWidthTrackBar;
        private TrackBar windowCenterTrackBar;
        private Label sliceLabel;
        private Label windowCenterLabel;
        private Label windowWidthLabel;

        private readonly CarotidApiClient _apiClient;
        private Button analyzeButton;
        private Button reportButton;
        private Button toggleOverlayButton;
        private Label analysisStatusLabel;
        private AnalysisResponse _lastAnalysis;
        private StenosisResponse _lastStenosis;
        private bool _showOverlay = true;
        private bool _isAnalyzing = false;
        private Panel rangeIndicatorPanel;
        private int minCarotidSlice = -1;
        private int maxCarotidSlice = -1;

        public DicomViewerForm(DicomReader reader)
        {
            displayManager = new DicomDisplayManager(reader);
            _apiClient = new CarotidApiClient();
            InitializeComponents();
            CheckApiConnection();
        }

        private void InitializeComponents()
        {
            SuspendLayout();
            UiTheme.ConfigureForm(this);
            Size = new Size(1480, 860);
            MinimumSize = new Size(1120, 700);
            StartPosition = FormStartPosition.CenterParent;
            Text = "DeepBridge — Visualiseur DICOM";

            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 2,
                BackColor = UiTheme.AppBackground,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 278));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 322));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            DicomMetadata currentSlice = displayManager.GetSlice(displayManager.GetCurrentSliceIndex());
            var headerPanel = BuildViewerHeader(currentSlice);
            rootLayout.Controls.Add(headerPanel, 0, 0);
            rootLayout.SetColumnSpan(headerPanel, 3);

            rootLayout.Controls.Add(BuildPatientSidebar(currentSlice), 0, 1);
            rootLayout.Controls.Add(BuildImageWorkspace(), 1, 1);
            rootLayout.Controls.Add(BuildSettingsSidebar(), 2, 1);

            Controls.Add(rootLayout);
            UpdateDisplay();
            ResumeLayout(true);
        }

        private Panel BuildViewerHeader(DicomMetadata currentSlice)
        {
            var headerPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Navy,
                Padding = new Padding(24, 10, 24, 10),
                Margin = new Padding(0)
            };

            headerPanel.Controls.Add(new Label
            {
                Text = "Visualiseur DICOM",
                Font = UiTheme.Font(17f, FontStyle.Bold),
                ForeColor = UiTheme.TextOnDark,
                AutoSize = true,
                Location = new Point(24, 9)
            });
            headerPanel.Controls.Add(new Label
            {
                Text = "Navigation des coupes, rendu 3D et assistance à l'analyse carotidienne",
                Font = UiTheme.Font(9f),
                ForeColor = UiTheme.TextMutedOnDark,
                AutoSize = true,
                Location = new Point(26, 42)
            });

            var modalityBadge = new Label
            {
                Text = string.IsNullOrWhiteSpace(currentSlice.Modality) ? "DICOM" : currentSlice.Modality,
                Font = UiTheme.Font(9f, FontStyle.Bold),
                ForeColor = UiTheme.TextOnDark,
                BackColor = UiTheme.NavyRaised,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(92, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(0, 18)
            };
            headerPanel.Resize += (sender, e) =>
                modalityBadge.Left = headerPanel.ClientSize.Width - modalityBadge.Width - 24;
            UiTheme.AddRoundedBorder(modalityBadge, 8);
            headerPanel.Controls.Add(modalityBadge);
            return headerPanel;
        }

        private Panel BuildPatientSidebar(DicomMetadata currentSlice)
        {
            var infoPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Navy,
                Padding = new Padding(20, 18, 20, 18),
                Margin = new Padding(0)
            };
            var infoLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.Transparent
            };
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 228));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));

            var patientHeading = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            patientHeading.Controls.Add(new Label
            {
                Text = "DOSSIER PATIENT",
                Font = UiTheme.Font(8f, FontStyle.Bold),
                ForeColor = UiTheme.Accent,
                AutoSize = true,
                Location = new Point(0, 0)
            });
            patientHeading.Controls.Add(new Label
            {
                Text = "Informations de l'étude",
                Font = UiTheme.Font(11.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextOnDark,
                AutoSize = true,
                Location = new Point(0, 21)
            });

            var patientInfo = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 8, 0, 8)
            };
            patientInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            patientInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            AddInfoRow(patientInfo, "ID patient", currentSlice.PatientID);
            AddInfoRow(patientInfo, "Nom", currentSlice.PatientName);
            AddInfoRow(patientInfo, "Sexe", currentSlice.PatientSex);
            AddInfoRow(patientInfo, "Modalité", currentSlice.Modality);
            AddInfoRow(patientInfo, "Résolution", currentSlice.Rows + " × " + currentSlice.Columns);

            var actionPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            var renderButton = new Button
            {
                Text = "Ouvrir le rendu 3D",
                Size = new Size(218, 42),
                Margin = new Padding(0, 0, 20, 8)
            };
            UiTheme.StyleButton(renderButton, UiButtonStyle.Dark);
            renderButton.Click += Button_Click;

            analyzeButton = new Button
            {
                Text = "Analyser les carotides",
                Size = new Size(218, 42),
                Margin = new Padding(0, 0, 20, 8),
                Enabled = false
            };
            UiTheme.StyleButton(analyzeButton);
            analyzeButton.Click += AnalyzeButton_Click;

            reportButton = new Button
            {
                Text = "Rapport clinique",
                Size = new Size(218, 42),
                Margin = new Padding(0, 0, 20, 8),
                Enabled = false
            };
            UiTheme.StyleButton(reportButton, UiButtonStyle.Success);
            reportButton.Click += ReportButton_Click;

            toggleOverlayButton = new Button
            {
                Text = "Masquer la surcouche IA",
                Size = new Size(218, 42),
                Margin = new Padding(0, 0, 20, 0),
                Enabled = false
            };
            UiTheme.StyleButton(toggleOverlayButton, UiButtonStyle.Dark);
            toggleOverlayButton.Click += ToggleOverlay_Click;
            actionPanel.Controls.AddRange(new Control[]
            {
                renderButton, analyzeButton, reportButton, toggleOverlayButton
            });

            analysisStatusLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = UiTheme.TextMutedOnDark,
                Font = UiTheme.Font(8.25f),
                Text = "IA : vérification du service…",
                AutoEllipsis = true,
                Padding = new Padding(0, 8, 0, 0)
            };

            infoLayout.Controls.Add(patientHeading, 0, 0);
            infoLayout.Controls.Add(patientInfo, 0, 1);
            infoLayout.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent }, 0, 2);
            infoLayout.Controls.Add(actionPanel, 0, 3);
            infoLayout.Controls.Add(analysisStatusLabel, 0, 4);
            infoPanel.Controls.Add(infoLayout);
            return infoPanel;
        }

        private Control BuildImageWorkspace()
        {
            var contentPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = UiTheme.Canvas,
                Padding = new Padding(16, 16, 16, 14),
                Margin = new Padding(0)
            };
            contentPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            contentPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 106));

            var viewportPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                Margin = new Padding(0, 0, 0, 12)
            };
            UiTheme.AddRoundedBorder(viewportPanel, 10);
            mainPictureBox = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Black
            };
            viewportPanel.Controls.Add(mainPictureBox);

            var navigationPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = UiTheme.CanvasRaised,
                Padding = new Padding(14, 6, 14, 4),
                Margin = new Padding(0)
            };
            navigationPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            navigationPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            navigationPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            UiTheme.AddRoundedBorder(navigationPanel, 10);

            sliceLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = UiTheme.TextOnDark,
                Font = UiTheme.Font(9f, FontStyle.Bold)
            };
            rangeIndicatorPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.NavyRaised,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 5, 0, 5)
            };
            rangeIndicatorPanel.Paint += RangeIndicatorPanel_Paint;
            rangeIndicatorPanel.MouseClick += RangeIndicatorPanel_MouseClick;

            sliceTrackBar = new TrackBar
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = Math.Max(0, displayManager.GetTotalSlices() - 1),
                TickStyle = TickStyle.None,
                BackColor = UiTheme.CanvasRaised,
                Margin = new Padding(0)
            };
            sliceTrackBar.ValueChanged += TrackBar_ValueChanged;

            navigationPanel.Controls.Add(sliceLabel, 0, 0);
            navigationPanel.Controls.Add(rangeIndicatorPanel, 0, 1);
            navigationPanel.Controls.Add(sliceTrackBar, 0, 2);
            contentPanel.Controls.Add(viewportPanel, 0, 0);
            contentPanel.Controls.Add(navigationPanel, 0, 1);
            return contentPanel;
        }

        private Control BuildSettingsSidebar()
        {
            var settingsPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.AppBackground,
                Padding = new Padding(16),
                Margin = new Padding(0)
            };
            var settingsLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.Transparent
            };
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
            settingsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));

            settingsLayout.Controls.Add(new Label
            {
                Text = "Vue d'ensemble",
                Font = UiTheme.Font(12f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            var overviewCard = UiTheme.CreateCard(new Padding(8));
            overviewCard.Dock = DockStyle.Fill;
            overviewCard.Margin = new Padding(0, 0, 0, 14);
            var overviewViewport = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Canvas };
            globalViewPictureBox = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = UiTheme.Canvas,
                Image = displayManager.GetGlobalViewImage()
            };
            overviewViewport.Controls.Add(globalViewPictureBox);
            overviewCard.Controls.Add(overviewViewport);
            settingsLayout.Controls.Add(overviewCard, 0, 1);

            settingsLayout.Controls.Add(new Label
            {
                Text = "Réglages de fenêtre",
                Font = UiTheme.Font(12f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 2);

            int safeWindowWidth = Math.Max(1, Math.Min(4000, displayManager.windowWidth));
            int safeWindowCenter = Math.Max(-1000, Math.Min(2000, displayManager.windowCenter));

            var widthPanel = CreateWindowControl("Largeur", safeWindowWidth, 1, 4000, 500, out windowWidthLabel, out windowWidthTrackBar);
            windowWidthTrackBar.ValueChanged += TrackBar_ValueChanged;
            settingsLayout.Controls.Add(widthPanel, 0, 3);

            var centerPanel = CreateWindowControl("Niveau", safeWindowCenter, -1000, 2000, 250, out windowCenterLabel, out windowCenterTrackBar);
            windowCenterTrackBar.ValueChanged += TrackBar_ValueChanged;
            settingsLayout.Controls.Add(centerPanel, 0, 4);

            settingsPanel.Controls.Add(settingsLayout);
            return settingsPanel;
        }

        private TableLayoutPanel CreateWindowControl(
            string label,
            int value,
            int minimum,
            int maximum,
            int tickFrequency,
            out Label valueLabel,
            out TrackBar trackBar)
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1,
                BackColor = Color.Transparent
            };
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            valueLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = UiTheme.TextSecondary,
                Font = UiTheme.Font(9f, FontStyle.Bold),
                Text = $"{label} : {value}"
            };
            trackBar = new TrackBar
            {
                Dock = DockStyle.Fill,
                Minimum = minimum,
                Maximum = maximum,
                Value = value,
                TickFrequency = tickFrequency,
                TickStyle = TickStyle.None,
                BackColor = UiTheme.AppBackground
            };
            panel.Controls.Add(valueLabel, 0, 0);
            panel.Controls.Add(trackBar, 0, 1);
            return panel;
        }

        private void Button_Click(object sender, EventArgs e)
        {
            var btn = (Button)sender;
            btn.Enabled = false;
            btn.Text = "Rendu 3D ouvert";

            var renderForm = new RenderDicomForm(displayManager);
            renderForm.FormClosed += (s, args) =>
            {
                btn.Enabled = true;
                btn.Text = "Ouvrir le rendu 3D";
            };
            renderForm.Show();
        }

        private async void CheckApiConnection()
        {
            try
            {
                var health = await _apiClient.HealthCheckAsync();
                if (health != null && health.Status == "healthy")
                {
                    analyzeButton.Enabled = true;
                    string gpu = health.GpuAvailable ? $"GPU: {health.GpuName}" : "CPU";
                    analysisStatusLabel.Text = $"IA prête — {gpu}";
                    analysisStatusLabel.ForeColor = UiTheme.Accent;
                    
                    ScanCarotidRangeAsync();
                }
                else if (health != null)
                {
                    analyzeButton.Enabled = false;
                    analysisStatusLabel.Text = $"IA indisponible — état {health.Status}";
                    analysisStatusLabel.ForeColor = UiTheme.Warning;
                }
                else
                {
                    analysisStatusLabel.Text = "IA : service indisponible\nVérifiez que le serveur d'analyse est démarré.";
                    analysisStatusLabel.ForeColor = UiTheme.Danger;
                }
            }
            catch
            {
                analysisStatusLabel.Text = "IA : serveur non disponible";
                analysisStatusLabel.ForeColor = UiTheme.Danger;
            }
        }

        private async void ScanCarotidRangeAsync()
        {
            try
            {
                int totalSlices = displayManager.GetTotalSlices();
                if (totalSlices <= 0) return;
                
                int step = 20;
                int foundMin = int.MaxValue;
                int foundMax = -1;

                for (int i = 0; i < totalSlices; i += step)
                {
                    using (var bmp = displayManager.GetSliceImage(i, displayManager.windowWidth, displayManager.windowCenter))
                    {
                        if (bmp == null) continue;
                        var response = await _apiClient.AnalyzeAsync(bmp, 0.20f); 
                        if (response != null && response.Success && response.NumDetections == 2)
                        {
                            if (i < foundMin) foundMin = i;
                            if (i > foundMax) foundMax = i;
                        }
                    }
                }
                
                if (foundMax != -1)
                {
                    minCarotidSlice = Math.Max(0, foundMin - step);
                    maxCarotidSlice = Math.Min(totalSlices - 1, foundMax + step);
                    rangeIndicatorPanel.Invalidate(); 
                }
            }
            catch {  }
        }

        private void RangeIndicatorPanel_Paint(object sender, PaintEventArgs e)
        {
            if (minCarotidSlice == -1 || maxCarotidSlice == -1) return;
            
            int totalSlices = displayManager.GetTotalSlices();
            if (totalSlices <= 0) return;

            int padding = 12; 
            int drawableWidth = rangeIndicatorPanel.Width - 2 * padding;

            float startX = padding + ((float)minCarotidSlice / totalSlices) * drawableWidth;
            float endX = padding + ((float)maxCarotidSlice / totalSlices) * drawableWidth;
            float width = Math.Max(4, endX - startX);

            using (var brush = new SolidBrush(UiTheme.Accent))
            {
                e.Graphics.FillRectangle(brush, startX, 0, width, rangeIndicatorPanel.Height);
            }
        }
        
        private void RangeIndicatorPanel_MouseClick(object sender, MouseEventArgs e)
        {
            if (minCarotidSlice == -1 || maxCarotidSlice == -1) return;
            int padding = 12;
            int drawableWidth = rangeIndicatorPanel.Width - 2 * padding;
            float percent = (float)(e.X - padding) / drawableWidth;
            if (percent < 0) percent = 0;
            if (percent > 1) percent = 1;
            
            int slice = (int)(percent * displayManager.GetTotalSlices());
            sliceTrackBar.Value = Math.Max(sliceTrackBar.Minimum, Math.Min(sliceTrackBar.Maximum, slice));
        }

        private async void AnalyzeButton_Click(object sender, EventArgs e)
        {
            if (_isAnalyzing) return;
            _isAnalyzing = true;

            analyzeButton.Enabled = false;
            analyzeButton.Text = "Analyse en cours…";
            analysisStatusLabel.Text = "Envoi de l'image au serveur IA...";
            analysisStatusLabel.ForeColor = UiTheme.Warning;

            try
            {
                var currentImage = displayManager.GetCurrentSliceImage(
                    windowWidthTrackBar.Value, windowCenterTrackBar.Value);

                if (currentImage == null)
                {
                    MessageBox.Show("Impossible d'obtenir l'image courante.",
                        "Erreur", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _lastAnalysis = await _apiClient.AnalyzeAsync(currentImage);
                currentImage.Dispose();

                if (_lastAnalysis != null && _lastAnalysis.Success)
                {
                    _showOverlay = true;
                    toggleOverlayButton.Enabled = true;
                    toggleOverlayButton.Text = "Masquer la surcouche IA";
                    reportButton.Enabled = true;

                    string status = $"{_lastAnalysis.NumDetections} carotide(s) détectée(s)";
                    if (_lastAnalysis.Segmentation != null)
                    {
                        status += $" | Seg: {_lastAnalysis.Segmentation.CarotidAreaPercentage:F1}%";
                    }
                    status += $" | {_lastAnalysis.TotalProcessingTimeMs:F0}ms — Cliquez 'Rapport' pour la qualification";

                    analysisStatusLabel.Text = status;
                    analysisStatusLabel.ForeColor = UiTheme.Accent;

                    UpdateDisplay();
                }
                else
                {
                    analysisStatusLabel.Text = "Erreur lors de l'analyse";
                    analysisStatusLabel.ForeColor = UiTheme.Danger;
                }
            }
            catch (Exception ex)
            {
                analysisStatusLabel.Text = $"Erreur — {ex.Message}";
                analysisStatusLabel.ForeColor = UiTheme.Danger;
                Console.WriteLine($"Analyse error: {ex}");
            }
            finally
            {
                _isAnalyzing = false;
                analyzeButton.Enabled = true;
                analyzeButton.Text = "Analyser les carotides";
            }
        }

        private async void ReportButton_Click(object sender, EventArgs e)
        {
            if (_lastAnalysis == null || !_lastAnalysis.Success)
            {
                MessageBox.Show(
                    "Veuillez d'abord lancer l'analyse des carotides.",
                    "Analyse requise", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var contextForm = new PatientContextForm(
                displayManager.GetSlice(displayManager.GetCurrentSliceIndex()),
                displayManager.DirectoryPath);
            if (contextForm.ShowDialog() != DialogResult.OK)
                return;

            PatientContext patientContext = contextForm.PatientContext;

            reportButton.Enabled = false;
            reportButton.Text = "Calcul du rapport…";
            analysisStatusLabel.Text = "Calcul NASCET/ECST...";
            analysisStatusLabel.ForeColor = UiTheme.Warning;

            try
            {
                var currentSlice = displayManager.GetSlice(displayManager.GetCurrentSliceIndex());
                double pixelSpacing = currentSlice?.PixelSpacing ?? 1.0;

                _lastStenosis = await _apiClient.ComputeStenosisAsync(_lastAnalysis, pixelSpacing);

                if (_lastStenosis == null || !_lastStenosis.Success)
                {
                    analysisStatusLabel.Text = "Échec du calcul de sténose";
                    analysisStatusLabel.ForeColor = UiTheme.Danger;
                    return;
                }

                analysisStatusLabel.Text = "Génération de la recommandation...";

                var recommendation = await _apiClient.GetRecommendationAsync(_lastStenosis, patientContext);

                if (recommendation == null || !recommendation.Success)
                {
                    analysisStatusLabel.Text = "Échec de la recommandation";
                    analysisStatusLabel.ForeColor = UiTheme.Danger;
                    return;
                }

                analysisStatusLabel.Text = $"Rapport généré — Sténose combinée : {_lastStenosis.CombinedInvolvementPercent:F0}%";
                analysisStatusLabel.ForeColor = UiTheme.Accent;

                var reportForm = new ClinicalReportForm(
                    _lastStenosis,
                    recommendation,
                    patientContext.PatientId,
                    patientContext.PatientName,
                    currentSlice?.PatientSex ?? ""
                );
                reportForm.Show();
            }
            catch (Exception ex)
            {
                analysisStatusLabel.Text = $"Erreur — {ex.Message}";
                analysisStatusLabel.ForeColor = UiTheme.Danger;
                Console.WriteLine($"Report error: {ex}");
            }
            finally
            {
                reportButton.Enabled = true;
                reportButton.Text = "Rapport clinique";
            }
        }

        private void ToggleOverlay_Click(object sender, EventArgs e)
        {
            _showOverlay = !_showOverlay;
            toggleOverlayButton.Text = _showOverlay
                ? "Masquer la surcouche IA"
                : "Afficher la surcouche IA";
            UpdateDisplay();
        }

        private void TrackBar_ValueChanged(object sender, EventArgs e)
        {
            displayManager.SetSliceIndex(sliceTrackBar.Value);
            UpdateDisplay();
        }

        private void AddInfoRow(TableLayoutPanel table, string label, string value)
        {
            var labelControl = new Label
            {
                Text = label,
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 5, 6, 5),
                Font = UiTheme.Font(8.25f),
                ForeColor = UiTheme.TextMutedOnDark,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var valueControl = new Label
            {
                Text = string.IsNullOrWhiteSpace(value) ? "Non renseigné" : value,
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 5, 0, 5),
                Font = UiTheme.Font(8.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextOnDark,
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };

            table.Controls.Add(labelControl);
            table.Controls.Add(valueControl);
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        }

        private void UpdateDisplay()
        {
            try
            {
                var newImage = displayManager.GetCurrentSliceImage(windowWidthTrackBar.Value, windowCenterTrackBar.Value);
                
                if (newImage == null)
                {
                    Console.WriteLine($"Warning: GetCurrentSliceImage returned null for slice {displayManager.GetCurrentSliceIndex()}");
                    return;
                }

                if (_showOverlay && _lastAnalysis != null)
                {
                    var overlayImage = CarotidApiClient.DrawAnalysis(newImage, _lastAnalysis);
                    newImage.Dispose();
                    newImage = overlayImage;
                }

                var oldImage = mainPictureBox.Image;
                mainPictureBox.Image = newImage;
                oldImage?.Dispose();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating display for slice {displayManager.GetCurrentSliceIndex()}: {ex.Message}");
            }
            
            sliceLabel.Text = $"Coupe {displayManager.GetCurrentSliceIndex() + 1} sur {displayManager.GetTotalSlices()}";
            windowCenterLabel.Text = "Niveau : " + windowCenterTrackBar.Value;
            windowWidthLabel.Text = "Largeur : " + windowWidthTrackBar.Value;
            
            if (displayManager.GetCurrentSliceIndex() % 10 == 0)
            {
                Console.WriteLine($"Mémoire RAM utilisée: {GC.GetTotalMemory(false) / (1024 * 1024)} MB");
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (components != null)
                {
                    components.Dispose();
                }

                Console.WriteLine("Nettoyage des ressources de la visionneuse DICOM...");

                mainPictureBox?.Image?.Dispose();
                globalViewPictureBox?.Image?.Dispose();

                _apiClient?.Dispose();

                displayManager?.Dispose();

                GC.Collect();
                GC.WaitForPendingFinalizers();

                Console.WriteLine($"Mémoire après nettoyage: {GC.GetTotalMemory(true) / (1024 * 1024)} MB");
            }

            base.Dispose(disposing);
        }
    }
}
