using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace ZipMate
{
    public static class UiTheme
    {
        public static readonly Color Ink = Color.FromArgb(26, 39, 61);
        public static readonly Color Muted = Color.FromArgb(91, 108, 134);
        public static readonly Color Subtle = Color.FromArgb(135, 150, 173);
        public static readonly Color Bg = Color.FromArgb(244, 247, 252);
        public static readonly Color Panel = Color.White;
        public static readonly Color Border = Color.FromArgb(216, 226, 241);
        public static readonly Color BorderSoft = Color.FromArgb(233, 239, 248);
        public static readonly Color Accent = Color.FromArgb(23, 105, 224);
        public static readonly Color AccentHover = Color.FromArgb(15, 88, 199);
        public static readonly Color AccentSoft = Color.FromArgb(231, 241, 255);
        public static readonly Color AccentTint = Color.FromArgb(244, 249, 255);
        public static readonly Color Teal = Color.FromArgb(16, 160, 154);
        public static readonly Color HeaderTop = Color.FromArgb(9, 40, 91);
        public static readonly Color HeaderBottom = Color.FromArgb(23, 99, 198);
        public static readonly Color Good = Color.FromArgb(22, 145, 88);
        public static readonly Color GoodSoft = Color.FromArgb(232, 248, 239);
        public static readonly Color Warn = Color.FromArgb(183, 104, 4);
        public static readonly Color WarnSoft = Color.FromArgb(255, 246, 229);
        public static readonly Color Danger = Color.FromArgb(207, 57, 64);
        public static readonly Color DangerSoft = Color.FromArgb(253, 235, 237);
        public static readonly Color RowAlt = Color.FromArgb(248, 251, 255);

        public static readonly Font Body;
        public static readonly Font Small;
        public static readonly Font BodyBold;
        public static readonly Font H1;
        public static readonly Font H2;
        public static readonly Font Brand;
        public static readonly Font Mono;

        static UiTheme()
        {
            string family = "Microsoft YaHei UI";
            try
            {
                using (InstalledFontCollection fc = new InstalledFontCollection())
                {
                    string[] names = fc.Families.Select(delegate(FontFamily f) { return f.Name; }).ToArray();
                    if (!names.Contains(family))
                    {
                        if (names.Contains("Microsoft YaHei")) family = "Microsoft YaHei";
                        else if (names.Contains("Segoe UI")) family = "Segoe UI";
                    }
                }
            }
            catch (Exception)
            {
            }
            Body = new Font(family, 9F, FontStyle.Regular, GraphicsUnit.Point);
            Small = new Font(family, 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            BodyBold = new Font(family, 9F, FontStyle.Bold, GraphicsUnit.Point);
            H2 = new Font(family, 11.5F, FontStyle.Bold, GraphicsUnit.Point);
            H1 = new Font(family, 15F, FontStyle.Bold, GraphicsUnit.Point);
            Brand = new Font(family, 16F, FontStyle.Bold, GraphicsUnit.Point);
            try { Mono = new Font("Consolas", 8.5F, FontStyle.Regular, GraphicsUnit.Point); }
            catch (Exception) { Mono = new Font(family, 8.5F, FontStyle.Regular, GraphicsUnit.Point); }
        }

        public static Color Blend(Color a, Color b, float amountB)
        {
            amountB = Math.Max(0f, Math.Min(1f, amountB));
            return Color.FromArgb(
                (int)Math.Round(a.A * (1 - amountB) + b.A * amountB),
                (int)Math.Round(a.R * (1 - amountB) + b.R * amountB),
                (int)Math.Round(a.G * (1 - amountB) + b.G * amountB),
                (int)Math.Round(a.B * (1 - amountB) + b.B * amountB));
        }
    }

    public static class Ui
    {
        public static void Prepare(Form form)
        {
            form.Font = UiTheme.Body;
            form.BackColor = UiTheme.Bg;
            form.ForeColor = UiTheme.Ink;
            form.AutoScaleMode = AutoScaleMode.Dpi;
            try { form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }
            SetDoubleBuffered(form);
        }

        public static void PrepareDialog(Form form)
        {
            Prepare(form);
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.MaximizeBox = false;
            form.MinimizeBox = false;
            form.ShowInTaskbar = false;
            form.StartPosition = FormStartPosition.CenterParent;
        }

        public static void SetDoubleBuffered(Control control)
        {
            try
            {
                PropertyInfo pi = typeof(Control).GetProperty("DoubleBuffered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (pi != null) pi.SetValue(control, true, null);
            }
            catch (Exception)
            {
            }
        }

        public static void ApplyExplorerTheme(Control control)
        {
            try
            {
                if (control.IsHandleCreated) Native.SetWindowTheme(control.Handle, "Explorer", null);
            }
            catch (Exception)
            {
            }
        }

        public static Label Label(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.AutoSize = true;
            l.UseMnemonic = false;
            return l;
        }

        public static Button PrimaryButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.MinimumSize = new Size(92, 34);
            b.Padding = new Padding(12, 0, 12, 0);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = UiTheme.Accent;
            b.ForeColor = Color.White;
            b.Font = UiTheme.BodyBold;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.MouseEnter += delegate(object s, EventArgs e) { b.BackColor = UiTheme.AccentHover; };
            b.MouseLeave += delegate(object s, EventArgs e) { b.BackColor = UiTheme.Accent; };
            return b;
        }

        public static Button SecondaryButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.MinimumSize = new Size(88, 34);
            b.Padding = new Padding(12, 0, 12, 0);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = UiTheme.Border;
            b.FlatAppearance.MouseOverBackColor = UiTheme.AccentSoft;
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(214, 231, 255);
            b.BackColor = Color.White;
            b.ForeColor = UiTheme.Ink;
            b.Font = UiTheme.Body;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        public static Button ToolbarButton(string text, string iconKind, EventHandler onClick)
        {
            Button b = new Button();
            b.Text = text;
            b.Image = IconPainter.Draw(iconKind, 32);
            b.ImageAlign = ContentAlignment.TopCenter;
            b.TextAlign = ContentAlignment.BottomCenter;
            b.TextImageRelation = TextImageRelation.ImageAboveText;
            b.Size = new Size(82, 66);
            b.Margin = new Padding(1, 3, 1, 3);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = UiTheme.AccentSoft;
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(211, 230, 255);
            b.BackColor = Color.White;
            b.ForeColor = UiTheme.Ink;
            b.Font = UiTheme.Body;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.TabStop = true;
            b.Padding = new Padding(2, 5, 2, 3);
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static Button IconButton(string iconKind, string tooltip, EventHandler onClick, int size)
        {
            Button b = new Button();
            b.Image = IconPainter.Draw(iconKind, size - 10);
            b.Size = new Size(size, size);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = UiTheme.AccentSoft;
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(211, 230, 255);
            b.BackColor = Color.Transparent;
            b.Cursor = Cursors.Hand;
            b.TabStop = true;
            b.ImageAlign = ContentAlignment.MiddleCenter;
            b.UseVisualStyleBackColor = false;
            b.Margin = new Padding(2);
            if (tooltip != null) new ToolTip().SetToolTip(b, tooltip);
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static Button SmallButton(string text)
        {
            Button b = SecondaryButton(text);
            b.AutoSize = false;
            b.Size = new Size(70, 28);
            b.MinimumSize = new Size(0, 0);
            b.Padding = new Padding(5, 0, 5, 0);
            b.Font = UiTheme.Small;
            return b;
        }

        public static void StyleLink(LinkLabel link, string text, LinkLabelLinkClickedEventHandler click)
        {
            link.Text = text;
            link.AutoSize = true;
            link.Font = UiTheme.Body;
            link.LinkBehavior = LinkBehavior.HoverUnderline;
            link.LinkColor = Color.FromArgb(208, 229, 255);
            link.ActiveLinkColor = Color.White;
            link.VisitedLinkColor = Color.FromArgb(208, 229, 255);
            link.BackColor = Color.Transparent;
            link.TabStop = true;
            if (click != null) link.LinkClicked += click;
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 0) return "";
            if (bytes < 1024) return bytes.ToString("N0") + " B";
            double value = bytes;
            string[] units = { "KB", "MB", "GB", "TB", "PB" };
            int unit = -1;
            do
            {
                value /= 1024.0;
                unit++;
            } while (value >= 1024.0 && unit < units.Length - 1);
            if (value >= 100) return value.ToString("0") + " " + units[unit];
            if (value >= 10) return value.ToString("0.0") + " " + units[unit];
            return value.ToString("0.00") + " " + units[unit];
        }

        public static void OpenInExplorer(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder)) return;
            try { Process.Start("explorer.exe", "\"" + folder + "\""); }
            catch (Exception ex) { AppPaths.LogException("打开资源管理器", ex); }
        }

        public static void SelectInExplorer(string file)
        {
            if (string.IsNullOrEmpty(file) || !System.IO.File.Exists(file)) return;
            try { Process.Start("explorer.exe", "/select,\"" + file + "\""); }
            catch (Exception ex) { AppPaths.LogException("定位资源管理器", ex); }
        }

        public static void StartFile(string path)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = path;
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        public static string Ellipsize(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.Length <= max) return text;
            return text.Substring(0, Math.Max(1, max - 1)) + "…";
        }
    }

    public static class IconPainter
    {
        public static Bitmap Draw(string kind, int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float scale = size / 32f;
                g.ScaleTransform(scale, scale);
                DrawGlyph(g, kind ?? "file_generic");
            }
            return bmp;
        }

        private static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void FillRound(Graphics g, RectangleF r, float radius, Color color)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(color)) g.FillPath(b, p);
        }

        private static void FillRoundGradient(Graphics g, RectangleF r, float radius, Color c1, Color c2, LinearGradientMode mode)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (LinearGradientBrush b = new LinearGradientBrush(r, c1, c2, mode)) g.FillPath(b, p);
        }

        private static void StrokeRound(Graphics g, RectangleF r, float radius, Color color, float width)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (Pen pen = new Pen(color, width)) g.DrawPath(pen, p);
        }

        private static Pen RoundPen(Color color, float width)
        {
            Pen p = new Pen(color, width);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        private static void Star(Graphics g, float cx, float cy, float outer, float inner, int points, Color color)
        {
            PointF[] pts = new PointF[points * 2];
            for (int i = 0; i < pts.Length; i++)
            {
                double angle = -Math.PI / 2 + i * Math.PI / points;
                float r = i % 2 == 0 ? outer : inner;
                pts[i] = new PointF(cx + (float)Math.Cos(angle) * r, cy + (float)Math.Sin(angle) * r);
            }
            using (SolidBrush b = new SolidBrush(color)) g.FillPolygon(b, pts);
        }

        private static void DrawFolder(Graphics g, float x, float y, float w, float h, Color baseColor)
        {
            Color dark = UiTheme.Blend(baseColor, Color.FromArgb(95, 68, 20), 0.32f);
            Color light = UiTheme.Blend(baseColor, Color.White, 0.28f);
            FillRound(g, new RectangleF(x + 1, y + 3, w * 0.42f, h * 0.30f), 2f,
                UiTheme.Blend(baseColor, Color.Black, 0.10f));
            FillRoundGradient(g, new RectangleF(x, y + h * 0.22f, w, h * 0.78f), 3.5f, light, baseColor, LinearGradientMode.Vertical);
            FillRound(g, new RectangleF(x + 0.5f, y + h * 0.42f, w - 1f, h * 0.55f), 3.2f, light);
            using (Pen p = RoundPen(UiTheme.Blend(dark, Color.Transparent, 0.35f), 0.9f))
                g.DrawLine(p, x + 2.5f, y + h * 0.43f, x + w - 2.5f, y + h * 0.43f);
        }

        private static void DrawArchiveBox(Graphics g, float x, float y, float w, float h)
        {
            Color blue1 = Color.FromArgb(78, 144, 250);
            Color blue2 = Color.FromArgb(32, 91, 209);
            FillRoundGradient(g, new RectangleF(x, y, w, h), w * 0.20f, blue1, blue2, LinearGradientMode.Vertical);
            FillRound(g, new RectangleF(x + 1.4f, y + 1.2f, w - 2.8f, h * 0.24f), w * 0.16f, Color.FromArgb(112, 171, 255));
            float zw = w * 0.27f;
            float zx = x + (w - zw) / 2f;
            float zy = y + h * 0.20f;
            float zh = h * 0.70f;
            FillRoundGradient(g, new RectangleF(zx, zy, zw, zh), zw * 0.28f,
                Color.FromArgb(255, 218, 121), Color.FromArgb(243, 157, 49), LinearGradientMode.Vertical);
            using (Pen tooth = new Pen(Color.FromArgb(255, 245, 205), 1.4f))
            {
                for (float yy = zy + zh * 0.14f; yy < zy + zh * 0.86f; yy += zh * 0.16f)
                {
                    g.DrawLine(tooth, zx + zw * 0.16f, yy, zx + zw * 0.52f, yy);
                    g.DrawLine(tooth, zx + zw * 0.52f, yy + zh * 0.08f, zx + zw * 0.86f, yy + zh * 0.08f);
                }
            }
            FillRound(g, new RectangleF(zx - zw * 0.16f, zy - zh * 0.07f, zw * 1.32f, zh * 0.17f),
                zw * 0.14f, Color.FromArgb(255, 235, 171));
            FillRound(g, new RectangleF(zx + zw * 0.33f, zy + zh * 0.10f, zw * 0.34f, zh * 0.27f),
                zw * 0.12f, Color.FromArgb(255, 191, 76));
        }

        private static void DrawArrow(Graphics g, PointF[] triangle, PointF[] stem, Color color, float width)
        {
            using (SolidBrush b = new SolidBrush(color)) g.FillPolygon(b, triangle);
            using (Pen p = RoundPen(color, width)) g.DrawLines(p, stem);
        }

        private static void DrawPage(Graphics g, Color accent, string symbol)
        {
            RectangleF page = new RectangleF(6.2f, 3.2f, 20.2f, 25.6f);
            FillRoundGradient(g, page, 2.8f, Color.White, UiTheme.Blend(Color.White, accent, 0.11f), LinearGradientMode.Vertical);
            StrokeRound(g, page, 2.8f, UiTheme.Blend(accent, Color.White, 0.42f), 1.25f);
            using (SolidBrush fold = new SolidBrush(UiTheme.Blend(accent, Color.White, 0.55f)))
                g.FillPolygon(fold, new PointF[] { new PointF(20.3f, 3.2f), new PointF(26.4f, 3.2f), new PointF(26.4f, 9.3f) });
            using (Pen foldPen = RoundPen(UiTheme.Blend(accent, Color.White, 0.25f), 1.1f))
                g.DrawLine(foldPen, 20.3f, 3.6f, 20.3f, 9.3f);
            Color dark = UiTheme.Blend(accent, Color.FromArgb(20, 35, 65), 0.26f);
            Color light = UiTheme.Blend(accent, Color.White, 0.60f);
            if (symbol == "text")
            {
                using (Pen p = RoundPen(accent, 1.6f))
                {
                    g.DrawLine(p, 10.5f, 13.5f, 23f, 13.5f);
                    g.DrawLine(p, 10.5f, 18f, 22f, 18f);
                    g.DrawLine(p, 10.5f, 22.5f, 18f, 22.5f);
                }
            }
            else if (symbol == "image")
            {
                using (SolidBrush sun = new SolidBrush(Color.FromArgb(247, 176, 60))) g.FillEllipse(sun, 19.4f, 10.8f, 4f, 4f);
                using (SolidBrush b = new SolidBrush(accent))
                    g.FillPolygon(b, new PointF[] { new PointF(9.6f, 24.5f), new PointF(15.2f, 15.5f), new PointF(19.6f, 21.6f), new PointF(22.4f, 18.2f), new PointF(25f, 24.5f) });
            }
            else if (symbol == "audio")
            {
                using (Pen p = RoundPen(dark, 1.8f))
                {
                    g.DrawLine(p, 16.3f, 23.0f, 16.3f, 11.8f);
                    g.DrawLine(p, 16.3f, 11.8f, 23.8f, 10.2f);
                    g.DrawLine(p, 23.8f, 10.2f, 23.8f, 20.0f);
                }
                using (SolidBrush b = new SolidBrush(accent)) { g.FillEllipse(b, 10.6f, 21.4f, 6.2f, 4.5f); g.FillEllipse(b, 18.1f, 18.9f, 6.2f, 4.5f); }
            }
            else if (symbol == "video")
            {
                FillRoundGradient(g, new RectangleF(9.3f, 11.5f, 15.2f, 14f), 3f, UiTheme.Blend(accent, Color.White, 0.15f), accent, LinearGradientMode.Vertical);
                using (SolidBrush b = new SolidBrush(Color.White))
                    g.FillPolygon(b, new PointF[] { new PointF(14.4f, 14.7f), new PointF(20.4f, 18.5f), new PointF(14.4f, 22.3f) });
            }
            else if (symbol == "pdf")
            {
                FillRound(g, new RectangleF(8.6f, 18.5f, 16.6f, 7f), 1.4f, accent);
                using (SolidBrush b = new SolidBrush(Color.White))
                using (Font f = new Font("Segoe UI", 5.4f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("PDF", f, b, new RectangleF(8.6f, 18.1f, 16.6f, 7f), sf);
                    sf.Dispose();
                }
            }
            else if (symbol == "doc")
            {
                using (SolidBrush b = new SolidBrush(accent)) g.FillRectangle(b, 10f, 11.4f, 9.5f, 2.3f);
                using (Pen p = RoundPen(light, 1.6f))
                {
                    g.DrawLine(p, 10f, 17f, 24f, 17f);
                    g.DrawLine(p, 10f, 21f, 24f, 21f);
                    g.DrawLine(p, 10f, 25f, 19f, 25f);
                }
            }
            else if (symbol == "sheet")
            {
                FillRound(g, new RectangleF(9.2f, 10.6f, 15.6f, 15.6f), 2f, UiTheme.Blend(accent, Color.White, 0.25f));
                using (Pen p = new Pen(Color.White, 1.25f))
                {
                    for (int k = 1; k < 3; k++)
                    {
                        g.DrawLine(p, 9.2f, 10.6f + k * 5.2f, 24.8f, 10.6f + k * 5.2f);
                        g.DrawLine(p, 9.2f + k * 5.2f, 10.6f, 9.2f + k * 5.2f, 26.2f);
                    }
                }
            }
            else if (symbol == "code")
            {
                using (Pen p = RoundPen(accent, 1.9f))
                {
                    g.DrawLines(p, new PointF[] { new PointF(12.5f, 13.2f), new PointF(8.6f, 18f), new PointF(12.5f, 22.8f) });
                    g.DrawLines(p, new PointF[] { new PointF(19.5f, 13.2f), new PointF(23.4f, 18f), new PointF(19.5f, 22.8f) });
                    g.DrawLine(p, 18f, 11f, 14f, 25f);
                }
            }
            else if (symbol == "exe")
            {
                FillRound(g, new RectangleF(9.2f, 11.5f, 15.6f, 13.6f), 2.3f, accent);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(175, 215, 255))) g.FillRectangle(b, 10.4f, 13.4f, 13.2f, 2.5f);
                using (SolidBrush b = new SolidBrush(Color.White)) { g.FillRectangle(b, 11.4f, 18.2f, 3f, 1.9f); g.FillRectangle(b, 15.6f, 18.2f, 3f, 1.9f); g.FillRectangle(b, 11.4f, 21.2f, 7.2f, 1.8f); }
            }
            else if (symbol == "archive")
            {
                FillRoundGradient(g, new RectangleF(10.3f, 9.8f, 12.8f, 16.2f), 2.6f,
                    Color.FromArgb(255, 206, 104), Color.FromArgb(238, 149, 38), LinearGradientMode.Vertical);
                using (Pen p = new Pen(Color.FromArgb(255, 248, 219), 1.3f))
                {
                    g.DrawLine(p, 15.8f, 11.6f, 15.8f, 24f);
                    for (int k = 0; k < 5; k++) g.DrawLine(p, 14.1f, 13.4f + k * 2.3f, 17.5f, 13.4f + k * 2.3f);
                }
            }
            else
            {
                using (SolidBrush b = new SolidBrush(light)) g.FillEllipse(b, 11f, 15f, 3f, 3f);
                using (Pen p = RoundPen(accent, 1.5f))
                {
                    g.DrawLine(p, 16f, 16.5f, 23f, 16.5f);
                    g.DrawLine(p, 16f, 21f, 21.5f, 21f);
                }
            }
        }

        private static void DrawGlyph(Graphics g, string kind)
        {
            Color gold = Color.FromArgb(255, 194, 64);
            switch (kind)
            {
                case "folder":
                    DrawFolder(g, 2f, 8f, 28f, 20f, gold);
                    break;
                case "archive":
                    DrawArchiveBox(g, 4.2f, 4f, 23.6f, 24.8f);
                    break;
                case "add":
                    DrawFolder(g, 1.5f, 8f, 27f, 19f, gold);
                    using (SolidBrush white = new SolidBrush(Color.White)) g.FillEllipse(white, 17.5f, 17.5f, 14f, 14f);
                    using (SolidBrush green = new SolidBrush(Color.FromArgb(23, 164, 100))) g.FillEllipse(green, 19f, 19f, 11f, 11f);
                    using (Pen p = RoundPen(Color.White, 2.1f)) { g.DrawLine(p, 24.5f, 21.5f, 24.5f, 27.5f); g.DrawLine(p, 21.5f, 24.5f, 27.5f, 24.5f); }
                    break;
                case "extract_to":
                    DrawFolder(g, 1.8f, 10.5f, 24f, 17.5f, gold);
                    DrawArrow(g, new PointF[] { new PointF(24f, 2.8f), new PointF(30.5f, 11.8f), new PointF(20f, 11.8f) },
                        new PointF[] { new PointF(25f, 20f), new PointF(25f, 8.6f) }, Color.FromArgb(30, 116, 232), 2.9f);
                    break;
                case "extract_here":
                    DrawFolder(g, 2.3f, 8.8f, 27.4f, 19.4f, gold);
                    using (SolidBrush green = new SolidBrush(Color.FromArgb(23, 164, 100))) g.FillEllipse(green, 17f, 15f, 15f, 15f);
                    using (Pen p = RoundPen(Color.White, 2.2f))
                    {
                        g.DrawLine(p, 24.5f, 18.3f, 24.5f, 26f);
                        g.DrawLines(p, new PointF[] { new PointF(20.7f, 22.6f), new PointF(24.5f, 26.5f), new PointF(28.3f, 22.6f) });
                    }
                    break;
                case "test":
                    FillRoundGradient(g, new RectangleF(4.5f, 3.5f, 23f, 25f), 9f, Color.FromArgb(77, 204, 149), Color.FromArgb(17, 135, 94), LinearGradientMode.Vertical);
                    using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, 7.5f, 7.5f, 17f, 17f);
                    using (Pen p = RoundPen(Color.FromArgb(18, 143, 92), 2.7f)) g.DrawLines(p, new PointF[] { new PointF(11.2f, 16f), new PointF(14.6f, 19.4f), new PointF(21f, 12.4f) });
                    break;
                case "view":
                    using (GraphicsPath eye = new GraphicsPath())
                    {
                        eye.AddBezier(2.5f, 16f, 7f, 8.8f, 12f, 6.2f, 16f, 6.2f);
                        eye.AddBezier(16f, 6.2f, 20f, 6.2f, 25f, 8.8f, 29.5f, 16f);
                        eye.AddBezier(29.5f, 16f, 25f, 23.2f, 20f, 25.8f, 16f, 25.8f);
                        eye.AddBezier(16f, 25.8f, 12f, 25.8f, 7f, 23.2f, 2.5f, 16f);
                        eye.CloseFigure();
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(224, 241, 255))) g.FillPath(b, eye);
                        using (Pen p = RoundPen(Color.FromArgb(37, 110, 207), 2.2f)) g.DrawPath(p, eye);
                    }
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(26, 106, 214))) g.FillEllipse(b, 10.4f, 10.4f, 11.2f, 11.2f);
                    using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, 12.4f, 12.4f, 7.2f, 7.2f);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(22, 83, 164))) g.FillEllipse(b, 14.2f, 14.2f, 3.6f, 3.6f);
                    using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, 12.9f, 12.7f, 1.8f, 1.8f);
                    break;
                case "delete":
                    FillRoundGradient(g, new RectangleF(8.5f, 11.5f, 15f, 17.2f), 2.8f, Color.FromArgb(239, 87, 93), Color.FromArgb(194, 48, 57), LinearGradientMode.Vertical);
                    FillRound(g, new RectangleF(5f, 8.2f, 22f, 4.2f), 2f, Color.FromArgb(160, 37, 46));
                    FillRound(g, new RectangleF(12f, 4.4f, 8f, 5f), 2f, Color.FromArgb(160, 37, 46));
                    using (Pen p = RoundPen(Color.FromArgb(255, 226, 228), 1.4f))
                    {
                        g.DrawLine(p, 13f, 15f, 13f, 25f);
                        g.DrawLine(p, 19f, 15f, 19f, 25f);
                    }
                    break;
                case "find":
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(225, 240, 255))) g.FillEllipse(b, 4.5f, 4.5f, 18.5f, 18.5f);
                    using (Pen p = RoundPen(Color.FromArgb(34, 103, 197), 3.1f)) g.DrawEllipse(p, 4.5f, 4.5f, 18.5f, 18.5f);
                    using (Pen p = RoundPen(Color.FromArgb(34, 103, 197), 4.2f)) g.DrawLine(p, 20.8f, 20.8f, 28.2f, 28.2f);
                    using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, 9f, 9f, 3.6f, 2.5f);
                    break;
                case "wizard":
                    using (Pen p = RoundPen(Color.FromArgb(255, 190, 72), 3.6f)) g.DrawLine(p, 8.5f, 27f, 23f, 11.5f);
                    using (Pen p = RoundPen(Color.FromArgb(166, 97, 230), 1.6f)) g.DrawLine(p, 23f, 11.5f, 25f, 9.3f);
                    Star(g, 23.5f, 8.5f, 4.3f, 1.4f, 4, Color.FromArgb(254, 204, 95));
                    Star(g, 9f, 9f, 3.2f, 1f, 4, Color.FromArgb(112, 167, 255));
                    Star(g, 27f, 18f, 3.6f, 1.1f, 4, Color.FromArgb(37, 188, 172));
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 226, 151))) g.FillEllipse(b, 12.6f, 14.5f, 2f, 2f);
                    break;
                case "info":
                    using (SolidBrush blue = new SolidBrush(Color.FromArgb(35, 111, 218))) g.FillEllipse(blue, 3.5f, 3.5f, 25f, 25f);
                    using (SolidBrush white = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(white, 14.2f, 8.2f, 3.6f, 3.6f);
                        FillRound(g, new RectangleF(14.2f, 13.2f, 3.6f, 11f), 1.6f, Color.White);
                    }
                    break;
                case "back":
                    using (Pen p = RoundPen(UiTheme.Ink, 3.1f)) g.DrawLines(p, new PointF[] { new PointF(20f, 7f), new PointF(11f, 16f), new PointF(20f, 25f) });
                    break;
                case "forward":
                    using (Pen p = RoundPen(UiTheme.Ink, 3.1f)) g.DrawLines(p, new PointF[] { new PointF(12f, 7f), new PointF(21f, 16f), new PointF(12f, 25f) });
                    break;
                case "up":
                    using (Pen p = RoundPen(UiTheme.Ink, 2.8f))
                    {
                        g.DrawLine(p, 16f, 27f, 16f, 7f);
                        g.DrawLines(p, new PointF[] { new PointF(8.5f, 14.2f), new PointF(16f, 6.6f), new PointF(23.5f, 14.2f) });
                    }
                    break;
                case "refresh":
                    using (Pen p = RoundPen(Color.FromArgb(46, 110, 191), 3f))
                        g.DrawArc(p, 5.5f, 5.5f, 21f, 21f, 45, 285);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(46, 110, 191))) g.FillPolygon(b, new PointF[] { new PointF(27.2f, 7.2f), new PointF(28f, 16f), new PointF(20.5f, 12.2f) });
                    break;
                case "computer":
                    FillRound(g, new RectangleF(2.5f, 4.5f, 27f, 18f), 3f, Color.FromArgb(63, 84, 117));
                    FillRoundGradient(g, new RectangleF(4.8f, 6.8f, 22.4f, 12.5f), 1.5f, Color.FromArgb(200, 231, 255), Color.FromArgb(127, 193, 255), LinearGradientMode.Vertical);
                    FillRound(g, new RectangleF(13f, 22.5f, 6f, 4f), 1f, Color.FromArgb(79, 101, 134));
                    FillRound(g, new RectangleF(8f, 26f, 16f, 2.8f), 1.3f, Color.FromArgb(63, 84, 117));
                    break;
                case "drive":
                    FillRoundGradient(g, new RectangleF(3f, 10f, 26f, 15f), 3f, Color.FromArgb(221, 233, 247), Color.FromArgb(160, 184, 214), LinearGradientMode.Vertical);
                    FillRound(g, new RectangleF(3.5f, 10.5f, 25f, 4f), 1.8f, Color.FromArgb(243, 249, 255));
                    using (Pen p = RoundPen(Color.FromArgb(94, 118, 149), 1.4f)) g.DrawLine(p, 7f, 19.5f, 17f, 19.5f);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(62, 183, 122))) g.FillEllipse(b, 22.2f, 17.8f, 3.2f, 3.2f);
                    break;
                case "home":
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 181, 60))) g.FillPolygon(b, new PointF[] { new PointF(2f, 16f), new PointF(16f, 3.6f), new PointF(30f, 16f) });
                    FillRound(g, new RectangleF(6.5f, 14f, 19f, 14f), 2.5f, Color.FromArgb(83, 147, 237));
                    FillRound(g, new RectangleF(13.5f, 20f, 5f, 8f), 1.2f, Color.White);
                    break;
                case "check":
                    using (SolidBrush b = new SolidBrush(UiTheme.Good)) g.FillEllipse(b, 3f, 3f, 26f, 26f);
                    using (Pen p = RoundPen(Color.White, 3f)) g.DrawLines(p, new PointF[] { new PointF(9.5f, 16.5f), new PointF(14f, 21f), new PointF(23f, 11.3f) });
                    break;
                case "warning":
                    using (SolidBrush amber = new SolidBrush(Color.FromArgb(238, 159, 31)))
                        g.FillPolygon(amber, new PointF[] { new PointF(16f, 3f), new PointF(30f, 28f), new PointF(2f, 28f) });
                    using (Pen p = RoundPen(Color.White, 3.1f))
                    {
                        g.DrawLine(p, 16f, 11f, 16f, 19.2f);
                        g.DrawLine(p, 16f, 23f, 16f, 23.6f);
                    }
                    break;
                case "error":
                    using (SolidBrush red = new SolidBrush(UiTheme.Danger)) g.FillEllipse(red, 3f, 3f, 26f, 26f);
                    using (Pen p = RoundPen(Color.White, 3.1f)) { g.DrawLine(p, 10.5f, 10.5f, 21.5f, 21.5f); g.DrawLine(p, 21.5f, 10.5f, 10.5f, 21.5f); }
                    break;
                case "file_text":
                    DrawPage(g, Color.FromArgb(84, 116, 164), "text");
                    break;
                case "file_image":
                    DrawPage(g, Color.FromArgb(29, 153, 109), "image");
                    break;
                case "file_audio":
                    DrawPage(g, Color.FromArgb(210, 79, 140), "audio");
                    break;
                case "file_video":
                    DrawPage(g, Color.FromArgb(112, 86, 222), "video");
                    break;
                case "file_pdf":
                    DrawPage(g, Color.FromArgb(215, 61, 66), "pdf");
                    break;
                case "file_doc":
                    DrawPage(g, Color.FromArgb(36, 113, 208), "doc");
                    break;
                case "file_sheet":
                    DrawPage(g, Color.FromArgb(21, 148, 99), "sheet");
                    break;
                case "file_code":
                    DrawPage(g, Color.FromArgb(74, 91, 137), "code");
                    break;
                case "file_exe":
                    DrawPage(g, Color.FromArgb(72, 93, 122), "exe");
                    break;
                default:
                    DrawPage(g, Color.FromArgb(122, 145, 178), "generic");
                    break;
            }
        }
    }

    /// <summary>A small, owner-drawn progress bar with a blue-to-teal fill.</summary>
    public class AccentProgressBar : Control
    {
        private int _value;
        private bool _marquee;
        private int _offset;
        private Timer _timer;

        public AccentProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 18;
            BackColor = CodexTheme.Bg;
            _timer = new Timer();
            _timer.Interval = 35;
            _timer.Tick += delegate(object s, EventArgs e)
            {
                _offset = (_offset + 5) % Math.Max(1, Width + 80);
                Invalidate();
            };
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (v == _value) return;
                _value = v;
                Invalidate();
            }
        }

        public bool Marquee
        {
            get { return _marquee; }
            set
            {
                if (_marquee == value) return;
                _marquee = value;
                if (_marquee) _timer.Start(); else _timer.Stop();
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF track = new RectangleF(0, 2, Width - 1, Height - 4);
            using (GraphicsPath path = Rounded(track, (Height - 4) / 2f))
            using (SolidBrush bg = new SolidBrush(CodexTheme.SurfaceAlt)) g.FillPath(bg, path);
            g.SetClip(new RectangleF(0, 1, Width, Height - 2));
            if (_marquee)
            {
                float w = Math.Max(70f, Width * 0.28f);
                float x = _offset - 80;
                if (x > Width) x = -w;
                RectangleF seg = new RectangleF(x, 2, w, Height - 4);
                using (LinearGradientBrush b = new LinearGradientBrush(seg, CodexTheme.AccentDim, CodexTheme.Accent, LinearGradientMode.Horizontal))
                using (GraphicsPath path = Rounded(seg, (Height - 4) / 2f)) g.FillPath(b, path);
            }
            else if (_value > 0)
            {
                float w = Math.Max((Height - 4), (Width - 1) * (_value / 100f));
                RectangleF fill = new RectangleF(0, 2, Math.Min(Width - 1, w), Height - 4);
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(2, Width), Height), CodexTheme.AccentDim, CodexTheme.Accent, LinearGradientMode.Horizontal))
                using (GraphicsPath path = Rounded(fill, (Height - 4) / 2f)) g.FillPath(b, path);
            }
            g.ResetClip();
        }

        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(Math.Min(r.Width, r.Height), radius * 2f);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) { _timer.Stop(); _timer.Dispose(); _timer = null; }
            base.Dispose(disposing);
        }
    }
}
