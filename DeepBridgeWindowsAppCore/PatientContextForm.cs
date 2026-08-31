using System;
using System.Drawing;
using System.Windows.Forms;
using DeepBridgeWindowsApp.Dicom;
using DeepBridgeWindowsApp.Utils;

namespace DeepBridgeWindowsApp
{
    public class PatientContextForm : Form
    {
        public PatientContext PatientContext { get; private set; }

        private NumericUpDown _ageSpinner;
        private ComboBox      _sexCombo;

        private CheckBox _chkSymptomatic;
        private CheckBox _chkRecentTia;
        private CheckBox _chkRecentStroke;
        private CheckBox _chkAmaurosis;

        private CheckBox _chkHypertension;
        private CheckBox _chkDiabetes;
        private CheckBox _chkSmoking;
        private CheckBox _chkDyslipidemia;
        private CheckBox _chkCoronary;
        private CheckBox _chkHeartFailure;
        private CheckBox _chkRenalInsuff;
        private CheckBox _chkContralateralOcclusion;

        private ComboBox _surgicalRiskCombo;

        private Label _patientInfoLabel;

        private static readonly Color BgColor      = UiTheme.AppBackground;
        private static readonly Color SurfaceColor = UiTheme.Surface;
        private static readonly Color TextColor    = UiTheme.TextPrimary;
        private static readonly Color MutedColor   = UiTheme.TextMuted;
        private static readonly Color AccentColor  = UiTheme.Primary;

        public PatientContextForm(DicomMetadata dicomMetadata = null, string directoryPath = null)
        {
            InitializeForm();
            BuildLayout(dicomMetadata);
            PreFillFromDicom(dicomMetadata, directoryPath);
        }

        private void InitializeForm()
        {
            UiTheme.ConfigureForm(this);
            Text            = "Contexte Clinique Patient";
            Size            = new Size(640, 760);
            MinimumSize     = new Size(600, 700);
            BackColor       = BgColor;
            ForeColor       = TextColor;
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;
            MinimizeBox     = false;
        }

