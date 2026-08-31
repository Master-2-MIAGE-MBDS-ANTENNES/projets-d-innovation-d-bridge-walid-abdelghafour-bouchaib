using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DeepBridgeWindowsApp.Dicom;
using OpenTK.GLControl;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;

namespace DeepBridgeWindowsApp
{
    public partial class RenderDicomForm : Form
    {
        private Dicom3D render;
        private readonly DicomMetadata dicom;
        private readonly DicomDisplayManager ddm;
        private GLControl gl;
        private ProgressBar progressBar;
        private Label progressLabel;
        private Label controlsHelpLabel;
        private Label controlsLabel;
        private Panel leftPanel;
        private Panel viewportHost;

        private Vector3 cameraPosition = new Vector3(0, 0, 3f);
        private Vector3 cameraTarget = Vector3.Zero;
        private Vector3 cameraUp = Vector3.UnitY;
        private float rotationX = 0;
        private float rotationY = 0;
        private float zoom = 3.0f;

        private Point lastMousePos;
        private bool isMouseDown = false;

        private readonly float moveSpeed = 0.1f;
        private readonly HashSet<Keys> pressedKeys = new HashSet<Keys>();
        private System.Windows.Forms.Timer moveTimer;

        private TrackBar frontClipTrackBar;
        private TrackBar backClipTrackBar;
        private Label frontClipLabel;
        private Label backClipLabel;

        private TrackBar densityTrackBar;
        private Label densityLabel;

        private Button sliceButton;
        private PictureBox slicePreview;
        private NumericUpDown slicePosition;
        private CheckBox checkBox;

        private int[] sliceIndicatorVBO;
        private readonly float[] sliceIndicatorVertices = {
            0f, 0.5f, 0.5f,
            0f, -0.5f, 0.5f,
            0f, -0.5f, -0.5f,
            0f, 0.5f, -0.5f,
        };
        private int sliceWidth;

        private int shaderProgram;
        private int ColorShaderProgram;
        private const string vertexShaderSource = @"
        #version 330 core
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aColor;
        out vec3 vertexColor;
        uniform mat4 model;
        uniform mat4 view;
        uniform mat4 projection;
        void main()
        {
            gl_Position = projection * view * model * vec4(aPosition, 1.0);
            vertexColor = aColor;
        }";

        private const string fragmentShaderSource = @"
        #version 330 core
        in vec3 vertexColor;
        out vec4 FragColor;
        uniform float densityThreshold;
        void main()
        {
            if (vertexColor.r < densityThreshold) discard;
            FragColor = vec4(vertexColor, 1.0);
        }";

        private const string ColorVertexShader = @"#version 330 core
        layout(location = 0) in vec3 aPosition;
        uniform mat4 model;
        uniform mat4 view;
        uniform mat4 projection;
        void main() {
            gl_Position = projection * view * model * vec4(aPosition, 1.0);
        }";

        private const string ColorFragmentShader = @"#version 330 core
        uniform vec3 color;
        out vec4 FragColor;
        void main() {
            FragColor = vec4(color, 1.0);
        }";

        public RenderDicomForm(DicomDisplayManager ddm)
        {
            this.ddm = ddm;
            this.dicom = this.ddm.globalView;
            this.sliceWidth = ddm.GetSlice(0).Columns;
            InitializeComponents();
            InitializeKeyboardControls();
        }

