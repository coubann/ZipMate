using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ZipMate
{
    /// <summary>Dark, restrained desktop palette inspired by modern coding-assistant apps.</summary>
    public static class CodexTheme
    {
        public static readonly Color Bg = Color.FromArgb(12, 12, 13);
        public static readonly Color Sidebar = Color.FromArgb(15, 15, 16);
        public static readonly Color Surface = Color.FromArgb(23, 23, 24);
        public static readonly Color SurfaceAlt = Color.FromArgb(28, 28, 29);
        public static readonly Color SurfaceHover = Color.FromArgb(33, 33, 34);
        public static readonly Color RowHover = Color.FromArgb(27, 27, 28);
        public static readonly Color RowSelected = Color.FromArgb(35, 35, 36);
        public static readonly Color Border = Color.FromArgb(43, 43, 45);
        public static readonly Color BorderSoft = Color.FromArgb(31, 31, 33);
        public static readonly Color Text = Color.FromArgb(237, 237, 237);
        public static readonly Color TextSecondary = Color.FromArgb(167, 167, 170);
        public static readonly Color TextMuted = Color.FromArgb(119, 119, 124);
        public static readonly Color Accent = Color.FromArgb(130, 212, 174);
        public static readonly Color AccentDim = Color.FromArgb(84, 128, 108);
        public static readonly Color Primary = Color.FromArgb(236, 236, 236);
        public static readonly Color PrimaryText = Color.FromArgb(17, 17, 17);
        public static readonly Color Danger = Color.FromArgb(223, 126, 126);

        public static readonly Font Body;
        public static readonly Font Small;
        public static readonly Font BodyBold;
        public static readonly Font Section;
        public static readonly Font H1;
        public static readonly Font H2;
        public static readonly Font Brand;
        public static readonly Font Mono;

        static CodexTheme()
        {
            string family = UiTheme.Body.FontFamily.Name;
            Body = new Font(family, 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            Small = new Font(family, 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            BodyBold = new Font(family, 9.5F, FontStyle.Bold, GraphicsUnit.Point);
            Section = new Font(family, 8.25F, FontStyle.Bold, GraphicsUnit.Point);
            H1 = new Font(family, 18F, FontStyle.Bold, GraphicsUnit.Point);
            H2 = new Font(family, 12F, FontStyle.Bold, GraphicsUnit.Point);
            Brand = new Font(family, 12F, FontStyle.Bold, GraphicsUnit.Point);
            try { Mono = new Font("Consolas", 9F, FontStyle.Regular, GraphicsUnit.Point); }
            catch (Exception) { Mono = new Font(family, 9F, FontStyle.Regular, GraphicsUnit.Point); }
        }

        public static Button Button(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.MinimumSize = new Size(0, 36);
            b.Padding = primary ? new Padding(14, 0, 14, 0) : new Padding(12, 0, 12, 0);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(217, 217, 217) : SurfaceHover;
            b.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(194, 194, 194) : Color.FromArgb(44, 44, 46);
            b.BackColor = primary ? Primary : SurfaceAlt;
            b.ForeColor = primary ? PrimaryText : Text;
            b.Font = primary ? BodyBold : Body;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.Margin = new Padding(0, 0, 8, 0);
            return b;
        }

        public static Button SmallButton(string text)
        {
            Button b = Button(text, false);
            b.MinimumSize = new Size(0, 29);
            b.Padding = new Padding(9, 0, 9, 0);
            b.Font = Small;
            b.Margin = new Padding(0, 0, 5, 0);
            return b;
        }

        public static Button SearchPill(string text, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = false;
            b.Size = new Size(236, 31);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = SurfaceHover;
            b.FlatAppearance.MouseDownBackColor = SurfaceHover;
            b.BackColor = Color.FromArgb(19, 19, 20);
            b.ForeColor = TextMuted;
            b.Font = Small;
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Padding = new Padding(13, 0, 0, 0);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.TabStop = true;
            if (click != null) b.Click += click;
            return b;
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

        public static ToolStripProfessionalRenderer MenuRenderer()
        {
            return new ToolStripProfessionalRenderer(new CodexColorTable());
        }
    }

    public class CodexColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(22, 22, 23); } }
        public override Color MenuBorder { get { return Color.FromArgb(49, 49, 51); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(40, 40, 42); } }
        public override Color MenuItemSelected { get { return Color.FromArgb(35, 35, 37); } }
        public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(35, 35, 37); } }
        public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(35, 35, 37); } }
        public override Color MenuItemPressedGradientBegin { get { return Color.FromArgb(39, 39, 41); } }
        public override Color MenuItemPressedGradientEnd { get { return Color.FromArgb(39, 39, 41); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(22, 22, 23); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(22, 22, 23); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(22, 22, 23); } }
        public override Color SeparatorDark { get { return Color.FromArgb(45, 45, 47); } }
        public override Color SeparatorLight { get { return Color.FromArgb(22, 22, 23); } }
        public override Color MenuStripGradientBegin { get { return CodexTheme.Bg; } }
        public override Color MenuStripGradientEnd { get { return CodexTheme.Bg; } }
        public override Color ToolStripGradientBegin { get { return CodexTheme.Bg; } }
        public override Color ToolStripGradientMiddle { get { return CodexTheme.Bg; } }
        public override Color ToolStripGradientEnd { get { return CodexTheme.Bg; } }
        public override Color ToolStripBorder { get { return CodexTheme.BorderSoft; } }
    }

    /// <summary>Small monochrome line icons so the dark workspace stays visually quiet.</summary>
    public static class CodexIconPainter
    {
        public static Bitmap Draw(string kind, int size)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float scale = size / 24f;
                g.ScaleTransform(scale, scale);
                DrawGlyph(g, kind ?? "file_generic");
            }
            return bmp;
        }

        public static Bitmap AppMark(int size)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (GraphicsPath p = RoundRect(new RectangleF(0.5f, 0.5f, size - 1f, size - 1f), size * 0.24f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(236, 236, 236))) g.FillPath(b, p);
                using (Font f = new Font("Segoe UI", size * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush fg = new SolidBrush(Color.FromArgb(17, 17, 17)))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("Z", f, fg, new RectangleF(0, -1, size, size), sf);
                }
            }
            return bmp;
        }

        private static Color ColorFor(string kind)
        {
            switch (kind)
            {
                case "folder": return Color.FromArgb(190, 181, 160);
                case "archive": return Color.FromArgb(141, 198, 168);
                case "home":
                case "computer":
                case "drive":
                case "file_generic": return Color.FromArgb(175, 179, 186);
                case "file_text": return Color.FromArgb(160, 171, 188);
                case "file_image": return Color.FromArgb(139, 186, 163);
                case "file_audio": return Color.FromArgb(185, 154, 190);
                case "file_video": return Color.FromArgb(159, 153, 207);
                case "file_pdf": return Color.FromArgb(204, 153, 153);
                case "file_doc": return Color.FromArgb(139, 172, 211);
                case "file_sheet": return Color.FromArgb(138, 195, 163);
                case "file_code": return Color.FromArgb(167, 178, 196);
                case "file_exe": return Color.FromArgb(178, 178, 178);
                default: return Color.FromArgb(175, 179, 186);
            }
        }

        private static Pen Pen(Color color, float width)
        {
            Pen p = new Pen(color, width);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        private static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void DrawPage(Graphics g, string kind)
        {
            Color c = ColorFor(kind);
            using (GraphicsPath p = RoundRect(new RectangleF(5.5f, 2.5f, 13f, 19f), 2f))
            using (Pen pen = Pen(c, 1.55f))
                g.DrawPath(pen, p);
            using (Pen fold = Pen(Color.FromArgb((int)(c.A * 0.65), c.R, c.G, c.B), 1.35f))
            {
                g.DrawLine(fold, 14.5f, 2.8f, 14.5f, 7.2f);
                g.DrawLine(fold, 14.5f, 7.2f, 18.2f, 7.2f);
            }
            using (Pen pen = Pen(c, 1.45f))
            {
                switch (kind)
                {
                    case "file_image":
                        g.DrawEllipse(pen, 12.8f, 9.7f, 2.4f, 2.4f);
                        g.DrawLines(pen, new PointF[] { new PointF(8.2f, 17.4f), new PointF(11.2f, 12.8f), new PointF(13.7f, 15.7f), new PointF(15.1f, 14f), new PointF(17, 17.4f) });
                        break;
                    case "file_audio":
                        g.DrawLine(pen, 11.7f, 16.4f, 11.7f, 9.5f);
                        g.DrawLine(pen, 11.7f, 9.5f, 16.2f, 8.4f);
                        g.DrawLine(pen, 16.2f, 8.4f, 16.2f, 14.6f);
                        g.DrawEllipse(pen, 8.9f, 15.4f, 3.2f, 2.6f);
                        g.DrawEllipse(pen, 13.4f, 13.6f, 3.2f, 2.6f);
                        break;
                    case "file_video":
                        using (GraphicsPath box = RoundRect(new RectangleF(8.3f, 9.2f, 8.4f, 8f), 1.6f)) g.DrawPath(pen, box);
                        g.DrawLines(pen, new PointF[] { new PointF(11.2f, 11.3f), new PointF(14.3f, 13.2f), new PointF(11.2f, 15.2f), new PointF(11.2f, 11.3f) });
                        break;
                    case "file_pdf":
                        g.DrawLine(pen, 8.4f, 10.1f, 15.6f, 10.1f);
                        g.DrawLine(pen, 8.4f, 13.1f, 15.2f, 13.1f);
                        g.DrawLine(pen, 8.4f, 16.1f, 13.3f, 16.1f);
                        break;
                    case "file_sheet":
                        g.DrawRectangle(pen, 8.2f, 9.1f, 7.8f, 8.4f);
                        g.DrawLine(pen, 8.2f, 13.3f, 16f, 13.3f);
                        g.DrawLine(pen, 12.1f, 9.1f, 12.1f, 17.5f);
                        break;
                    case "file_code":
                        g.DrawLines(pen, new PointF[] { new PointF(10.4f, 9.6f), new PointF(7.3f, 12.8f), new PointF(10.4f, 16f) });
                        g.DrawLines(pen, new PointF[] { new PointF(13.7f, 9.6f), new PointF(16.8f, 12.8f), new PointF(13.7f, 16f) });
                        g.DrawLine(pen, 13.2f, 8.8f, 10.8f, 17.2f);
                        break;
                    case "file_exe":
                        using (GraphicsPath box = RoundRect(new RectangleF(8.2f, 9f, 8f, 7.4f), 1.4f)) g.DrawPath(pen, box);
                        g.DrawLine(pen, 8.4f, 11.5f, 16f, 11.5f);
                        g.DrawLine(pen, 10.2f, 13.7f, 12.6f, 13.7f);
                        break;
                    case "file_doc":
                    case "file_text":
                    case "file_generic":
                    default:
                        g.DrawLine(pen, 8.4f, 9.8f, 15.4f, 9.8f);
                        g.DrawLine(pen, 8.4f, 13f, 15.4f, 13f);
                        g.DrawLine(pen, 8.4f, 16.2f, 13.1f, 16.2f);
                        break;
                }
            }
        }

        private static void DrawGlyph(Graphics g, string kind)
        {
            Color c = ColorFor(kind);
            using (Pen pen = Pen(c, 1.65f))
            {
                switch (kind)
                {
                    case "folder":
                        using (GraphicsPath p = new GraphicsPath())
                        {
                            p.AddLines(new PointF[] { new PointF(3f, 7f), new PointF(9f, 7f), new PointF(10.8f, 9f), new PointF(21f, 9f), new PointF(21f, 19f), new PointF(3f, 19f) });
                            p.CloseFigure();
                            g.DrawPath(pen, p);
                        }
                        break;
                    case "archive":
                        using (GraphicsPath p = RoundRect(new RectangleF(3.5f, 4f, 17f, 16f), 2.6f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, 3.8f, 8.2f, 20.2f, 8.2f);
                        g.DrawLine(pen, 12f, 8.4f, 12f, 19.4f);
                        g.DrawLine(pen, 10.2f, 10.8f, 13.8f, 10.8f);
                        g.DrawLine(pen, 10.2f, 13.4f, 13.8f, 13.4f);
                        g.DrawLine(pen, 10.2f, 16f, 13.8f, 16f);
                        break;
                    case "home":
                        g.DrawLines(pen, new PointF[] { new PointF(2.8f, 11.3f), new PointF(12f, 3.5f), new PointF(21.2f, 11.3f) });
                        g.DrawLines(pen, new PointF[] { new PointF(5.3f, 10.1f), new PointF(5.3f, 19.5f), new PointF(18.7f, 19.5f), new PointF(18.7f, 10.1f) });
                        g.DrawRectangle(pen, 10.2f, 14f, 3.6f, 5.5f);
                        break;
                    case "computer":
                        using (GraphicsPath p = RoundRect(new RectangleF(2.8f, 4f, 18.4f, 12.4f), 1.8f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, 12f, 16.4f, 12f, 19.6f);
                        g.DrawLine(pen, 8f, 19.8f, 16f, 19.8f);
                        break;
                    case "drive":
                        using (GraphicsPath p = RoundRect(new RectangleF(3f, 7f, 18f, 11f), 2.2f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, 6f, 14.2f, 13f, 14.2f);
                        using (SolidBrush dot = new SolidBrush(c)) g.FillEllipse(dot, 16.2f, 12.9f, 1.8f, 1.8f);
                        break;
                    default:
                        DrawPage(g, kind);
                        break;
                }
            }
        }
    }
}
