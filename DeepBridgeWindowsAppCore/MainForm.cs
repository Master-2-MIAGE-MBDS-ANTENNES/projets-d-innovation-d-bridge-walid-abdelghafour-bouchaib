using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinForms = System.Windows.Forms;
using DeepBridgeWindowsApp.Dicom;
using DeepBridgeWindowsApp.DICOM;

namespace DeepBridgeWindowsApp
{
    public partial class MainForm : Form
    {
        private string currentDirectory;
        private readonly string defaultDirectory = @"C:\dataset_chu_nice_2020_2021\scan\SF103E8_10.241.3.232_20210118173228207_CT_SR\SF103E8_10.241.3.232_20210118173228207";
        private Panel rightPanel;
        private ListView contentListView;
        private Button viewDicomButton;
        private TextBox directoryTextBox;
        private Label infoLabel;
        private TableLayoutPanel mainTableLayout;
        private PictureBox globalViewPictureBox;
        private Panel previewPanel;
        private Label selectionTitleLabel;
        private Label seriesCountLabel;
        private Label statusLabel;
        private Button browseButton;
        private readonly FoDicomFolderScanner folderScanner = new FoDicomFolderScanner();
        private CancellationTokenSource folderScanCancellation;
        private bool isBusy;

        public MainForm()
        {
            InitializeComponents();
            currentDirectory = Directory.Exists(defaultDirectory)
                ? defaultDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            directoryTextBox.Text = Directory.Exists(defaultDirectory) ? currentDirectory : string.Empty;

            if (Directory.Exists(defaultDirectory))
            {
                Shown += async (sender, e) => await LoadPatientFolderAsync(currentDirectory);
            }
            else
            {
                statusLabel.Text = "Sélectionnez un dossier patient contenant des images DICOM.";
            }
        }

        private void InitializeComponents()
        {
            SuspendLayout();
            UiTheme.ConfigureForm(this);
            Text = "DeepBridge — Imagerie médicale";
            Size = new Size(1220, 760);
            MinimumSize = new Size(980, 700);
            StartPosition = FormStartPosition.CenterScreen;

            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 110,
                BackColor = UiTheme.Navy,
                Padding = new Padding(20, 16, 20, 16)
            };