        private void InitializeComponents()
        {
            UiTheme.ConfigureForm(this);
            Size = new Size(1480, 860);
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiTheme.Canvas;
            Text = "DeepBridge — Reconstruction 3D";

            InitializeLeftPanel();
            InitializeGLControl();

            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = UiTheme.Canvas
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 272));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            viewportHost = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = UiTheme.Canvas
            };
            viewportHost.Controls.Add(gl);
            viewportHost.Controls.Add(slicePreview);

            rootLayout.Controls.Add(leftPanel, 0, 0);
            rootLayout.Controls.Add(viewportHost, 1, 0);
            Controls.Add(rootLayout);

            InitializeProgressBar();
            progressBar.BringToFront();
            progressLabel.BringToFront();
        }

        private void InitializeLeftPanel()
        {
            leftPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 18, 18, 16),
                BackColor = UiTheme.Navy,
                Margin = Padding.Empty
            };

            var flowPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                Width = 236,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 8, 12),
                Margin = Padding.Empty
            };

            controlsLabel = new Label
            {
                AutoSize = true,
                ForeColor = UiTheme.TextMutedOnDark,
                Font = UiTheme.Font(8.75f),
                MaximumSize = new Size(210, 0),
                Margin = new Padding(0, 0, 0, 18),
                Text = "RECONSTRUCTION 3D\n\n" +
                       "Navigation\n" +
                       "ZQSD / WASD   Déplacement\n" +
                       "E / C                 Monter / descendre\n" +
                       "Souris              Rotation\n" +
                       "Molette             Zoom\n" +
                       "R                       Réinitialiser la vue"
            };

            var clipLabel = new Label
            {
                Text = "PLANS DE COUPE",
                ForeColor = UiTheme.Accent,
                Font = UiTheme.Font(8f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            frontClipTrackBar = new TrackBar
            {
                Minimum = 0,
                Maximum = ddm.GetTotalSlices() - 1,
                Value = 0,
                Location = new Point(10, 25),
                Width = 210,
                TickStyle = TickStyle.None,
                BackColor = UiTheme.Navy,
                Margin = new Padding(0, 0, 0, 2)
            };
            frontClipTrackBar.ValueChanged += ClipTrackBar_ValueChanged;

            backClipTrackBar = new TrackBar
            {
                Minimum = 0,
                Maximum = ddm.GetTotalSlices() - 1,
                Value = 0,
                Location = new Point(10, 65),
                Width = 210,
                TickStyle = TickStyle.None,
                BackColor = UiTheme.Navy,
                Margin = new Padding(0, 0, 0, 10)
            };
            backClipTrackBar.ValueChanged += ClipTrackBar_ValueChanged;

            frontClipLabel = new Label
            {
                Text = "Couches avant: 0",
                ForeColor = UiTheme.TextOnDark,
                Font = UiTheme.Font(8.5f),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 0)
            };

            backClipLabel = new Label
            {
                Text = "Couches arrière: 0",
                ForeColor = UiTheme.TextOnDark,
                Font = UiTheme.Font(8.5f),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 0)
            };

            densityLabel = new Label
            {
                Text = "Seuil de densité (15%)",
                ForeColor = UiTheme.TextOnDark,
                Font = UiTheme.Font(8.5f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 10, 0, 2)
            };

            densityTrackBar = new TrackBar
            {
                Minimum = 5,
                Maximum = 100,
                Value = 15,
                Width = 210,
                TickStyle = TickStyle.None,
                BackColor = UiTheme.Navy,
                Margin = new Padding(0, 0, 0, 10)
            };
            densityTrackBar.ValueChanged += (s, e) => 
            {
                densityLabel.Text = $"Seuil de densité ({densityTrackBar.Value}%)";
                gl.Invalidate();
            };

            checkBox = new CheckBox
            {
                Text = "Afficher le plan d'extraction",
                ForeColor = UiTheme.TextOnDark,
                Font = UiTheme.Font(8.75f),
                AutoSize = true,
                Checked = false,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 4, 0, 10)
            };
            checkBox.CheckedChanged += (s, e) => gl.Invalidate();

            slicePosition = new NumericUpDown
            {
                Minimum = 0,
                Maximum = sliceWidth - 1,
                Value = sliceWidth / 2,
                Width = 210,
                BackColor = UiTheme.NavyRaised,
                ForeColor = UiTheme.TextOnDark,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 0, 0, 10)
            };
            slicePosition.ValueChanged += (s, e) => gl.Invalidate();

            var slicePositionLabel = new Label
            {
                Text = "Position de la coupe",
                ForeColor = UiTheme.TextOnDark,
                Font = UiTheme.Font(8.5f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 2, 0, 4)
            };

            sliceButton = new Button
            {
                Dock = DockStyle.Fill,
                Text = "Extraire la coupe",
                AutoSize = false,
                Height = 44,
                Margin = Padding.Empty
            };
            UiTheme.StyleButton(sliceButton);
            sliceButton.Click += SliceButton_Click;

            slicePreview = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                BorderStyle = BorderStyle.None,
                BackColor = UiTheme.Canvas,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Visible = false
            };

            flowPanel.Controls.Add(controlsLabel);
            flowPanel.Controls.Add(clipLabel);
            flowPanel.Controls.Add(frontClipLabel);
            flowPanel.Controls.Add(frontClipTrackBar);
            flowPanel.Controls.Add(backClipLabel);
            flowPanel.Controls.Add(backClipTrackBar);
            flowPanel.Controls.Add(new Label
            {
                Text = "AFFICHAGE DU VOLUME",
                ForeColor = UiTheme.Accent,
                Font = UiTheme.Font(8f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 8, 0, 6)
            });
            flowPanel.Controls.Add(densityLabel);
            flowPanel.Controls.Add(densityTrackBar);
            flowPanel.Controls.Add(checkBox);
            flowPanel.Controls.Add(slicePositionLabel);
            flowPanel.Controls.Add(slicePosition);

            var buttonHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 12, 0, 4),
                Margin = Padding.Empty
            };
            buttonHost.Controls.Add(sliceButton);

            var sidebarLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            sidebarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            sidebarLayout.Controls.Add(flowPanel, 0, 0);
            sidebarLayout.Controls.Add(buttonHost, 0, 1);

            leftPanel.Controls.Add(sidebarLayout);
        }

        private void InitializeGLControl()
        {
            gl = new GLControl { Dock = DockStyle.Fill };
            gl.Resize += GLControl_Resize;
            gl.MouseDown += GL_MouseDown;
            gl.MouseUp += GL_MouseUp;
            gl.MouseMove += GL_MouseMove;
            gl.MouseWheel += GL_MouseWheel;
            gl.Focus();
        }

        private void InitializeProgressBar()
        {
            progressBar = new ProgressBar
            {
                Width = 300,
                Height = 23,
                Style = ProgressBarStyle.Continuous,
                Visible = false
            };

            progressLabel = new Label
            {
                Width = 300,
                Height = 30,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false,
                BackColor = UiTheme.CanvasRaised,
                ForeColor = UiTheme.TextOnDark,
                Font = UiTheme.Font(9f, FontStyle.Bold)
            };

            void PositionProgressOverlay()
            {
                progressBar.Location = new Point(
                    Math.Max(0, (viewportHost.ClientSize.Width - progressBar.Width) / 2),
                    Math.Max(40, (viewportHost.ClientSize.Height - progressBar.Height) / 2));
                progressLabel.Location = new Point(progressBar.Left, progressBar.Top - progressLabel.Height - 8);
            }

            PositionProgressOverlay();
            viewportHost.Resize += (sender, e) => PositionProgressOverlay();

            viewportHost.Controls.Add(progressBar);
            viewportHost.Controls.Add(progressLabel);
        }

        private void InitializeKeyboardControls()
        {
            this.KeyPreview = true;
            this.KeyDown += RenderDicomForm_KeyDown;
            this.KeyUp += RenderDicomForm_KeyUp;
            this.Activated += (s, e) => gl?.Focus();

            moveTimer = new System.Windows.Forms.Timer
            {
                Interval = 16
            };
            moveTimer.Tick += MoveTimer_Tick;
            moveTimer.Start();
        }

        private void ClipTrackBar_ValueChanged(object sender, EventArgs e)
        {
            if (frontClipTrackBar.Value + backClipTrackBar.Value >= ddm.GetTotalSlices())
            {
                if (sender == frontClipTrackBar)
                    frontClipTrackBar.Value = ddm.GetTotalSlices() - 1 - backClipTrackBar.Value;
                else
                    backClipTrackBar.Value = ddm.GetTotalSlices() - 1 - frontClipTrackBar.Value;
            }

            controlsLabel.Text = $"Contrôles:\n\n" +
                                 "ZQSD/WASD :\nDéplacement\n\n" +
                                 "E/C :\nMonter/Descendre\n\n" +
                                 "Souris :\nRotation\n\n" +
                                 "Molette :\nZoom\n\n" +
                                 "R :\nRéinitialiser la vue\n\n" +
                                 $"Couches avant: {frontClipTrackBar.Value}\n" +
                                 $"Couches arrière: {backClipTrackBar.Value}";

            render.SetClipPlanes(frontClipTrackBar.Value, backClipTrackBar.Value);
            gl.Invalidate();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            this.Shown += RenderDicomForm_Load;
        }

        private Bitmap RotateImage(Bitmap original)
        {
            var rotated = new Bitmap(original.Height, original.Width);
            using (Graphics g = Graphics.FromImage(rotated))
            {
                g.TranslateTransform(0, original.Width);
                g.RotateTransform(-90);
                g.DrawImage(original, 0, 0);
            }
            return rotated;
        }

        private void SaveSlice(Bitmap slice)
        {
            using (SaveFileDialog saveDialog = new SaveFileDialog())
            {
                saveDialog.Filter = "PNG Image|*.png|JPEG Image|*.jpg|Bitmap Image|*.bmp";
                saveDialog.Title = "Enregistrer l'image de coupe";
                saveDialog.DefaultExt = "png";

                if (saveDialog.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        slice.Save(saveDialog.FileName);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Impossible d'enregistrer la coupe : {ex.Message}",
                            "Enregistrement", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private async void SliceButton_Click(object sender, EventArgs e)
        {
            if (render != null)
            {
                try
                {
                    sliceButton.Enabled = false;
                    sliceButton.Text = "Extraction en cours…";
                    Cursor = Cursors.WaitCursor;

                    float normalizedPos = ((float)slicePosition.Value / (sliceWidth - 1)) - 0.5f;

                    Console.WriteLine($"Extracting slice at pixel row: {slicePosition.Value} (normalized: {normalizedPos})");
                    var slice = await Task.Run(() => render.ExtractSlice(normalizedPos));

                    if (slice != null)
                    {
                        if (slicePreview.Image != null)
                        {
                            var oldImage = slicePreview.Image;
                            slicePreview.Image = null;
                            oldImage.Dispose();
                        }

                        var rotatedSlice = RotateImage(slice);
                        slice.Dispose();

                        int maxPreviewWidth = Math.Min(420, Math.Max(240, viewportHost.ClientSize.Width / 3));
                        int maxPreviewHeight = Math.Min(420, Math.Max(200, viewportHost.ClientSize.Height / 2));
                        float previewScale = Math.Min(
                            (float)maxPreviewWidth / rotatedSlice.Width,
                            (float)maxPreviewHeight / rotatedSlice.Height);
                        previewScale = Math.Min(1f, previewScale);
                        slicePreview.Width = Math.Max(180, (int)(rotatedSlice.Width * previewScale)) + 12;
                        slicePreview.Height = Math.Max(140, (int)(rotatedSlice.Height * previewScale)) + 12;
                        slicePreview.Location = new Point(
                            viewportHost.ClientSize.Width - slicePreview.Width - 18,
                            18
                        );

                        slicePreview.Image = rotatedSlice;
                        slicePreview.Visible = true;
                        slicePreview.BringToFront();

                        slicePreview.ContextMenuStrip?.Dispose();
                        var saveMenu = new ContextMenuStrip();
                        var saveItem = new ToolStripMenuItem("Enregistrer la coupe…");
                        saveItem.Click += (s, args) =>
                        {
                            if (slicePreview.Image is Bitmap currentPreview)
                                SaveSlice(currentPreview);
                        };
                        saveMenu.Items.Add(saveItem);
                        slicePreview.ContextMenuStrip = saveMenu;
                    }
                    else
                    {
                        MessageBox.Show("Aucun point n'a été trouvé à la position sélectionnée.",
                            "Extraction", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Impossible d'extraire la coupe : {ex.Message}",
                        "Extraction", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    sliceButton.Enabled = true;
                    sliceButton.Text = "Extraire la coupe";
                    Cursor = Cursors.Default;
                }
            }
        }

        private async void RenderDicomForm_Load(object sender, EventArgs e)
        {
            Console.WriteLine("Loading 3D render...");
            ShowProgress(true);

            ddm.PauseCleanup();

            try
            {
                await Task.Run(() =>
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        InitializeOpenGL();
                        gl.Focus();
                    });

                    this.render = new Dicom3D(this.ddm, UpdateProgress);

                    this.Invoke((MethodInvoker)delegate
                    {
                        InitializeShaders();
                        render.InitializeGL();
                        gl.Paint += GLControl_Paint;
                        ShowProgress(false);
                        gl.Invalidate();
                        gl.Focus();
                    });
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Impossible d'initialiser le rendu 3D : {ex.Message}",
                    "Rendu 3D", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                ddm.ResumeCleanup();
            }
        }

        private void InitializeOpenGL()
        {
            gl.MakeCurrent();
            GL.ClearColor(UiTheme.Canvas);
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.Texture2D);
        }

        private void ShowProgress(bool visible)
        {
            progressBar.Visible = visible;
            progressLabel.Visible = visible;
            if (visible)
            {
                progressBar.Value = 0;
                progressBar.Maximum = 100;
                progressBar.BringToFront();
                progressLabel.BringToFront();
            }
        }

        private void UpdateProgress(ProcessingProgress progress)
        {
            this.Invoke((MethodInvoker)delegate
            {
                progressBar.Value = (int)progress.Percentage;
                progressLabel.Text = $"{progress.CurrentStep} — {progress.CurrentValue}/{progress.TotalValue} coupes ({progress.Percentage:F1} %)";
            });
        }

        private void RenderDicomForm_KeyDown(object sender, KeyEventArgs e)
        {
            pressedKeys.Add(e.KeyCode);
        }

        private void RenderDicomForm_KeyUp(object sender, KeyEventArgs e)
        {
            pressedKeys.Remove(e.KeyCode);
        }

        private void MoveTimer_Tick(object sender, EventArgs e)
        {
            bool moved = false;
            Vector3 viewDir = (cameraTarget - cameraPosition).Normalized();
            Vector3 right = Vector3.Cross(cameraUp, viewDir).Normalized();
            Vector3 up = Vector3.Cross(viewDir, right);

            if (pressedKeys.Contains(Keys.Z) || pressedKeys.Contains(Keys.W))
            {
                cameraPosition += viewDir * moveSpeed;
                cameraTarget += viewDir * moveSpeed;
                moved = true;
            }
            if (pressedKeys.Contains(Keys.S))
            {
                cameraPosition -= viewDir * moveSpeed;
                cameraTarget -= viewDir * moveSpeed;
                moved = true;
            }

            if (pressedKeys.Contains(Keys.Q) || pressedKeys.Contains(Keys.A))
            {
                cameraPosition += right * moveSpeed;
                cameraTarget += right * moveSpeed;
                moved = true;
            }
            if (pressedKeys.Contains(Keys.D))
            {
                cameraPosition -= right * moveSpeed;
                cameraTarget -= right * moveSpeed;
                moved = true;
            }

            if (pressedKeys.Contains(Keys.E))
            {
                cameraPosition += up * moveSpeed;
                cameraTarget += up * moveSpeed;
                moved = true;
            }
            if (pressedKeys.Contains(Keys.C))
            {
                cameraPosition -= up * moveSpeed;
                cameraTarget -= up * moveSpeed;
                moved = true;
            }

            if (pressedKeys.Contains(Keys.R))
            {
                ResetCamera();
                moved = true;
            }

            if (moved)
            {
                gl.Invalidate();
            }
        }

        private void ResetCamera()
        {
            cameraPosition = new Vector3(0, 0, 3f);
            cameraTarget = Vector3.Zero;
            cameraUp = Vector3.UnitY;
            rotationX = 0;
            rotationY = 0;
            zoom = 3.0f;
        }

        private void GL_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                isMouseDown = true;
                lastMousePos = e.Location;
            }
        }

        private void GL_MouseUp(object sender, MouseEventArgs e)
        {
            isMouseDown = false;
        }

        private void GL_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isMouseDown) return;

            float deltaX = -(e.X - lastMousePos.X) * 0.5f;
            float deltaY = (e.Y - lastMousePos.Y) * 0.5f;

            Vector3 viewDir = (cameraTarget - cameraPosition).Normalized();
            Vector3 right = Vector3.Cross(cameraUp, viewDir).Normalized();
            Vector3 up = Vector3.Cross(viewDir, right);

            Quaternion rotX = Quaternion.FromAxisAngle(up, MathHelper.DegreesToRadians(deltaX));
            Quaternion rotY = Quaternion.FromAxisAngle(right, MathHelper.DegreesToRadians(deltaY));
            Quaternion finalRotation = rotX * rotY;

            cameraPosition = Vector3.Transform(cameraPosition - cameraTarget, finalRotation) + cameraTarget;
            cameraUp = Vector3.Transform(cameraUp, finalRotation);

            lastMousePos = e.Location;
            gl.Invalidate();
        }

        private void GL_MouseWheel(object sender, MouseEventArgs e)
        {
            float zoomFactor = 1.0f - (e.Delta * 0.001f);
            Vector3 zoomDir = cameraPosition - cameraTarget;
            cameraPosition = cameraTarget + zoomDir * zoomFactor;
            gl.Invalidate();
        }

        private void InitializeShaders()
        {
            shaderProgram = CreateShaderProgram(vertexShaderSource, fragmentShaderSource);
            ColorShaderProgram = CreateShaderProgram(ColorVertexShader, ColorFragmentShader);
        }

        private int CreateShaderProgram(string vertexSource, string fragmentSource)
        {
            int vertexShader = GL.CreateShader(ShaderType.VertexShader);
            GL.ShaderSource(vertexShader, vertexSource);
            GL.CompileShader(vertexShader);

            int fragmentShader = GL.CreateShader(ShaderType.FragmentShader);
            GL.ShaderSource(fragmentShader, fragmentSource);
            GL.CompileShader(fragmentShader);

            int program = GL.CreateProgram();
            GL.AttachShader(program, vertexShader);
            GL.AttachShader(program, fragmentShader);
            GL.LinkProgram(program);

            GL.DeleteShader(vertexShader);
            GL.DeleteShader(fragmentShader);

            return program;
        }

        private void GLControl_Paint(object sender, PaintEventArgs e)
        {
            gl.MakeCurrent();
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            GL.UseProgram(shaderProgram);
            float aspect = (float)gl.ClientSize.Width / gl.ClientSize.Height;
            Matrix4 projection = Matrix4.CreatePerspectiveFieldOfView(MathHelper.PiOver4, aspect, 0.1f, 100f);
            Matrix4 view = Matrix4.LookAt(cameraPosition, cameraTarget, cameraUp);
            Matrix4 model = Matrix4.Identity;

            model *= Matrix4.CreateRotationX(MathHelper.DegreesToRadians(rotationX));
            model *= Matrix4.CreateRotationY(MathHelper.DegreesToRadians(rotationY));

            float scaleFactor = 1.0f;
            model *= Matrix4.CreateScale(scaleFactor);

            Vector3 centerOffset = new Vector3(0f, 0f, 0f);
            model *= Matrix4.CreateTranslation(centerOffset);

            int modelLoc = GL.GetUniformLocation(shaderProgram, "model");
            int viewLoc = GL.GetUniformLocation(shaderProgram, "view");
            int projLoc = GL.GetUniformLocation(shaderProgram, "projection");
            int densityLoc = GL.GetUniformLocation(shaderProgram, "densityThreshold");

            GL.UniformMatrix4(modelLoc, false, ref model);
            GL.UniformMatrix4(viewLoc, false, ref view);
            GL.UniformMatrix4(projLoc, false, ref projection);
            
            float densityVal = densityTrackBar != null ? densityTrackBar.Value / 100f : 0.15f;
            GL.Uniform1(densityLoc, densityVal);

            render.Render(shaderProgram, model, view, projection);
            
            DrawBoundingBox(model, view, projection);
            DrawSliceIndicator(model, view, projection);

            gl.SwapBuffers();
        }

        private void DrawBoundingBox(Matrix4 model, Matrix4 view, Matrix4 projection)
        {
            GL.UseProgram(ColorShaderProgram);

            GL.UniformMatrix4(GL.GetUniformLocation(ColorShaderProgram, "model"), false, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(ColorShaderProgram, "view"), false, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(ColorShaderProgram, "projection"), false, ref projection);
            GL.Uniform3(GL.GetUniformLocation(ColorShaderProgram, "color"), 1.0f, 0.0f, 0.0f);

            GL.Begin(PrimitiveType.Lines);

            GL.Vertex3(-0.5f, -0.5f, -0.5f); GL.Vertex3(0.5f, -0.5f, -0.5f);
            GL.Vertex3(0.5f, -0.5f, -0.5f); GL.Vertex3(0.5f, -0.5f, 0.5f);
            GL.Vertex3(0.5f, -0.5f, 0.5f); GL.Vertex3(-0.5f, -0.5f, 0.5f);
            GL.Vertex3(-0.5f, -0.5f, 0.5f); GL.Vertex3(-0.5f, -0.5f, -0.5f);

            GL.Vertex3(-0.5f, 0.5f, -0.5f); GL.Vertex3(0.5f, 0.5f, -0.5f);
            GL.Vertex3(0.5f, 0.5f, -0.5f); GL.Vertex3(0.5f, 0.5f, 0.5f);
            GL.Vertex3(0.5f, 0.5f, 0.5f); GL.Vertex3(-0.5f, 0.5f, 0.5f);
            GL.Vertex3(-0.5f, 0.5f, 0.5f); GL.Vertex3(-0.5f, 0.5f, -0.5f);

            GL.Vertex3(-0.5f, -0.5f, -0.5f); GL.Vertex3(-0.5f, 0.5f, -0.5f);
            GL.Vertex3(0.5f, -0.5f, -0.5f); GL.Vertex3(0.5f, 0.5f, -0.5f);
            GL.Vertex3(0.5f, -0.5f, 0.5f); GL.Vertex3(0.5f, 0.5f, 0.5f);
            GL.Vertex3(-0.5f, -0.5f, 0.5f); GL.Vertex3(-0.5f, 0.5f, 0.5f);

            GL.End();
            GL.UseProgram(shaderProgram);
        }

        private void DrawSliceIndicator(Matrix4 model, Matrix4 view, Matrix4 projection)
        {
            if (!checkBox.Checked) return;

            GL.UseProgram(ColorShaderProgram);

            float normalizedPos = ((float)slicePosition.Value / (sliceWidth - 1)) - 0.5f;

            Matrix4 sliceModel = model * Matrix4.CreateTranslation(normalizedPos, 0, 0);

            GL.UniformMatrix4(GL.GetUniformLocation(ColorShaderProgram, "model"), false, ref sliceModel);
            GL.UniformMatrix4(GL.GetUniformLocation(ColorShaderProgram, "view"), false, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(ColorShaderProgram, "projection"), false, ref projection);

            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.Uniform3(GL.GetUniformLocation(ColorShaderProgram, "color"), 1.0f, 0.0f, 0.0f);

            GL.Begin(PrimitiveType.Quads);
            for (int i = 0; i < sliceIndicatorVertices.Length; i += 3)
            {
                GL.Vertex3(
                    sliceIndicatorVertices[i],
                    sliceIndicatorVertices[i + 1],
                    sliceIndicatorVertices[i + 2]
                );
            }
            GL.End();

            GL.Disable(EnableCap.Blend);
            GL.UseProgram(shaderProgram);
        }

        private void GLControl_Resize(object sender, EventArgs e)
        {
            if (gl == null) return;

            gl.MakeCurrent();
            GL.Viewport(0, 0, gl.ClientSize.Width, gl.ClientSize.Height);
        }
    }
}