        private void BuildLayout(DicomMetadata meta)
        {
            var mainPanel = new Panel
            {
                Dock    = DockStyle.Fill,
                Padding = new Padding(0),
                BackColor = SurfaceColor,
                AutoScroll = true,
            };
            Controls.Add(mainPanel);

            int y = 22;

            var titleLabel = new Label
            {
                Text      = "Contexte clinique",
                Font      = UiTheme.Font(17f, FontStyle.Bold),
                ForeColor = AccentColor,
                Location  = new Point(24, y),
                AutoSize  = true,
            };
            mainPanel.Controls.Add(titleLabel);
            y += 38;

            var subtitleLabel = new Label
            {
                Text      = "Renseignez les données cliniques pour affiner la recommandation thérapeutique.",
                Font      = UiTheme.Font(9.25f),
                ForeColor = MutedColor,
                Location  = new Point(25, y),
                Size      = new Size(560, 36),
            };
            mainPanel.Controls.Add(subtitleLabel);
            y += 44;

            _patientInfoLabel = new Label
            {
                Text      = "",
                Font      = UiTheme.Font(8.5f, FontStyle.Italic),
                ForeColor = MutedColor,
                Location  = new Point(25, y),
                Size      = new Size(560, 34),
            };
            mainPanel.Controls.Add(_patientInfoLabel);
            y += 42;

            y = AddSectionTitle(mainPanel, "Données Patient", y);

            y = AddLabeledControl(mainPanel, "Âge (ans)", out _ageSpinner, y, () =>
                new NumericUpDown
                {
                    Minimum = 0, Maximum = 120, Value = 65,
                    Width   = 80,
                    BackColor = SurfaceColor, ForeColor = TextColor,
                });

            y = AddLabeledCombo(mainPanel, "Sexe", out _sexCombo, new[] { "M — Masculin", "F — Féminin" }, y);

            y = AddSectionTitle(mainPanel, "Symptômes Neurologiques", y);

            _chkSymptomatic = AddCheckBox(mainPanel, "Patient symptomatique (TIA ou AVC < 6 mois)", y); y += 26;
            _chkRecentTia   = AddCheckBox(mainPanel, "AIT récent (< 2 semaines)", y); y += 26;
            _chkRecentStroke = AddCheckBox(mainPanel, "AVC récent (< 6 mois)", y); y += 26;
            _chkAmaurosis   = AddCheckBox(mainPanel, "Amaurose fugace", y); y += 30;

            y = AddSectionTitle(mainPanel, "Facteurs de Risque Cardiovasculaire", y);

            int col1X = 0, col2X = 280;

            _chkHypertension = AddCheckBox(mainPanel, "Hypertension artérielle",  y, col1X);
            _chkDiabetes     = AddCheckBox(mainPanel, "Diabète",                   y, col2X);
            y += 26;
            _chkSmoking      = AddCheckBox(mainPanel, "Tabagisme actif",           y, col1X);
            _chkDyslipidemia = AddCheckBox(mainPanel, "Dyslipidémie",              y, col2X);
            y += 26;
            _chkCoronary     = AddCheckBox(mainPanel, "Coronaropathie",            y, col1X);
            _chkHeartFailure = AddCheckBox(mainPanel, "Insuffisance cardiaque",    y, col2X);
            y += 26;
            _chkRenalInsuff  = AddCheckBox(mainPanel, "Insuffisance rénale",       y, col1X);
            _chkContralateralOcclusion = AddCheckBox(mainPanel, "Occlusion controlatérale", y, col2X);
            y += 32;

            y = AddSectionTitle(mainPanel, "Risque Chirurgical Global", y);
            y = AddLabeledCombo(mainPanel, "Évaluation", out _surgicalRiskCombo, new[]
            {
                "0 — Faible (patient standard)",
                "1 — Modéré (comorbidités légères)",
                "2 — Élevé (comorbidités sévères)"
            }, y);

            y += 20;

            var okButton = new Button
            {
                Text      = "Générer le rapport",
                Size      = new Size(190, 42),
                Location  = new Point(24, y),
                DialogResult = DialogResult.OK,
            };
            UiTheme.StyleButton(okButton);
            okButton.Click += OkButton_Click;

            var cancelButton = new Button
            {
                Text        = "Annuler",
                Size        = new Size(110, 42),
                Location    = new Point(226, y),
                DialogResult = DialogResult.Cancel,
            };
            UiTheme.StyleButton(cancelButton, UiButtonStyle.Secondary);

            mainPanel.Controls.AddRange(new Control[] { okButton, cancelButton });
            mainPanel.AutoScrollMinSize = new Size(0, y + okButton.Height + 24);

            AcceptButton = okButton;
            CancelButton = cancelButton;
        }

        private void PreFillFromDicom(DicomMetadata meta, string directoryPath = null)
        {
            if (meta == null && string.IsNullOrEmpty(directoryPath)) return;

            string info = meta != null ? $"Patient DICOM — ID: {meta.PatientID ?? "N/A"}" : "Patient DICOM";
            if (meta != null && !string.IsNullOrEmpty(meta.PatientName))
                info += $" | Nom: {meta.PatientName}";
            if (meta != null && !string.IsNullOrEmpty(meta.PatientSex))
                info += $" | Sexe: {meta.PatientSex}";
            _patientInfoLabel.Text = info;

            if (meta != null)
            {
                if (meta.PatientSex == "F" || meta.PatientSex == "f")
                    _sexCombo.SelectedIndex = 1;
                else
                    _sexCombo.SelectedIndex = 0;
            }

            var csvData = CsvPatientDataProvider.LookupPatient(directoryPath) ??
                          CsvPatientDataProvider.LookupPatient(meta?.PatientName ?? meta?.PatientID ?? "");
            if (csvData != null)
            {
                if (csvData.Age > 0 && csvData.Age <= 120)
                {
                    _ageSpinner.Value = csvData.Age;
                }

                if (csvData.Sex == "F")
                    _sexCombo.SelectedIndex = 1;
                else if (csvData.Sex == "M")
                    _sexCombo.SelectedIndex = 0;

                _chkSymptomatic.Checked = csvData.IsSymptomatic;

                if (csvData.HasAitOrStroke)
                {
                    _chkRecentTia.Checked = true;
                }

                string autoNote = $" (Autochargé depuis CSV : Âge={csvData.Age}, Symptomatique={(csvData.IsSymptomatic ? "Oui" : "Non")})";
                _patientInfoLabel.Text += autoNote;
                _patientInfoLabel.ForeColor = UiTheme.Success;
            }
        }