            var headerLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));

            var brandPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            brandPanel.Controls.Add(new Label
            {
                Text = "DeepBridge",
                Font = UiTheme.Font(20f, FontStyle.Bold),
                ForeColor = UiTheme.TextOnDark,
                AutoSize = true,
                Location = new Point(0, 2)
            });
            brandPanel.Controls.Add(new Label
            {
                Text = "Explorateur d'imagerie DICOM et analyse carotidienne",
                Font = UiTheme.Font(9.5f),
                ForeColor = UiTheme.TextMutedOnDark,
                AutoSize = true,
                Location = new Point(2, 42)
            });

            var workspaceBadge = new Label
            {
                Text = "ESPACE CLINIQUE",
                Font = UiTheme.Font(8f, FontStyle.Bold),
                ForeColor = UiTheme.TextOnDark,
                BackColor = UiTheme.NavyRaised,
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill,
                Margin = new Padding(20, 22, 24, 22)
            };
            UiTheme.AddRoundedBorder(workspaceBadge, 8);

            headerLayout.Controls.Add(brandPanel, 0, 0);
            headerLayout.Controls.Add(workspaceBadge, 1, 0);
            headerPanel.Controls.Add(headerLayout);

            mainTableLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(24, 22, 24, 16),
                BackColor = UiTheme.AppBackground
            };
            mainTableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            mainTableLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var pathCard = UiTheme.CreateCard(new Padding(18, 10, 18, 12));
            pathCard.Dock = DockStyle.Fill;
            pathCard.Margin = new Padding(0, 0, 0, 16);

            var pathLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0),
                BackColor = Color.Transparent
            };
            pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
            pathLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            pathLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var pathLabel = UiTheme.CreateEyebrow("Dossier patient");
            pathLayout.Controls.Add(pathLabel, 0, 0);
            pathLayout.SetColumnSpan(pathLabel, 2);

            directoryTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = defaultDirectory,
                Margin = new Padding(0, 2, 12, 0)
            };
            UiTheme.StyleTextBox(directoryTextBox);
            directoryTextBox.KeyDown += async (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                    return;

                await LoadPatientFolderAsync(directoryTextBox.Text.Trim());
                e.SuppressKeyPress = true;
            };

            browseButton = new Button
            {
                Dock = DockStyle.Fill,
                Text = "Ouvrir Dossier Patient",
                Margin = new Padding(0, 2, 0, 0)
            };
            UiTheme.StyleButton(browseButton, UiButtonStyle.Secondary);
            browseButton.Click += BrowseButton_Click;

            pathLayout.Controls.Add(directoryTextBox, 0, 1);
            pathLayout.Controls.Add(browseButton, 1, 1);
            pathCard.Controls.Add(pathLayout);

            var contentPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0),
                BackColor = UiTheme.AppBackground
            };
            contentPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            contentPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));

            var listCard = UiTheme.CreateCard(new Padding(0));
            listCard.Dock = DockStyle.Fill;
            listCard.Margin = new Padding(0, 0, 14, 0);

            var listLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(18, 12, 18, 16),
                BackColor = Color.Transparent
            };
            listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var listHeader = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            listHeader.Controls.Add(new Label
            {
                Text = "Séries disponibles",
                Font = UiTheme.Font(13f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                AutoSize = true,
                Location = new Point(0, 1)
            });
            seriesCountLabel = new Label
            {
                Text = "Aucune série",
                Font = UiTheme.Font(8.5f),
                ForeColor = UiTheme.TextMuted,
                AutoSize = true,
                Location = new Point(1, 29)
            };
            listHeader.Controls.Add(seriesCountLabel);

            contentListView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                BorderStyle = BorderStyle.None,
                BackColor = UiTheme.Surface,
                ForeColor = UiTheme.TextPrimary,
                Font = UiTheme.Font(9.5f),
                GridLines = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            contentListView.Columns.Add("Série", -2);
            contentListView.Columns.Add("Modalité", -2);
            contentListView.Columns.Add("Coupes DICOM", -2);
            contentListView.SelectedIndexChanged += ContentListView_SelectedIndexChanged;
            contentListView.DoubleClick += (sender, e) =>
            {
                if (viewDicomButton.Enabled)
                    ViewDicomButton_Click(viewDicomButton, EventArgs.Empty);
            };

            listLayout.Controls.Add(listHeader, 0, 0);
            listLayout.Controls.Add(contentListView, 0, 1);
            listCard.Controls.Add(listLayout);

            rightPanel = UiTheme.CreateCard(new Padding(18, 14, 18, 16));
            rightPanel.Dock = DockStyle.Fill;
            rightPanel.Margin = new Padding(0);

            var detailsLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.Transparent
            };
            detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 158));
            detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

            selectionTitleLabel = new Label
            {
                Text = "Détails de la série",
                Font = UiTheme.Font(13f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            infoLabel = new Label
            {
                Text = "Sélectionnez une série pour afficher ses métadonnées.",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Font = UiTheme.Font(9.25f),
                ForeColor = UiTheme.TextSecondary,
                Padding = new Padding(0, 6, 0, 8)
            };

            previewPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Canvas,
                Padding = new Padding(1),
                Margin = new Padding(0, 4, 0, 12)
            };
            UiTheme.AddRoundedBorder(previewPanel, 10);

            viewDicomButton = new Button
            {
                Dock = DockStyle.Fill,
                Text = "Ouvrir la série DICOM",
                Enabled = false,
                Margin = new Padding(0, 10, 0, 0)
            };
            UiTheme.StyleButton(viewDicomButton);
            viewDicomButton.Click += ViewDicomButton_Click;

            detailsLayout.Controls.Add(selectionTitleLabel, 0, 0);
            detailsLayout.Controls.Add(infoLabel, 0, 1);
            detailsLayout.Controls.Add(previewPanel, 0, 2);
            detailsLayout.Controls.Add(viewDicomButton, 0, 3);
            rightPanel.Controls.Add(detailsLayout);

            contentPanel.Controls.Add(listCard, 0, 0);
            contentPanel.Controls.Add(rightPanel, 1, 0);

            mainTableLayout.Controls.Add(pathCard, 0, 0);
            mainTableLayout.Controls.Add(contentPanel, 0, 1);

            statusLabel = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 32,
                Text = "Prêt",
                Font = UiTheme.Font(8.5f),
                ForeColor = UiTheme.TextMuted,
                BackColor = UiTheme.AppBackground,
                Padding = new Padding(26, 6, 0, 0)
            };

            Controls.Add(mainTableLayout);
            Controls.Add(statusLabel);
            Controls.Add(headerPanel);

            Resize += MainForm_Resize;
            Shown += (sender, e) =>
            {
                ResetDirectoryTextPosition();
                ActiveControl = contentListView;
                MainForm_Resize(sender, e);
            };
            ResumeLayout(true);
        }

        private void MainForm_Resize(object sender, EventArgs e)
        {
            if (contentListView.Columns.Count > 0)
            {
                int totalWidth = contentListView.ClientSize.Width;
                contentListView.Columns[0].Width = (int)(totalWidth * 0.5);
                contentListView.Columns[1].Width = (int)(totalWidth * 0.25);
                contentListView.Columns[2].Width = (int)(totalWidth * 0.25);
            }
        }

        private async void BrowseButton_Click(object sender, EventArgs e)
        {
            using (WinForms.FolderBrowserDialog folderDialog = new FolderBrowserDialog
            {
                Description = "Sélectionnez le dossier du patient contenant les études DICOM.",
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(currentDirectory)
                    ? currentDirectory
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                ShowNewFolderButton = false
            })
            {
                if (folderDialog.ShowDialog(this) == DialogResult.OK)
                    await LoadPatientFolderAsync(folderDialog.SelectedPath);
            }
        }

        private async Task LoadPatientFolderAsync(string path)
        {
            path = path?.Trim() ?? string.Empty;
            contentListView.Items.Clear();
            infoLabel.Text = "Sélectionnez une série pour afficher ses métadonnées.";
            selectionTitleLabel.Text = "Détails de la série";
            viewDicomButton.Enabled = false;
            viewDicomButton.Tag = null;
            ClearPreview();
            CleanupCurrentResources();

            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            {
                seriesCountLabel.Text = "Dossier introuvable";
                statusLabel.Text = "Le dossier sélectionné n'existe pas.";
                statusLabel.ForeColor = UiTheme.Danger;
                return;
            }

            folderScanCancellation?.Cancel();
            folderScanCancellation?.Dispose();
            var cancellation = new CancellationTokenSource();
            folderScanCancellation = cancellation;
            DicomSeriesInfo seriesToSelect = null;

            SetBusy(true);
            statusLabel.Text = "Analyse récursive du dossier avec fo-dicom…";
            statusLabel.ForeColor = UiTheme.Primary;

            try
            {
                DicomFolderScanResult scanResult = await folderScanner
                    .ScanAsync(path, cancellation.Token);

                cancellation.Token.ThrowIfCancellationRequested();
                currentDirectory = scanResult.RootPath;
                directoryTextBox.Text = scanResult.RootPath;
                ResetDirectoryTextPosition();

                foreach (DicomSeriesInfo series in scanResult.Series)
                {
                    var item = new ListViewItem(new[]
                    {
                        GetSeriesDisplayName(series),
                        string.IsNullOrWhiteSpace(series.Modality) ? "DICOM" : series.Modality,
                        series.FileCount.ToString()
                    })
                    {
                        Tag = series
                    };
                    contentListView.Items.Add(item);
                }

                seriesCountLabel.Text = contentListView.Items.Count switch
                {
                    0 => "Aucune série DICOM image trouvée",
                    1 => "1 série disponible",
                    _ => $"{contentListView.Items.Count} séries disponibles"
                };

                if (scanResult.Series.Count == 0)
                {
                    statusLabel.Text = scanResult.ScannedFileCount == 0
                        ? "Ce dossier ne contient aucun fichier."
                        : $"Aucune image DICOM compatible — {scanResult.IgnoredFileCount} fichier(s) ignoré(s).";
                    statusLabel.ForeColor = UiTheme.Warning;
                    return;
                }

                string[] patientIds = scanResult.Series
                    .Select(series => series.PatientId)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                string patientSummary = patientIds.Length == 1
                    ? $"Patient {patientIds[0]} — "
                    : patientIds.Length > 1
                        ? $"{patientIds.Length} patients — "
                        : string.Empty;

                statusLabel.Text = $"{patientSummary}{scanResult.Series.Count} série(s), " +
                                   $"{scanResult.ImageFileCount} image(s) DICOM préparée(s).";
                if (scanResult.IgnoredFileCount > 0)
                    statusLabel.Text += $" {scanResult.IgnoredFileCount} fichier(s) ignoré(s).";
                statusLabel.ForeColor = UiTheme.Success;

                if (scanResult.Series.Count == 1)
                    seriesToSelect = scanResult.Series[0];
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                statusLabel.Text = "Analyse du dossier annulée.";
                statusLabel.ForeColor = UiTheme.TextMuted;
            }
            catch (Exception ex)
            {
                seriesCountLabel.Text = "Lecture impossible";
                statusLabel.Text = $"Impossible de lire le dossier : {ex.Message}";
                statusLabel.ForeColor = UiTheme.Danger;
            }
            finally
            {
                if (ReferenceEquals(folderScanCancellation, cancellation))
                {
                    folderScanCancellation = null;
                    cancellation.Dispose();
                    SetBusy(false);
                }
            }

            if (seriesToSelect != null)
            {
                foreach (ListViewItem item in contentListView.Items)
                {
                    if (!ReferenceEquals(item.Tag, seriesToSelect))
                        continue;

                    item.Selected = true;
                    item.Focused = true;
                    item.EnsureVisible();
                    break;
                }
            }
        }

        private static string GetSeriesDisplayName(DicomSeriesInfo series)
        {
            string number = series.SeriesNumber.HasValue
                ? $"Série {series.SeriesNumber.Value}"
                : "Série";

            if (!string.IsNullOrWhiteSpace(series.SeriesDescription))
                return $"{number} — {series.SeriesDescription}";

            return string.IsNullOrWhiteSpace(series.SeriesInstanceUid)
                ? number
                : $"{number} — {series.SeriesInstanceUid}";
        }

        private void SetBusy(bool busy)
        {
            isBusy = busy;
            UseWaitCursor = busy;
            browseButton.Enabled = !busy;
            directoryTextBox.Enabled = !busy;
            contentListView.Enabled = !busy;
            viewDicomButton.Enabled = !busy && viewDicomButton.Tag is DicomSeriesInfo;
        }

        private void ResetDirectoryTextPosition()
        {
            directoryTextBox.SelectionStart = 0;
            directoryTextBox.SelectionLength = 0;
            directoryTextBox.ScrollToCaret();
        }

        private void ContentListView_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isBusy || contentListView.SelectedItems.Count == 0)
                return;

            if (contentListView.SelectedItems[0].Tag is DicomSeriesInfo series)
                ShowDicomInfo(series);
        }

        private void ClearPreview()
        {
            if (globalViewPictureBox == null)
                return;

            var image = globalViewPictureBox.Image;
            globalViewPictureBox.Image = null;
            image?.Dispose();
            globalViewPictureBox.Dispose();
            globalViewPictureBox = null;
        }

        private DicomDisplayManager currentDisplayManager;
        private DicomReader currentPreviewReader;
        
        private void ShowDicomInfo(DicomSeriesInfo series)
        {
            if (series == null || series.FilePaths.Count == 0)
                return;

            try
            {
                CleanupCurrentResources();
                currentPreviewReader = new DicomReader(series.FilePaths, currentDirectory);
                currentPreviewReader.LoadGlobalView();
                currentDisplayManager = new DicomDisplayManager(currentPreviewReader);

                selectionTitleLabel.Text = GetSeriesDisplayName(series);
                infoLabel.Text = $"Fichiers DICOM     {series.FileCount}\n" +
                                $"Taille totale       {GetFilesSize(series.FilePaths) / 1024.0 / 1024.0:F2} Mo\n" +
                                $"Identifiant patient {DisplayMetadata(series.PatientId)}\n" +
                                $"Nom patient         {DisplayMetadata(series.PatientName)}\n" +
                                $"Sexe                {DisplayMetadata(series.PatientSex)}\n" +
                                $"Modalité            {DisplayMetadata(series.Modality)}\n" +
                                $"Résolution          {series.Rows} × {series.Columns}";

                ClearPreview();
                globalViewPictureBox = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = UiTheme.Canvas,
                    Margin = new Padding(0)
                };
                globalViewPictureBox.Image = currentDisplayManager.GetGlobalViewImage();
                previewPanel.Controls.Add(globalViewPictureBox);

                viewDicomButton.Tag = series;
                viewDicomButton.Enabled = true;
                statusLabel.Text = $"Série prête — patient {DisplayMetadata(series.PatientId)}.";
                statusLabel.ForeColor = UiTheme.Success;
            }
            catch (Exception ex)
            {
                CleanupCurrentResources();
                viewDicomButton.Tag = null;
                viewDicomButton.Enabled = false;
                infoLabel.Text = "Impossible de préparer l'aperçu de cette série.";
                statusLabel.Text = $"Erreur de lecture DICOM : {ex.Message}";
                statusLabel.ForeColor = UiTheme.Danger;
            }
        }

        private static string DisplayMetadata(string value)
            => string.IsNullOrWhiteSpace(value) ? "Non renseigné" : value;
        
        private void CleanupCurrentResources()
        {
            if (currentDisplayManager != null)
            {
                currentDisplayManager.Dispose();
                currentDisplayManager = null;
            }

            if (currentPreviewReader != null)
            {
                currentPreviewReader.Dispose();
                currentPreviewReader = null;
            }
            
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        private static long GetFilesSize(IEnumerable<string> filePaths)
        {
            long totalBytes = 0;
            foreach (string filePath in filePaths)
            {
                try
                {
                    totalBytes += new FileInfo(filePath).Length;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return totalBytes;
        }

        private async void ViewDicomButton_Click(object sender, EventArgs e)
        {
            if (isBusy || viewDicomButton.Tag is not DicomSeriesInfo series)
                return;

            DicomReader reader = null;
            SetBusy(true);
            statusLabel.Text = $"Chargement en mémoire de {series.FileCount} coupe(s) DICOM…";
            statusLabel.ForeColor = UiTheme.Primary;

            ClearPreview();
            CleanupCurrentResources();

            try
            {
                reader = await Task.Run(() =>
                {
                    var loadedReader = new DicomReader(series.FilePaths, currentDirectory);
                    try
                    {
                        loadedReader.LoadAllFiles();
                        return loadedReader;
                    }
                    catch
                    {
                        loadedReader.Dispose();
                        throw;
                    }
                });

                if (IsDisposed)
                    return;

                SetBusy(false);
                statusLabel.Text = "Série chargée en mémoire — ouverture du visualiseur.";
                statusLabel.ForeColor = UiTheme.Success;

                using (var viewerForm = new DicomViewerForm(reader))
                    viewerForm.ShowDialog(this);

                statusLabel.Text = "Visualiseur fermé — la série reste sélectionnée.";
                statusLabel.ForeColor = UiTheme.TextMuted;
            }
            catch (Exception ex)
            {
                statusLabel.Text = $"Impossible d'ouvrir la série : {ex.Message}";
                statusLabel.ForeColor = UiTheme.Danger;
                MessageBox.Show(
                    this,
                    $"La série DICOM n'a pas pu être chargée.\n\n{ex.Message}",
                    "Ouverture du dossier patient",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                reader?.Dispose();
                if (!IsDisposed)
                    SetBusy(false);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                folderScanCancellation?.Cancel();
                folderScanCancellation?.Dispose();
                folderScanCancellation = null;

                if (components != null)
                {
                    components.Dispose();
                }

                CleanupCurrentResources();
                ClearPreview();
            }
            base.Dispose(disposing);
        }
    }
}
