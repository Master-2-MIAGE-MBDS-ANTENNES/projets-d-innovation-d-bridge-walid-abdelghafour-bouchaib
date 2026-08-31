import re
import os

filepath = r"DeepBridgeWindowsAppCore\ClinicalReportForm.cs"
with open(filepath, "r", encoding="utf-8") as f:
    content = f.read()

new_colors = """        private static readonly Color ColorBackground  = Color.FromArgb(245, 247, 250);
        private static readonly Color ColorSurface     = Color.White;
        private static readonly Color ColorBorder      = Color.FromArgb(220, 224, 230);
        private static readonly Color ColorAccentBlue  = Color.FromArgb(0, 102, 204);
        private static readonly Color ColorGreen       = Color.FromArgb(34, 160, 94);
        private static readonly Color ColorOrange      = Color.FromArgb(220, 110, 20);
        private static readonly Color ColorRed         = Color.FromArgb(210, 40, 40);
        private static readonly Color ColorTextPrimary = Color.FromArgb(30, 35, 45);
        private static readonly Color ColorTextMuted   = Color.FromArgb(100, 110, 125);
        private static readonly Color ColorStenosisMild     = Color.FromArgb(34, 160, 94);
        private static readonly Color ColorStenosisModerate = Color.FromArgb(230, 140, 0);
        private static readonly Color ColorStenosisSevere   = Color.FromArgb(210, 40, 40);
        private static readonly Color ColorStenosisOcclusion = Color.FromArgb(100, 10, 10);"""

content = re.sub(r'private static readonly Color ColorBackground.*?ColorStenosisOcclusion = Color.FromArgb\(120, 20, 20\);', new_colors, content, flags=re.DOTALL)

content = content.replace("layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));", "layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));")
content = content.replace("layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));", "layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));")
content = content.replace("layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 200));", "layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));")
content = content.replace("layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));", "layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));")
content = content.replace("layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));", "layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));")

content = content.replace("CreateCard(Color.FromArgb(32, 38, 58))", "CreateCard(ColorSurface)")
content = content.replace("CreateCard(Color.FromArgb(25, 30, 50))", "CreateCard(ColorBackground)")
content = content.replace("CreateCard(Color.FromArgb(28, 34, 55))", "CreateCard(ColorSurface)")

content = content.replace("layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));", "layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));")
content = content.replace("layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 20));", "layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));")
content = content.replace("layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));\r\n            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));\r\n            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));", "layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));\r\n            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));\r\n            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));")

content = content.replace("var p = new Panel\r\n            {", "var p = new Panel\r\n            {\r\n                AutoSize = true,\r\n                AutoSizeMode = AutoSizeMode.GrowAndShrink,")
content = content.replace("var card = CreateCard(ColorSurface);\r\n            card.Dock    = DockStyle.Fill;", "var card = CreateCard(ColorSurface);\r\n            card.Dock    = DockStyle.Fill;\r\n            card.AutoSize = true;\r\n            card.AutoSizeMode = AutoSizeMode.GrowAndShrink;")

content = content.replace("ScrollBars = RichTextBoxScrollBars.Vertical,", "ScrollBars = RichTextBoxScrollBars.Vertical,\r\n                MinimumSize = new Size(0, 150),")
content = content.replace("BackColor = Color.FromArgb(20, 26, 42),", "BackColor = ColorBackground,")

with open(filepath, "w", encoding="utf-8") as f:
    f.write(content)

print("Refactoring complete.")
