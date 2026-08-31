using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using DeepBridgeWindowsApp.Dicom;

namespace DeepBridgeWindowsApp
{
    public class ClinicalReportForm : Form
    {
        private readonly StenosisResponse    _stenosis;
        private readonly RecommendationResponse _recommendation;
        private readonly string              _patientId;
        private readonly string              _patientName;
        private readonly string              _patientSex;
        private readonly DateTime            _reportDate;

        private Panel        _headerPanel;
        private Panel        _decisionBanner;
        private Panel        _stenosisPanel;
        private Panel        _statsPanel;
        private Panel        _argumentsPanel;
        private Panel        _justificationPanel;
        private Panel        _footerPanel;
        private RichTextBox  _justificationBox;
        private Button       _printButton;
        private Button       _closeButton;

        private static readonly Color ColorBackground  = UiTheme.AppBackground;
        private static readonly Color ColorSurface     = UiTheme.Surface;
        private static readonly Color ColorBorder      = UiTheme.Border;
        private static readonly Color ColorAccentBlue  = UiTheme.Primary;
        private static readonly Color ColorGreen       = UiTheme.Success;
        private static readonly Color ColorOrange      = UiTheme.Warning;
        private static readonly Color ColorRed         = UiTheme.Danger;
        private static readonly Color ColorTextPrimary = UiTheme.TextPrimary;
        private static readonly Color ColorTextMuted   = UiTheme.TextMuted;
        private static readonly Color ColorStenosisMild      = UiTheme.Success;
        private static readonly Color ColorStenosisModerate  = UiTheme.Warning;
        private static readonly Color ColorStenosisSevere    = UiTheme.Danger;
        private static readonly Color ColorStenosisOcclusion = UiTheme.Danger;

        public ClinicalReportForm(
            StenosisResponse stenosis,
            RecommendationResponse recommendation,
            string patientId   = "",
            string patientName = "",
            string patientSex  = "")
        {
            _stenosis        = stenosis;
            _recommendation  = recommendation;
            _patientId       = patientId;
            _patientName     = patientName;
            _patientSex      = patientSex;
            _reportDate      = DateTime.Now;

            InitializeForm();
            BuildLayout();
        }

        private void InitializeForm()
        {
            UiTheme.ConfigureForm(this);
            Text            = "Rapport clinique — Analyse des carotides";
            Size            = new Size(1040, 900);
            MinimumSize     = new Size(840, 720);
            StartPosition   = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
        }

        private void BuildLayout()
        {
            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = ColorBackground,
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            Controls.Add(rootLayout);

            var mainPanel = new Panel
            {
                Dock    = DockStyle.Fill,
                Padding = new Padding(20, 20, 20, 12),
                AutoScroll = true,
            };
            rootLayout.Controls.Add(mainPanel, 0, 0);

            var layout = new TableLayoutPanel
            {
                Dock        = DockStyle.Top,
                AutoSize    = true,
                ColumnCount = 1,
                RowCount    = 7,
                Width       = mainPanel.ClientSize.Width - 40,
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            mainPanel.Controls.Add(layout);

            _headerPanel = BuildHeaderPanel();
            layout.Controls.Add(_headerPanel, 0, 0);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));

