using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace EsayTodo
{
    internal static class T
    {
        public static readonly Color Bg = Color.FromArgb(0xF7, 0xF8, 0xF2);
        public static readonly Color Card = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static readonly Color RowHover = Color.FromArgb(0xF1, 0xF5, 0xE9);
        public static readonly Color Capsule = Color.FromArgb(0xE7, 0xEF, 0xDB);
        public static readonly Color CapsuleHover = Color.FromArgb(0xDC, 0xE8, 0xCB);
        public static readonly Color Accent = Color.FromArgb(0x7B, 0xA0, 0x5B);
        public static readonly Color AccentDeep = Color.FromArgb(0x5C, 0x7F, 0x42);
        public static readonly Color Text = Color.FromArgb(0x3B, 0x46, 0x36);
        public static readonly Color Muted = Color.FromArgb(0x97, 0xA3, 0x91);
        public static readonly Color TextDone = Color.FromArgb(0xB6, 0xBF, 0xB1);
        public static readonly Color Border = Color.FromArgb(0xE7, 0xEA, 0xDF);
        public static readonly Color Danger = Color.FromArgb(0xC0, 0x70, 0x5C);

        public static Font Title;
        public static Font Body;
        public static Font BodyBold;
        public static Font Small;
        public static Font Mini;
        public static Font Icon;

        public static void Init(float scale)
        {
            Title = MakeFont(14f * scale, FontStyle.Bold);
            Body = MakeFont(13f * scale, FontStyle.Regular);
            BodyBold = MakeFont(13f * scale, FontStyle.Bold);
            Small = MakeFont(11f * scale, FontStyle.Regular);
            Mini = MakeFont(10f * scale, FontStyle.Regular);
            Icon = MakeFont(14f * scale, FontStyle.Regular);
        }

        private static Font MakeFont(float px, FontStyle style)
        {
            if (px < 6f) px = 6f;
            try
            {
                Font f = new Font("Microsoft YaHei UI", px, style, GraphicsUnit.Pixel);
                if (f.Name != "Microsoft YaHei UI")
                {
                    f.Dispose();
                    f = new Font("Microsoft YaHei", px, style, GraphicsUnit.Pixel);
                }
                return f;
            }
            catch
            {
                return new Font(FontFamily.GenericSansSerif, px, style, GraphicsUnit.Pixel);
            }
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0)
            {
                p.AddRectangle(r);
                return p;
            }
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color c)
        {
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(c))
            {
                g.FillPath(b, p);
            }
        }

        public static void StrokeRound(Graphics g, Rectangle r, int radius, Color c, float width)
        {
            using (GraphicsPath p = Round(r, radius))
            using (Pen pen = new Pen(c, width))
            {
                g.DrawPath(pen, p);
            }
        }

        public static void Str(Graphics g, string s, Font f, Color c, Rectangle r,
            StringAlignment hAlign, StringAlignment vAlign, bool ellipsis)
        {
            if (s == null) s = "";
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = hAlign;
                sf.LineAlignment = vAlign;
                sf.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.DrawString(s, f, b, r, sf);
                }
            }
        }

        public static void TextLeft(Graphics g, string s, Font f, Color c, int x, int y, int w, int h)
        {
            Str(g, s, f, c, new Rectangle(x, y, w, h), StringAlignment.Near, StringAlignment.Center, true);
        }

        public static void TextBlock(Graphics g, string s, Font f, Color c, int x, int y, int w, int h)
        {
            if (s == null) s = "";
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.DrawString(s, f, b, new Rectangle(x, y, w, h), sf);
                }
            }
        }

        public static void TextCenter(Graphics g, string s, Font f, Color c, Rectangle r)
        {
            Str(g, s, f, c, r, StringAlignment.Center, StringAlignment.Center, false);
        }

        // 勾：在 r 内画一个白色对勾
        public static void Check(Graphics g, Rectangle r, Color c, float width)
        {
            using (Pen pen = new Pen(c, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                PointF[] pts = new PointF[3];
                pts[0] = new PointF(r.X + r.Width * 0.24f, r.Y + r.Height * 0.52f);
                pts[1] = new PointF(r.X + r.Width * 0.44f, r.Y + r.Height * 0.72f);
                pts[2] = new PointF(r.X + r.Width * 0.78f, r.Y + r.Height * 0.30f);
                g.DrawLines(pen, pts);
            }
        }

        // 竖排文字：每个字一行
        public static string Vertical(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0) sb.Append("\n");
                sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }
}
