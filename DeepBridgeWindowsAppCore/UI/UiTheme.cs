using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeepBridgeWindowsApp
{
    internal enum UiButtonStyle
    {
        Primary,
        Secondary,
        Success,
        Subtle,
        Dark
    }

    internal static class UiTheme
    {
        public static readonly Color AppBackground = Color.FromArgb(244, 247, 251);
        public static readonly Color Surface = Color.White;
        public static readonly Color SurfaceMuted = Color.FromArgb(237, 242, 247);
        public static readonly Color Border = Color.FromArgb(216, 226, 236);

        public static readonly Color Navy = Color.FromArgb(15, 39, 66);
        public static readonly Color NavyRaised = Color.FromArgb(24, 55, 84);
        public static readonly Color Canvas = Color.FromArgb(7, 17, 31);
        public static readonly Color CanvasRaised = Color.FromArgb(14, 29, 47);

        public static readonly Color Primary = Color.FromArgb(22, 111, 142);
        public static readonly Color PrimaryHover = Color.FromArgb(17, 91, 117);
        public static readonly Color Accent = Color.FromArgb(20, 154, 147);

        public static readonly Color TextPrimary = Color.FromArgb(22, 37, 56);
        public static readonly Color TextSecondary = Color.FromArgb(71, 88, 109);
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        public static readonly Color TextOnDark = Color.FromArgb(241, 246, 252);
        public static readonly Color TextMutedOnDark = Color.FromArgb(166, 187, 208);

        public static readonly Color Success = Color.FromArgb(31, 138, 112);
        public static readonly Color Warning = Color.FromArgb(190, 118, 20);
        public static readonly Color Danger = Color.FromArgb(190, 61, 61);

        public static Font Font(float size = 9f, FontStyle style = FontStyle.Regular)
            => new Font("Segoe UI", size, style, GraphicsUnit.Point);

        public static void ConfigureForm(Form form)
        {
            form.BackColor = AppBackground;
            form.ForeColor = TextPrimary;
            form.Font = Font();
            form.AutoScaleMode = AutoScaleMode.Dpi;
        }

        public static Panel CreateCard(Padding? padding = null, int radius = 12)
        {
            var panel = new Panel
            {
                BackColor = Surface,
                Padding = padding ?? new Padding(18),
                Margin = new Padding(0)
            };

            AddRoundedBorder(panel, radius);
            return panel;
        }

        public static void AddRoundedBorder(Control control, int radius = 12)
        {
            void UpdateRegion()
            {
                if (control.Width <= 1 || control.Height <= 1)
                    return;

                using var path = CreateRoundedPath(control.ClientRectangle, radius);
                var previousRegion = control.Region;
                control.Region = new Region(path);
                previousRegion?.Dispose();
            }

            control.Resize += (_, _) => UpdateRegion();
            control.Paint += (_, e) =>
            {
                if (control.Width <= 1 || control.Height <= 1)
                    return;

                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var borderBounds = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
                using var path = CreateRoundedPath(borderBounds, radius);
                using var pen = new Pen(Border, 1f);
                e.Graphics.DrawPath(pen, path);
            };
            UpdateRegion();
        }

        public static void StyleButton(Button button, UiButtonStyle style = UiButtonStyle.Primary)
        {
            Color background;
            Color hover;
            Color foreground;
            Color border;

            switch (style)
            {
                case UiButtonStyle.Success:
                    background = Success;
                    hover = Color.FromArgb(24, 113, 91);
                    foreground = Color.White;
                    border = Success;
                    break;
                case UiButtonStyle.Secondary:
                    background = Surface;
                    hover = SurfaceMuted;
                    foreground = Primary;
                    border = Border;
                    break;
                case UiButtonStyle.Subtle:
                    background = SurfaceMuted;
                    hover = Color.FromArgb(226, 234, 243);
                    foreground = TextSecondary;
                    border = SurfaceMuted;
                    break;
                case UiButtonStyle.Dark:
                    background = NavyRaised;
                    hover = Color.FromArgb(33, 70, 104);
                    foreground = TextOnDark;
                    border = Color.FromArgb(55, 87, 116);
                    break;
                default:
                    background = Primary;
                    hover = PrimaryHover;
                    foreground = Color.White;
                    border = Primary;
                    break;
            }

            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = border;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = hover;
            button.BackColor = background;
            button.ForeColor = foreground;
            button.Font = Font(9.25f, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.Padding = new Padding(12, 0, 12, 1);
            void ApplyEnabledState()
            {
                if (button.Enabled)
                {
                    button.BackColor = background;
                    button.ForeColor = foreground;
                    button.FlatAppearance.BorderColor = border;
                    button.Cursor = Cursors.Hand;
                }
                else
                {
                    button.BackColor = SurfaceMuted;
                    button.ForeColor = TextMuted;
                    button.FlatAppearance.BorderColor = Border;
                    button.Cursor = Cursors.Default;
                }
            }

            button.EnabledChanged += (_, _) => ApplyEnabledState();
            ApplyEnabledState();
            AddRoundedBorder(button, 8);
        }

        public static void StyleTextBox(TextBox textBox)
        {
            textBox.BackColor = Surface;
            textBox.ForeColor = TextPrimary;
            textBox.BorderStyle = BorderStyle.FixedSingle;
            textBox.Font = Font(9.5f);
        }

        public static void StyleComboBox(ComboBox comboBox)
        {
            comboBox.BackColor = Surface;
            comboBox.ForeColor = TextPrimary;
            comboBox.FlatStyle = FlatStyle.Flat;
            comboBox.Font = Font(9f);
        }

        public static Label CreateEyebrow(string text, bool onDark = false)
        {
            return new Label
            {
                Text = text.ToUpperInvariant(),
                AutoSize = true,
                Font = Font(8f, FontStyle.Bold),
                ForeColor = onDark ? TextMutedOnDark : Primary,
                Margin = new Padding(0)
            };
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int diameter = Math.Max(2, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
            var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