            _decisionBanner = BuildDecisionBanner();
            layout.Controls.Add(_decisionBanner, 0, 1);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));

            _stenosisPanel = BuildStenosisPanel();
            layout.Controls.Add(_stenosisPanel, 0, 2);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));

            _statsPanel = BuildStatsPanel();
            layout.Controls.Add(_statsPanel, 0, 3);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));

            _argumentsPanel = BuildArgumentsPanel();
            layout.Controls.Add(_argumentsPanel, 0, 4);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));

            _justificationPanel = BuildJustificationPanel();
            layout.Controls.Add(_justificationPanel, 0, 5);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));

            var guidelinesPanel = BuildGuidelinesPanel();
            layout.Controls.Add(guidelinesPanel, 0, 6);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));

            _footerPanel = BuildFooterPanel();
            _footerPanel.Margin = new Padding(20, 4, 20, 12);
            rootLayout.Controls.Add(_footerPanel, 0, 1);

            mainPanel.Resize += (s, e) =>
            {
                layout.Width = mainPanel.ClientSize.Width - 40;
            };

            Shown += (s, e) => BeginInvoke(new Action(() =>
            {
                mainPanel.AutoScrollPosition = Point.Empty;
                mainPanel.Focus();
            }));
        }

        private Panel BuildHeaderPanel()
        {
            var p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Navy,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(18, 12, 18, 10),
            };

            var logoLabel = new Label
            {
                Text      = "DEEPBRIDGE  •  RAPPORT CLINIQUE",
                Font      = UiTheme.Font(8f, FontStyle.Bold),
                ForeColor = UiTheme.Accent,
                AutoSize  = true,
                Location  = new Point(18, 10),
            };

            var titleLabel = new Label
            {
                Text      = "Analyse des carotides",
                Font      = UiTheme.Font(15f, FontStyle.Bold),
                ForeColor = UiTheme.TextOnDark,
                AutoSize  = true,
                Location  = new Point(16, 29),
            };

            string patientText = string.IsNullOrEmpty(_patientName)
                ? $"ID : {_patientId}"
                : $"{_patientName}  —  ID : {_patientId}  —  Sexe : {_patientSex}";

            var patientLabel = new Label
            {
                Text      = patientText,
                Font      = UiTheme.Font(8.5f),
                ForeColor = UiTheme.TextMutedOnDark,
                AutoSize  = true,
                Location  = new Point(18, 62),
            };

            var dateLabel = new Label
            {
                Text      = _reportDate.ToString("dd/MM/yyyy  HH:mm"),
                Font      = UiTheme.Font(8.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextMutedOnDark,
                AutoSize  = false,
                Size      = new Size(180, 24),
                TextAlign = ContentAlignment.TopRight,
                Anchor    = AnchorStyles.Top | AnchorStyles.Right,
            };

            void PositionDate() => dateLabel.Location = new Point(Math.Max(18, p.ClientSize.Width - 198), 13);
            p.Resize += (s, e) => PositionDate();
            PositionDate();

            p.Controls.AddRange(new Control[] { logoLabel, titleLabel, patientLabel, dateLabel });
            return p;
        }

        private Panel BuildDecisionBanner()
        {
            bool analysisAvailable = _recommendation != null;
            bool surgery   = _recommendation?.SurgeryRecommended ?? false;
            string label   = _recommendation?.RecommendationLabel ?? "Analyse non disponible";
            string urgency = _recommendation?.Urgency ?? "";

            Color bannerColor = !analysisAvailable
                ? ColorAccentBlue
                : surgery
                    ? (urgency == "rapide" || urgency == "urgente" ? ColorRed : ColorOrange)
                    : ColorGreen;

            Color bannerBackground = BlendWithSurface(bannerColor, 0.10f);

            var p = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = bannerBackground,
                Margin    = new Padding(0, 8, 0, 8),
                Padding   = new Padding(15, 10, 15, 10),
            };

            p.Paint += (s, e) =>
            {
                using var bannerBrush = new SolidBrush(bannerColor);
                e.Graphics.FillRectangle(bannerBrush, new Rectangle(0, 0, 6, p.Height));
            };

            var decisionLabel = new Label
            {
                Text      = label,
                Font      = UiTheme.Font(13f, FontStyle.Bold),
                ForeColor = bannerColor,
                BackColor = bannerBackground,
                AutoSize  = true,
                Location  = new Point(20, 12),
            };

            string urgencyText = !analysisAvailable
                ? "Aucune recommandation clinique n'a encore été calculée."
                : urgency switch
            {
                "urgente"    => "Prise en charge urgente",
                "rapide"     => "Prise en charge dans les 2 semaines",
                "programmée" => "Intervention programmée",
                _            => "Intervention non indiquée",
            };

            var urgencyLabel = new Label
            {
                Text      = urgencyText,
                Font      = UiTheme.Font(8.5f),
                ForeColor = ColorTextMuted,
                BackColor = bannerBackground,
                AutoSize  = true,
                Location  = new Point(22, 46),
            };

            p.Controls.AddRange(new Control[] { decisionLabel, urgencyLabel });
            return p;
        }

        private Panel BuildStenosisPanel()
        {
            var p = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = Color.Transparent,
                Margin    = new Padding(0, 0, 0, 8),
            };

            var layout = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 3,
                RowCount    = 1,
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));

            var rightCard = BuildCarotidCard("Carotide Droite", _stenosis?.RightCarotid);
            var leftCard  = BuildCarotidCard("Carotide Gauche", _stenosis?.LeftCarotid);

            var combinedPanel = CreateCard(ColorBackground);
            combinedPanel.Dock = DockStyle.Fill;

            var combinedTitle = new Label
            {
                Text      = "Atteinte\nCombinée",
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = ColorTextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                Dock      = DockStyle.Top,
                Height    = 50,
            };
            bool stenosisAvailable = _stenosis != null;
            double combined = _stenosis?.CombinedInvolvementPercent ?? 0;
            var combinedValue = new Label
            {
                Text      = stenosisAvailable ? $"{combined:F0}%" : "—",
                Font      = new Font("Segoe UI", 22f, FontStyle.Bold),
                ForeColor = stenosisAvailable ? GetStenosisColor(combined) : ColorTextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                Dock      = DockStyle.Fill,
            };
            combinedPanel.Controls.Add(combinedValue);
            combinedPanel.Controls.Add(combinedTitle);

            layout.Controls.Add(rightCard, 0, 0);
            layout.Controls.Add(combinedPanel, 1, 0);
            layout.Controls.Add(leftCard, 2, 0);

            p.Controls.Add(layout);
            return p;
        }

        private Panel BuildCarotidCard(string title, CarotidStenosis stenosis)
        {
            var card = CreateCard(ColorSurface);
            card.Dock    = DockStyle.Fill;
            card.Padding = new Padding(14, 12, 14, 12);

            var titleLabel = new Label
            {
                Text      = title,
                Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = ColorTextPrimary,
                Dock      = DockStyle.Top,
                Height    = 26,
            };
            if (stenosis == null)
            {
                var na = new Label
                {
                    Text      = "Non analysée",
                    ForeColor = ColorTextMuted,
                    Dock      = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                };
                card.Controls.Add(na);
                card.Controls.Add(titleLabel);
                return card;
            }

            var gaugePanel = new PictureBox
            {
                Dock   = DockStyle.Top,
                Height = 80,
            };
            gaugePanel.Paint += (s, e) => DrawStenosisGauge(e.Graphics, gaugePanel.ClientRectangle, stenosis.NascetPercent);
            var dataPanel = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 2,
                RowCount    = 4,
                Padding     = new Padding(0, 5, 0, 0),
            };
            dataPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            dataPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            AddDataRow(dataPanel, "NASCET", $"{stenosis.NascetPercent:F1}%",   GetStenosisColor(stenosis.NascetPercent), 0);
            AddDataRow(dataPanel, "ECST",   $"{stenosis.EcstPercent:F1}%",    GetStenosisColor(stenosis.EcstPercent), 1);
            AddDataRow(dataPanel, "Sévérité", stenosis.Severity,               GetSeverityColor(stenosis.Severity), 2);
            AddDataRow(dataPanel, "Lumière", $"{stenosis.ResidualLumenMm:F2} mm", ColorTextPrimary, 3);

            card.Controls.Add(dataPanel);
            card.Controls.Add(gaugePanel);
            card.Controls.Add(titleLabel);
            return card;
        }

        private void DrawStenosisGauge(Graphics g, Rectangle bounds, double percent)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int cx = bounds.Width / 2;
            int cy = bounds.Height / 2 + 5;
            int r  = Math.Min(bounds.Width, bounds.Height) / 2 - 10;

            using var bgPen = new Pen(ColorBorder, 8);
            g.DrawArc(bgPen, cx - r, cy - r, r * 2, r * 2, 135, 270);

            Color arcColor = GetStenosisColor(percent);
            using var fgPen = new Pen(arcColor, 8);
            float sweep = (float)(270 * percent / 100.0);
            g.DrawArc(fgPen, cx - r, cy - r, r * 2, r * 2, 135, sweep);

            string text = $"{percent:F0}%";
            using var font = new Font("Segoe UI", 12f, FontStyle.Bold);
            var textSize = g.MeasureString(text, font);
            using var textBrush = new SolidBrush(arcColor);
            g.DrawString(text, font, textBrush,
                cx - textSize.Width / 2, cy - textSize.Height / 2);
        }

        private void AddDataRow(TableLayoutPanel table, string key, string value, Color valueColor, int row)
        {
            var keyLabel = new Label
            {
                Text      = key,
                Font      = new Font("Segoe UI", 8.5f),
                ForeColor = ColorTextMuted,
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            var valueLabel = new Label
            {
                Text      = value,
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = valueColor,
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
            };
            table.Controls.Add(keyLabel, 0, row);
            table.Controls.Add(valueLabel, 1, row);
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        }

        private Panel BuildStatsPanel()
        {
            var p = CreateCard(ColorSurface);
            p.Dock    = DockStyle.Fill;
            p.Padding = new Padding(14, 10, 14, 10);

            var title = new Label
            {
                Text      = "Estimations statistiques",
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = ColorTextMuted,
                Dock      = DockStyle.Top,
                Height    = 22,
            };
            var statsLayout = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 3,
                RowCount    = 1,
            };
            statsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            statsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            statsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));

            bool recommendationAvailable = _recommendation != null;
            double successRate  = _recommendation?.SuccessRatePercent ?? 0;
            double compRisk     = _recommendation?.ComplicationRiskPercent ?? 0;
            double naturalRisk  = _recommendation?.StrokeRiskMedical5y ?? 0;

            statsLayout.Controls.Add(
                BuildStatCard("Taux de réussite", recommendationAvailable ? $"{successRate:F1}%" : "—", ColorGreen, "si chirurgie"), 0, 0);
            statsLayout.Controls.Add(
                BuildStatCard("Risque de complication", recommendationAvailable ? $"{compRisk:F1}%" : "—", ColorOrange, "AVC/décès péri-opératoire"), 1, 0);
            statsLayout.Controls.Add(
                BuildStatCard("Risque d'AVC à 5 ans", recommendationAvailable ? $"{naturalRisk:F1}%" : "—", ColorRed, "sans intervention"), 2, 0);

            p.Controls.Add(statsLayout);
            p.Controls.Add(title);
            return p;
        }

        private Panel BuildStatCard(string title, string value, Color color, string subtitle)
        {
            Color lightBg;
            if (color == ColorGreen) lightBg = Color.FromArgb(240, 253, 244);
            else if (color == ColorRed) lightBg = Color.FromArgb(254, 242, 242);
            else lightBg = Color.FromArgb(255, 251, 235);

            var card = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = lightBg,
                Margin    = new Padding(4, 0, 4, 0),
                Padding   = new Padding(10, 6, 10, 6),
            };
            var titleLbl = new Label
            {
                Text      = title,
                Font      = new Font("Segoe UI", 8f),
                ForeColor = ColorTextMuted,
                Dock      = DockStyle.Top,
                Height    = 20,
            };
            var valueLbl = new Label
            {
                Text      = value,
                Font      = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = color,
                Dock      = DockStyle.Top,
                Height    = 36,
            };
            var subLbl = new Label
            {
                Text      = subtitle,
                Font      = new Font("Segoe UI", 7.5f, FontStyle.Italic),
                ForeColor = ColorTextMuted,
                Dock      = DockStyle.Fill,
            };
            card.Controls.Add(subLbl);
            card.Controls.Add(valueLbl);
            card.Controls.Add(titleLbl);
            return card;
        }

        private Panel BuildArgumentsPanel()
        {
            var p = CreateCard(ColorSurface);
            p.Dock    = DockStyle.Fill;
            p.Padding = new Padding(14, 10, 14, 10);
            p.Margin  = new Padding(0, 8, 0, 8);

            var title = new Label
            {
                Text      = "Arguments cliniques",
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = ColorTextMuted,
                Dock      = DockStyle.Top,
                Height    = 22,
            };
            var layout = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 2,
                RowCount    = 1,
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            var forBox  = BuildArgumentBox("Arguments favorables", _recommendation?.ArgumentsFor,  ColorGreen);
            var againstBox = BuildArgumentBox("Arguments défavorables", _recommendation?.ArgumentsAgainst, ColorRed);

            layout.Controls.Add(forBox,    0, 0);
            layout.Controls.Add(againstBox, 1, 0);

            p.Controls.Add(layout);
            p.Controls.Add(title);
            return p;
        }

        private Panel BuildArgumentBox(string title, List<string> args, Color color)
        {
            Color lightBg = (color == ColorGreen) ? Color.FromArgb(240, 253, 244) : Color.FromArgb(254, 242, 242);
            
            var panel = new Panel
            {
                Dock      = DockStyle.Fill,
                Margin    = new Padding(4, 0, 4, 0),
                BackColor = lightBg,
                Padding   = new Padding(8, 6, 8, 6),
            };

            var titleLbl = new Label
            {
                Text      = title,
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = color,
                Dock      = DockStyle.Top,
                Height    = 22,
            };
            if (args == null || args.Count == 0)
            {
                var none = new Label
                {
                    Text      = "Aucun",
                    ForeColor = ColorTextMuted,
                    Font      = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                    Dock      = DockStyle.Fill,
                };
                panel.Controls.Add(none);
                panel.Controls.Add(titleLbl);
                return panel;
            }

            var sb = new StringBuilder();
            foreach (var a in args)
                sb.AppendLine($"• {a}");

            var textBox = new RichTextBox
            {
                Text      = sb.ToString(),
                Font      = new Font("Segoe UI", 9f),
                ForeColor = ColorTextPrimary,
                BackColor = lightBg,
                Dock      = DockStyle.Fill,
                ReadOnly  = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical,
            };
            panel.Controls.Add(textBox);
            panel.Controls.Add(titleLbl);
            return panel;
        }

        private Panel BuildJustificationPanel()
        {
            var p = CreateCard(ColorSurface);
            p.Dock    = DockStyle.Fill;
            p.Padding = new Padding(14, 10, 14, 10);
            p.Margin  = new Padding(0, 0, 0, 8);

            var title = new Label
            {
                Text      = "Justification clinique",
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = ColorTextMuted,
                Dock      = DockStyle.Top,
                Height    = 22,
            };

            _justificationBox = new RichTextBox
            {
                Text        = _recommendation?.Justification ?? "Aucune justification disponible.",
                Font        = new Font("Segoe UI", 9f),
                ForeColor   = ColorTextPrimary,
                BackColor   = ColorSurface,
                Dock        = DockStyle.Fill,
                ReadOnly    = true,
                BorderStyle = BorderStyle.None,
                ScrollBars  = RichTextBoxScrollBars.Vertical,
            };

            p.Controls.Add(_justificationBox);
            p.Controls.Add(title);
            return p;
        }

        private Panel BuildGuidelinesPanel()
        {
            var p = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = Color.Transparent,
                Margin    = new Padding(0, 0, 0, 8),
            };

            bool rcp = _recommendation?.RecommendMultidisciplinary ?? false;
            string refText = _recommendation?.GuidelinesReference ?? "";
            string confText = _recommendation?.ConfidenceLevel ?? "";

            var infoLabel = new Label
            {
                Text      = $"Référentiel : {refText}   |   Niveau de confiance : {confText}" +
                            (rcp ? "   |   Discussion RCP recommandée" : ""),
                Font      = new Font("Segoe UI", 8f, FontStyle.Italic),
                ForeColor = ColorTextMuted,
                Dock      = DockStyle.Top,
                Height    = 28,
                TextAlign = ContentAlignment.MiddleLeft,
            };

            var medicalWarningLabel = new Label
            {
                Text      = "Information médicale — Ce rapport constitue une aide à la décision et ne remplace pas l'avis d'un médecin spécialiste.",
                Font      = new Font("Segoe UI", 7.75f, FontStyle.Italic),
                ForeColor = UiTheme.TextSecondary,
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
            };

            p.Controls.Add(medicalWarningLabel);
            p.Controls.Add(infoLabel);
            return p;
        }

        private Panel BuildFooterPanel()
        {
            var p = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding   = Padding.Empty,
            };

            _printButton = new Button
            {
                Text      = "Exporter le rapport",
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = ColorAccentBlue,
                FlatStyle = FlatStyle.Flat,
                Width     = 184,
                Height    = 40,
                Location  = new Point(0, 8),
            };
            UiTheme.StyleButton(_printButton);
            _printButton.Click += PrintButton_Click;

            _closeButton = new Button
            {
                Text      = "Fermer",
                Font      = new Font("Segoe UI", 9f),
                ForeColor = ColorTextMuted,
                BackColor = ColorSurface,
                FlatStyle = FlatStyle.Flat,
                Width     = 110,
                Height    = 40,
                Location  = new Point(196, 8),
            };
            UiTheme.StyleButton(_closeButton, UiButtonStyle.Secondary);
            _closeButton.Click += (s, e) => Close();

            p.Controls.AddRange(new Control[] { _printButton, _closeButton });
            return p;
        }

        private void PrintButton_Click(object sender, EventArgs e)
        {
            using var saveDialog = new SaveFileDialog
            {
                Filter      = "Fichier texte (*.txt)|*.txt|Tous les fichiers (*.*)|*.*",
                FileName    = $"rapport_carotide_{_patientId}_{DateTime.Now:yyyyMMdd_HHmm}.txt",
                Title       = "Exporter le rapport clinique",
                DefaultExt  = "txt",
            };

            if (saveDialog.ShowDialog() != DialogResult.OK) return;

            try
            {
                File.WriteAllText(saveDialog.FileName, GenerateTextReport(), Encoding.UTF8);
                MessageBox.Show(
                    $"Rapport exporté avec succès :\n{saveDialog.FileName}",
                    "Export réussi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Erreur lors de l'export : {ex.Message}",
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private string GenerateTextReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("═══════════════════════════════════════════════════════");
            sb.AppendLine("         RAPPORT CLINIQUE — ANALYSE DES CAROTIDES");
            sb.AppendLine("                     DeepBridge AI");
            sb.AppendLine("═══════════════════════════════════════════════════════");
            sb.AppendLine();
            sb.AppendLine($"Date : {_reportDate:dd/MM/yyyy HH:mm}");
            sb.AppendLine($"Patient : {_patientName}   ID : {_patientId}   Sexe : {_patientSex}");
            sb.AppendLine();
            sb.AppendLine("───────────────────────────────────────────────────────");
            sb.AppendLine("QUALIFICATION DES STÉNOSES");
            sb.AppendLine("───────────────────────────────────────────────────────");
            sb.AppendLine(_recommendation?.RightStenosisText ?? "Carotide droite : non analysée");
            sb.AppendLine(_recommendation?.LeftStenosisText ?? "Carotide gauche : non analysée");
            sb.AppendLine($"Atteinte combinée : {_stenosis?.CombinedInvolvementPercent:F0}%");
            sb.AppendLine();

            if (_stenosis?.RightCarotid != null)
            {
                sb.AppendLine("  Carotide DROITE :");
                sb.AppendLine($"    NASCET : {_stenosis.RightCarotid.NascetPercent:F1}%");
                sb.AppendLine($"    ECST   : {_stenosis.RightCarotid.EcstPercent:F1}%");
                sb.AppendLine($"    Sévérité : {_stenosis.RightCarotid.Severity}");
                sb.AppendLine($"    Lumière résiduelle : {_stenosis.RightCarotid.ResidualLumenMm:F2} mm");
                sb.AppendLine($"    Référence distale  : {_stenosis.RightCarotid.ReferenceDiameterMm:F2} mm");
            }
            if (_stenosis?.LeftCarotid != null)
            {
                sb.AppendLine("  Carotide GAUCHE :");
                sb.AppendLine($"    NASCET : {_stenosis.LeftCarotid.NascetPercent:F1}%");
                sb.AppendLine($"    ECST   : {_stenosis.LeftCarotid.EcstPercent:F1}%");
                sb.AppendLine($"    Sévérité : {_stenosis.LeftCarotid.Severity}");
                sb.AppendLine($"    Lumière résiduelle : {_stenosis.LeftCarotid.ResidualLumenMm:F2} mm");
                sb.AppendLine($"    Référence distale  : {_stenosis.LeftCarotid.ReferenceDiameterMm:F2} mm");
            }
            sb.AppendLine();
            sb.AppendLine("───────────────────────────────────────────────────────");
            sb.AppendLine("RECOMMANDATION THÉRAPEUTIQUE");
            sb.AppendLine("───────────────────────────────────────────────────────");
            sb.AppendLine(_recommendation?.RecommendationLabel ?? "Non disponible");
            sb.AppendLine($"Procédure : {_recommendation?.Procedure}");
            sb.AppendLine($"Urgence   : {_recommendation?.Urgency}");
            sb.AppendLine();
            sb.AppendLine("Estimations statistiques :");
            sb.AppendLine($"  Taux de réussite (si chirurgie) : {_recommendation?.SuccessRatePercent:F1}%");
            sb.AppendLine($"  Risque de complication          : {_recommendation?.ComplicationRiskPercent:F1}%");
            sb.AppendLine($"  Risque AVC à 5 ans (sans chir.) : {_recommendation?.StrokeRiskMedical5y:F1}%");
            sb.AppendLine();

            if (_recommendation?.ArgumentsFor?.Count > 0)
            {
                sb.AppendLine("Arguments favorables :");
                foreach (var a in _recommendation.ArgumentsFor)
                    sb.AppendLine($"  • {a}");
            }
            if (_recommendation?.ArgumentsAgainst?.Count > 0)
            {
                sb.AppendLine("Arguments défavorables :");
                foreach (var a in _recommendation.ArgumentsAgainst)
                    sb.AppendLine($"  • {a}");
            }

            sb.AppendLine();
            sb.AppendLine("Justification :");
            sb.AppendLine(_recommendation?.Justification);
            sb.AppendLine();
            sb.AppendLine($"Référence guidelines : {_recommendation?.GuidelinesReference}");
            sb.AppendLine($"Niveau de confiance  : {_recommendation?.ConfidenceLevel}");
            if (_recommendation?.RecommendMultidisciplinary == true)
                sb.AppendLine("⚕️ Discussion en réunion de concertation pluridisciplinaire (RCP) recommandée.");

            sb.AppendLine();
            sb.AppendLine("═══════════════════════════════════════════════════════");
            sb.AppendLine("AVERTISSEMENT : Ce rapport est généré par un système d'aide");
            sb.AppendLine("à la décision et ne remplace pas l'avis d'un médecin spécialiste.");
            sb.AppendLine("═══════════════════════════════════════════════════════");

            return sb.ToString();
        }

        private static Color BlendWithSurface(Color color, float amount)
        {
            amount = Math.Clamp(amount, 0f, 1f);
            return Color.FromArgb(
                (int)(ColorSurface.R + (color.R - ColorSurface.R) * amount),
                (int)(ColorSurface.G + (color.G - ColorSurface.G) * amount),
                (int)(ColorSurface.B + (color.B - ColorSurface.B) * amount));
        }

        private static Panel CreateCard(Color backColor)
        {
            var p = new Panel
            {
                BackColor = backColor,
                Margin    = new Padding(0, 0, 0, 8),
                Padding   = new Padding(0),
            };
            p.Paint += (s, e) =>
            {
                using var pen = new Pen(ColorBorder, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            return p;
        }

        private static Color GetStenosisColor(double percent)
        {
            if (percent >= 70) return ColorStenosisSevere;
            if (percent >= 50) return ColorStenosisModerate;
            if (percent >= 20) return ColorStenosisMild;
            return Color.FromArgb(100, 200, 100);
        }

        private static Color GetSeverityColor(string severity)
        {
            return severity?.ToLower() switch
            {
                "sévère"    => ColorStenosisSevere,
                "occlusion" => ColorStenosisOcclusion,
                "modérée"   => ColorStenosisModerate,
                _           => ColorStenosisMild,
            };
        }
    }
}