        private void OkButton_Click(object sender, EventArgs e)
        {
            string sexStr = _sexCombo.SelectedIndex == 1 ? "F" : "M";
            int riskScore = _surgicalRiskCombo.SelectedIndex;

            PatientContext = new PatientContext
            {
                Age                  = (int)_ageSpinner.Value,
                Sex                  = sexStr,
                Symptomatic          = _chkSymptomatic.Checked,
                RecentTia            = _chkRecentTia.Checked,
                RecentStroke         = _chkRecentStroke.Checked,
                AmauorosisFugax      = _chkAmaurosis.Checked,
                Hypertension         = _chkHypertension.Checked,
                Diabetes             = _chkDiabetes.Checked,
                Smoking              = _chkSmoking.Checked,
                Dyslipidemia         = _chkDyslipidemia.Checked,
                CoronaryDisease      = _chkCoronary.Checked,
                HeartFailure         = _chkHeartFailure.Checked,
                RenalInsufficiency   = _chkRenalInsuff.Checked,
                ContralateralOcclusion = _chkContralateralOcclusion.Checked,
                SurgicalRiskScore    = riskScore,
            };
        }

        private int AddSectionTitle(Panel parent, string title, int y)
        {
            var sep = new Label
            {
                Text      = title.ToUpper(),
                Font      = UiTheme.Font(8f, FontStyle.Bold),
                ForeColor = AccentColor,
                Location  = new Point(24, y),
                Size      = new Size(560, 18),
            };
            parent.Controls.Add(sep);
            return y + 22;
        }

        private int AddLabeledControl<T>(Panel parent, string label, out T control, int y, Func<T> factory)
            where T : Control
        {
            var lbl = new Label
            {
                Text      = label,
                Font      = UiTheme.Font(9f),
                ForeColor = TextColor,
                Location  = new Point(24, y + 2),
                AutoSize  = true,
            };
            control = factory();
            control.Location = new Point(224, y);
            parent.Controls.AddRange(new Control[] { lbl, control });
            return y + 30;
        }

        private int AddLabeledCombo(Panel parent, string label, out ComboBox combo, string[] items, int y)
        {
            var lbl = new Label
            {
                Text      = label,
                Font      = UiTheme.Font(9f),
                ForeColor = TextColor,
                Location  = new Point(24, y + 3),
                AutoSize  = true,
            };
            combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location      = new Point(224, y),
                Width         = 350,
            };
            UiTheme.StyleComboBox(combo);
            combo.Items.AddRange(items);
            combo.SelectedIndex = 0;
            parent.Controls.AddRange(new Control[] { lbl, combo });
            return y + 30;
        }

        private CheckBox AddCheckBox(Panel parent, string text, int y, int x = 0)
        {
            var cb = new CheckBox
            {
                Text      = text,
                Font      = UiTheme.Font(9f),
                ForeColor = TextColor,
                Location  = new Point(x + 24, y),
                AutoSize  = true,
                Checked   = false,
                FlatStyle = FlatStyle.Flat,
            };
            parent.Controls.Add(cb);
            return cb;
        }
    }
}
