using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace EsayTodo
{
    internal static class T
    {
        // 配色（可按主题切换）
        public static Color Bg;
        public static Color Card;
        public static Color RowHover;
        public static Color Capsule;
        public static Color CapsuleHover;
        public static Color Accent;
        public static Color AccentDeep;
        public static Color Text;
        public static Color Muted;
        public static Color TextDone;
        public static Color Border;
        public static Color Danger;

        // 语义色：所有窗口共用，切主题时跟着变，避免各处写死颜色
        public static Color Faint;          // 占位文字 / 次要图标
        public static Color Field;          // 输入框、未选中勾选框底色
        public static Color CtrlBg;         // 步进器 / 分段控件底
        public static Color Ghost;          // 次要按钮底
        public static Color TrackOff;       // 开关关闭轨道 / 滑块槽
        public static Color OnAccent;       // 主色块上的文字
        public static Color ScrollThumb;    // 滚动条
        public static Color Shadow;         // 投影颜色（菜单、卡片）

        public static string CurrentTheme = "lin";

        static T()
        {
            ApplyTheme("lin");
        }

        public static void ApplyTheme(string name)
        {
            if (name != "paper" && name != "mo") name = "lin";
            CurrentTheme = name;

            if (name == "paper")
            {
                Bg = C(0xFA, 0xF6, 0xEC);
                Card = C(0xFF, 0xFF, 0xFF);
                RowHover = C(0xF5, 0xEE, 0xDF);
                Capsule = C(0xEF, 0xE3, 0xC8);
                CapsuleHover = C(0xE8, 0xD9, 0xB8);
                Accent = C(0xC0, 0x8A, 0x4A);
                AccentDeep = C(0x8F, 0x62, 0x2A);
                Text = C(0x4A, 0x3F, 0x32);
                Muted = C(0xA0, 0x95, 0x8A);
                TextDone = C(0xC4, 0xBA, 0xAE);
                Border = C(0xEC, 0xE2, 0xD2);
                Danger = C(0xC0, 0x70, 0x5C);
                Faint = C(0xB8, 0xAD, 0x9E);
                Field = C(0xFF, 0xFF, 0xFF);
                CtrlBg = C(0xF7, 0xF0, 0xE3);
                Ghost = C(0xF3, 0xEC, 0xDD);
                TrackOff = C(0xE4, 0xD9, 0xC6);
                OnAccent = C(0xFF, 0xFF, 0xFF);
                ScrollThumb = C(0xE4, 0xD8, 0xC2);
                Shadow = C(0x4A, 0x3F, 0x32);
            }
            else if (name == "mo")
            {
                Bg = C(0x24, 0x26, 0x1F);
                Card = C(0x2E, 0x31, 0x28);
                RowHover = C(0x36, 0x3A, 0x2C);
                Capsule = C(0x3B, 0x46, 0x30);
                CapsuleHover = C(0x46, 0x53, 0x3A);
                Accent = C(0x8F, 0xBF, 0x66);
                AccentDeep = C(0xAF, 0xDE, 0x83);
                Text = C(0xE6, 0xEA, 0xDF);
                Muted = C(0x8D, 0x96, 0x8A);
                TextDone = C(0x6E, 0x77, 0x6C);
                Border = C(0x3C, 0x40, 0x36);
                Danger = C(0xD9, 0x8A, 0x76);
                Faint = C(0x78, 0x82, 0x74);
                Field = C(0x36, 0x3A, 0x2C);
                CtrlBg = C(0x33, 0x36, 0x2C);
                Ghost = C(0x38, 0x3C, 0x31);
                TrackOff = C(0x44, 0x49, 0x3D);
                OnAccent = C(0x1B, 0x20, 0x17);
                ScrollThumb = C(0x4A, 0x50, 0x44);
                Shadow = C(0x00, 0x00, 0x00);
            }
            else
            {
                Bg = C(0xF7, 0xF8, 0xF2);
                Card = C(0xFF, 0xFF, 0xFF);
                RowHover = C(0xF1, 0xF5, 0xE9);
                Capsule = C(0xE7, 0xEF, 0xDB);
                CapsuleHover = C(0xDC, 0xE8, 0xCB);
                Accent = C(0x7B, 0xA0, 0x5B);
                AccentDeep = C(0x5C, 0x7F, 0x42);
                Text = C(0x3B, 0x46, 0x36);
                Muted = C(0x97, 0xA3, 0x91);
                TextDone = C(0xB6, 0xBF, 0xB1);
                Border = C(0xE7, 0xEA, 0xDF);
                Danger = C(0xC0, 0x70, 0x5C);
                Faint = C(0xA9, 0xB4, 0x9F);
                Field = C(0xFF, 0xFF, 0xFF);
                CtrlBg = C(0xF4, 0xF6, 0xEE);
                Ghost = C(0xF0, 0xF2, 0xEA);
                TrackOff = C(0xDD, 0xE2, 0xD5);
                OnAccent = C(0xFF, 0xFF, 0xFF);
                ScrollThumb = C(0xDC, 0xE2, 0xD2);
                Shadow = C(0x3B, 0x46, 0x36);
            }
        }

        private static Color C(int r, int g, int b)
        {
            return Color.FromArgb(r, g, b);
        }

        public static Font Title;
        public static Font Body;
        public static Font BodyBold;
        public static Font Small;
        public static Font Mini;
        public static Font Icon;

        // 字间距（像素，0 = 用系统默认排版）
        public static float CharSpace = 0f;

        public static void Init(float scale)
        {
            DisposeFonts();   // 反复调 Init 会泄漏 GDI 字体，先释放旧的
            Title = MakeFont(14f * scale, FontStyle.Bold);
            Body = MakeFont(13f * scale, FontStyle.Regular);
            BodyBold = MakeFont(13f * scale, FontStyle.Bold);
            Small = MakeFont(11f * scale, FontStyle.Regular);
            Mini = MakeFont(10f * scale, FontStyle.Regular);
            Icon = MakeFont(14f * scale, FontStyle.Regular);
        }

        private static void DisposeFonts()
        {
            if (Title != null) { Title.Dispose(); Title = null; }
            if (Body != null) { Body.Dispose(); Body = null; }
            if (BodyBold != null) { BodyBold.Dispose(); BodyBold = null; }
            if (Small != null) { Small.Dispose(); Small = null; }
            if (Mini != null) { Mini.Dispose(); Mini = null; }
            if (Icon != null) { Icon.Dispose(); Icon = null; }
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

        // 贴边胶囊：flat 指定哪一侧做成直角（1 左 2 右 3 上 4 下，0 = 四角圆）
        // 贴边胶囊：先画完整圆角，再把贴边那一侧用同色补齐成直角。
        // 不用自绘路径，避免路径接错导致缺口。
        public static void FillEdge(Graphics g, Rectangle r, int rad, int flat, Color c)
        {
            FillRound(g, r, rad, c);
            using (SolidBrush b = new SolidBrush(c))
            {
                switch (flat)
                {
                    case 1: g.FillRectangle(b, r.X, r.Y, rad, r.Height); break;
                    case 2: g.FillRectangle(b, r.Right - rad, r.Y, rad, r.Height); break;
                    case 3: g.FillRectangle(b, r.X, r.Y, r.Width, rad); break;
                    case 4: g.FillRectangle(b, r.X, r.Bottom - rad, r.Width, rad); break;
                }
            }
        }

        // 边框：外层画边框色，内缩 1px 再画填充色，形状必然一致
        public static void ChipEdge(Graphics g, Rectangle r, int rad, int flat, Color border, Color fill)
        {
            FillEdge(g, r, rad, flat, border);
            Rectangle inner = new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            FillEdge(g, inner, Math.Max(1, rad - 1), flat, fill);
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

        // 测量宽度时补上字间距，保证容器/省略号判断一致
        public static float MeasureW(Graphics g, string s, Font f)
        {
            if (s == null || s.Length == 0) return 0f;
            float w = g.MeasureString(s, f).Width;
            if (CharSpace > 0.01f && s.Length > 1) w += (s.Length - 1) * CharSpace;
            return w;
        }

        public static void Str(Graphics g, string s, Font f, Color c, Rectangle r,
            StringAlignment hAlign, StringAlignment vAlign, bool ellipsis)
        {
            if (s == null) s = "";
            if (CharSpace > 0.01f && s.Length > 0)
            {
                DrawSpaced(g, s, f, c, r, hAlign, vAlign, ellipsis);
                return;
            }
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

        // 所有对话框共用的卡片骨架：卡片底 + 圆角描边，保证风格一致
        public static void DialogFrame(Graphics g, int w, int h, int radius)
        {
            using (SolidBrush b = new SolidBrush(Card)) g.FillRectangle(b, 0, 0, w, h);
            StrokeRound(g, new Rectangle(0, 0, w - 1, h - 1), radius, Border, 1f);
        }

        // 统一按钮：kind 0 = 次要（浅底灰字）1 = 主按钮（主题色）2 = 危险（红）
        public static void Btn(Graphics g, Rectangle r, string text, int kind, bool bold)
        {
            if (kind == 0)
            {
                FillRound(g, r, Math.Min(Ui.Px(9), r.Height / 2), Ghost);
                TextCenter(g, text, bold ? BodyBold : Body, Muted, r);
            }
            else
            {
                FillRound(g, r, Math.Min(Ui.Px(9), r.Height / 2), kind == 2 ? Danger : Accent);
                TextCenter(g, text, bold ? BodyBold : Body, OnAccent, r);
            }
        }

        // 逐字符绘制，实现字间距
        private static void DrawSpaced(Graphics g, string s, Font f, Color c, Rectangle r,
            StringAlignment hAlign, StringAlignment vAlign, bool ellipsis)
        {
            float[] w = new float[s.Length];
            float total = 0f;
            using (StringFormat sf = StringFormat.GenericTypographic)
            {
                for (int i = 0; i < s.Length; i++)
                {
                    w[i] = g.MeasureString(s[i].ToString(), f, 10000, sf).Width;
                    total += w[i];
                }
            }
            total += (s.Length - 1) * CharSpace;

            // 放不下就退回普通排版（保证不会画到框外）
            if (ellipsis && total > r.Width + 1)
            {
                DrawSpacedFallback(g, s, f, c, r, hAlign, vAlign);
                return;
            }

            float x = r.X;
            if (hAlign == StringAlignment.Center) x = r.X + (r.Width - total) / 2f;
            else if (hAlign == StringAlignment.Far) x = r.Right - total;

            float lineH = f.GetHeight(g);
            float y = r.Y + (r.Height - lineH) / 2f;
            if (vAlign == StringAlignment.Near) y = r.Y;
            else if (vAlign == StringAlignment.Far) y = r.Bottom - lineH;

            using (SolidBrush b = new SolidBrush(c))
            {
                StringFormat sf2 = StringFormat.GenericTypographic;
                for (int i = 0; i < s.Length; i++)
                {
                    g.DrawString(s[i].ToString(), f, b, x, y, sf2);
                    x += w[i] + CharSpace;
                }
            }
        }

        private static void DrawSpacedFallback(Graphics g, string s, Font f, Color c, Rectangle r,
            StringAlignment hAlign, StringAlignment vAlign)
        {
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = hAlign;
                sf.LineAlignment = vAlign;
                sf.Trimming = StringTrimming.EllipsisCharacter;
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
