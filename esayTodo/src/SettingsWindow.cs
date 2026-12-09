using System;
using System.Collections.Generic;
using System.Drawing;

namespace EsayTodo
{
    // 设置窗口：自绘，分「视觉 / 行为」两页，控件为分段条、加减步进器、开关
    internal class SettingsWindow : WinBase
    {
        private const int KIND_SEG = 1;
        private const int KIND_STEP = 2;
        private const int KIND_TOGGLE = 3;

        private const int PART_MINUS = 1;
        private const int PART_PLUS = 2;
        private const int PART_SEG = 3;
        private const int PART_TOGGLE = 4;

        private class Row
        {
            public int Kind;
            public string Label = "";
            public string Suffix = "";
            public string[] Options;
            public int Min, Max, StepV;
            public Func<int> Get;
            public Action<int> Set;
            public Func<bool> GetBool;
            public Action<bool> SetBool;
            // 布局（每次绘制重算）
            public Rectangle Card, Ctrl, Minus, Plus, SegArea;
        }

        private MainWindow _owner;
        private Store _s;
        private int _tab;
        private List<Row> _rows = new List<Row>();

        private Rectangle _rTab0, _rTab1, _rClose, _rReset, _rDone;
        private int _pressRow = -1;
        private int _pressPart = 0;
        private int _pressSeg = -1;
        private int _hoverRow = -1;
        private int _hoverPart = 0;
        private int _hoverSeg = -1;
        private bool _created;

        private const int WM_MOUSELEAVE = 0x02A3;

        public void Open(MainWindow owner, Store s)
        {
            _owner = owner;
            _s = s;
            BuildRows();

            if (!_created)
            {
                int w = Ui.Px(560), h = Ui.Px(470);
                int px = 200, py = 200;
                IntPtr parent = owner == null ? IntPtr.Zero : owner.Handle;
                Rectangle wa = Screen();
                if (parent != IntPtr.Zero && (owner == null || !owner.IsCollapsed))
                {
                    RECT pr;
                    if (N.GetWindowRect(parent, out pr))
                    {
                        px = pr.left + ((pr.right - pr.left) - w) / 2;
                        py = pr.top + ((pr.bottom - pr.top) - h) / 2;
                    }
                }
                else
                {
                    px = wa.Left + (wa.Width - w) / 2;
                    py = wa.Top + (wa.Height - h) / 2;
                }
                if (px < wa.Left + Ui.Px(10)) px = wa.Left + Ui.Px(10);
                if (py < wa.Top + Ui.Px(10)) py = wa.Top + Ui.Px(10);
                if (px + w > wa.Right) px = wa.Right - w;
                if (py + h > wa.Bottom) py = wa.Bottom - h;

                if (!Create("EsayTodoSettings", "设置", px, py, w, h,
                    W.WS_POPUP, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST))
                {
                    return;
                }
                ApplyRegion(Ui.Px(16));
                _created = true;
            }

            Rebuild();
            N.ShowWindow(_h, W.SW_SHOW);
            N.SetForegroundWindow(_h);
            N.BringWindowToTop(_h);
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private static Rectangle Screen()
        {
            RECT r;
            if (N.SystemParametersInfo(0x0030, 0, out r, 0))
                return new Rectangle(r.left, r.top, r.right - r.left, r.bottom - r.top);
            return new Rectangle(0, 0, 1920, 1040);
        }

        public void CloseNow()
        {
            if (_created && _h != IntPtr.Zero)
            {
                _created = false;
                N.DestroyWindow(_h);
            }
        }

        public bool IsOpen
        {
            get { return _created && _h != IntPtr.Zero; }
        }

        // ------------------------------------------------------------ 数据构建
        private void Rebuild()
        {
            BuildRows();
            if (_h != IntPtr.Zero) N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void BuildRows()
        {
            _rows = new List<Row>();

            if (_tab == 0)
            {
                Row a = new Row();
                a.Kind = KIND_STEP; a.Label = "胶囊大小";
                a.Min = 75; a.Max = 160; a.StepV = 5; a.Suffix = "%";
                a.Get = delegate { return (int)Math.Round(_s.S.CapsuleScale * 100); };
                a.Set = delegate(int v) { _s.S.CapsuleScale = v / 100.0; };
                _rows.Add(a);

                Row b = new Row();
                b.Kind = KIND_STEP; b.Label = "闲置透明度";
                b.Min = 0; b.Max = 75; b.StepV = 5; b.Suffix = "%";
                b.Get = delegate { return 100 - _s.S.CapsuleIdleAlpha; };
                b.Set = delegate(int v) { _s.S.CapsuleIdleAlpha = 100 - v; };
                _rows.Add(b);

                Row c = new Row();
                c.Kind = KIND_SEG; c.Label = "边缘平滑";
                c.Options = new string[] { "标准", "平滑", "极致" };
                c.Get = delegate { return Math.Max(0, Math.Min(2, _s.S.CapsuleSmooth - 1)); };
                c.Set = delegate(int i) { _s.S.CapsuleSmooth = i + 1; };
                _rows.Add(c);

                Row d = new Row();
                d.Kind = KIND_TOGGLE; d.Label = "鼠标离开后自动缩回";
                d.GetBool = delegate { return _s.S.CapsuleAutoShrink; };
                d.SetBool = delegate(bool v) { _s.S.CapsuleAutoShrink = v; };
                _rows.Add(d);

                Row e = new Row();
                e.Kind = KIND_TOGGLE; e.Label = "全屏程序时隐藏";
                e.GetBool = delegate { return _s.S.CapsuleHideFullScreen; };
                e.SetBool = delegate(bool v) { _s.S.CapsuleHideFullScreen = v; };
                _rows.Add(e);
            }
            else
            {
                Row a = new Row();
                a.Kind = KIND_TOGGLE; a.Label = "窗口置顶";
                a.GetBool = delegate { return _s.S.AlwaysOnTop; };
                a.SetBool = delegate(bool v) { if (_owner != null) { _s.S.AlwaysOnTop = v; _owner.SetTop(v); } };
                _rows.Add(a);

                Row b = new Row();
                b.Kind = KIND_TOGGLE; b.Label = "开机自启";
                b.GetBool = delegate { return MainWindow.AutoStartOn(); };
                b.SetBool = delegate(bool v) { MainWindow.SetAutoStart(v); };
                _rows.Add(b);

                Row c = new Row();
                c.Kind = KIND_TOGGLE; c.Label = "关闭窗口时收到托盘";
                c.GetBool = delegate { return _s.S.CloseToTray; };
                c.SetBool = delegate(bool v) { _s.S.CloseToTray = v; };
                _rows.Add(c);
            }
        }

        private void ResetVisual()
        {
            _s.S.CapsuleScale = 1.0;
            _s.S.CapsuleIdleAlpha = 55;
            _s.S.CapsuleSmooth = 2;
            _s.S.CapsuleAutoShrink = true;
            _s.S.CapsuleHideFullScreen = true;
            _s.Save();
            Rebuild();
            if (_owner != null) _owner.ApplyVisualSettings();
        }

        // ------------------------------------------------------------ 布局
        private void Layout(int w)
        {
            int pad = Ui.Px(22);
            _rClose = new Rectangle(w - pad - Ui.Px(26), Ui.Px(15), Ui.Px(26), Ui.Px(26));
            int ty = Ui.Px(56);
            _rTab0 = new Rectangle(pad, ty, Ui.Px(74), Ui.Px(32));
            _rTab1 = new Rectangle(pad + Ui.Px(80), ty, Ui.Px(74), Ui.Px(32));

            int rowH = Ui.Px(50);
            int gap = Ui.Px(8);
            int y = Ui.Px(104);
            foreach (Row r in _rows)
            {
                r.Card = new Rectangle(pad, y, w - pad * 2, rowH);
                int ctrlW = Ui.Px(290);
                int ctrlH = Ui.Px(30);
                r.Ctrl = new Rectangle(r.Card.Right - Ui.Px(14) - ctrlW, y + (rowH - ctrlH) / 2, ctrlW, ctrlH);

                if (r.Kind == KIND_STEP)
                {
                    int bs = Ui.Px(30);
                    r.Minus = new Rectangle(r.Ctrl.X, r.Ctrl.Y, bs, ctrlH);
                    r.Plus = new Rectangle(r.Ctrl.Right - bs, r.Ctrl.Y, bs, ctrlH);
                }
                else if (r.Kind == KIND_SEG)
                {
                    r.SegArea = r.Ctrl;
                }
                else
                {
                    int tw = Ui.Px(46), th = Ui.Px(26);
                    r.Ctrl = new Rectangle(r.Card.Right - Ui.Px(14) - tw, y + (rowH - th) / 2, tw, th);
                }
                y += rowH + gap;
            }

            int by = Ui.Px(470) - Ui.Px(18) - Ui.Px(34);
            _rReset = new Rectangle(pad, by, Ui.Px(96), Ui.Px(34));
            _rDone = new Rectangle(w - pad - Ui.Px(88), by, Ui.Px(88), Ui.Px(34));
        }

        // ------------------------------------------------------------ 绘制
        protected override void Paint(Graphics g, int w, int h)
        {
            Layout(w);

            using (SolidBrush b = new SolidBrush(T.Bg)) g.FillRectangle(b, 0, 0, w, h);

            T.TextLeft(g, "设置", T.Title, T.Text, Ui.Px(22), Ui.Px(14), w - Ui.Px(90), Ui.Px(28));
            T.TextLeft(g, "外观与行为", T.Mini, T.Muted, Ui.Px(22) + Ui.Px(52), Ui.Px(20), Ui.Px(120), Ui.Px(20));

            // 关闭按钮
            T.TextCenter(g, "✕", T.Body, T.Muted, _rClose);

            // 页签
            DrawTab(g, _rTab0, "视觉", _tab == 0);
            DrawTab(g, _rTab1, "行为", _tab == 1);

            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                T.FillRound(g, r.Card, Ui.Px(12), T.Card);
                T.TextLeft(g, r.Label, T.Body, T.Text, r.Card.X + Ui.Px(14), r.Card.Y, Ui.Px(200), r.Card.Height);

                if (r.Kind == KIND_STEP) DrawStep(g, r, i);
                else if (r.Kind == KIND_SEG) DrawSeg(g, r, i);
                else DrawToggle(g, r, i);
            }

            T.FillRound(g, _rReset, Ui.Px(9), Color.FromArgb(0xF0, 0xF2, 0xEA));
            T.TextCenter(g, "恢复默认", T.Body, T.Muted, _rReset);

            T.FillRound(g, _rDone, Ui.Px(9), T.AccentDeep);
            T.TextCenter(g, "完成", T.BodyBold, Color.White, _rDone);

            T.TextLeft(g, "设置即时生效，自动保存", T.Mini, T.Muted, Ui.Px(22), h - Ui.Px(78), Ui.Px(300), Ui.Px(18));
        }

        private void DrawTab(Graphics g, Rectangle r, string text, bool on)
        {
            if (on)
            {
                T.FillRound(g, r, r.Height / 2, T.AccentDeep);
                T.TextCenter(g, text, T.BodyBold, Color.White, r);
            }
            else
            {
                T.FillRound(g, r, r.Height / 2, Color.FromArgb(0xEE, 0xF1, 0xE6));
                T.TextCenter(g, text, T.Body, T.Muted, r);
            }
        }

        private void DrawStep(Graphics g, Row r, int idx)
        {
            int radius = r.Ctrl.Height / 2;
            T.FillRound(g, r.Ctrl, radius, Color.FromArgb(0xF4, 0xF6, 0xEE));

            bool hMinus = _hoverRow == idx && _hoverPart == PART_MINUS;
            bool hPlus = _hoverRow == idx && _hoverPart == PART_PLUS;
            if (hMinus || hPlus)
            {
                Rectangle hr = hMinus ? r.Minus : r.Plus;
                T.FillRound(g, hr, hr.Height / 2, Color.FromArgb(0xE5, 0xEB, 0xDA));
            }
            T.TextCenter(g, "−", T.BodyBold, T.Muted, r.Minus);
            T.TextCenter(g, "+", T.BodyBold, T.Muted, r.Plus);

            string v = r.Get().ToString() + r.Suffix;
            T.TextCenter(g, v, T.BodyBold, T.AccentDeep, r.Ctrl);
        }

        private void DrawSeg(Graphics g, Row r, int idx)
        {
            int n = r.Options == null ? 0 : r.Options.Length;
            if (n == 0) return;
            int radius = r.SegArea.Height / 2;
            T.FillRound(g, r.SegArea, radius, Color.FromArgb(0xF1, 0xF3, 0xEA));

            int cur = r.Get();
            int segW = r.SegArea.Width / n;
            for (int i = 0; i < n; i++)
            {
                int x = r.SegArea.X + i * segW;
                int ww = (i == n - 1) ? (r.SegArea.Right - x) : segW;
                Rectangle sr = new Rectangle(x, r.SegArea.Y, ww, r.SegArea.Height);
                Rectangle inner = new Rectangle(sr.X + Ui.Px(3), sr.Y + Ui.Px(3), sr.Width - Ui.Px(6), sr.Height - Ui.Px(6));

                if (i == cur)
                {
                    T.FillRound(g, inner, inner.Height / 2, T.AccentDeep);
                    T.TextCenter(g, r.Options[i], T.BodyBold, Color.White, sr);
                }
                else
                {
                    if (_hoverRow == idx && _hoverPart == PART_SEG && _hoverSeg == i)
                        T.FillRound(g, inner, inner.Height / 2, Color.FromArgb(0xE8, 0xEC, 0xDF));
                    T.TextCenter(g, r.Options[i], T.Body, T.Muted, sr);
                }
            }
        }

        private void DrawToggle(Graphics g, Row r, int idx)
        {
            bool on = r.GetBool();
            T.FillRound(g, r.Ctrl, r.Ctrl.Height / 2, on ? T.Accent : Color.FromArgb(0xDD, 0xE2, 0xD5));

            int d = r.Ctrl.Height - Ui.Px(6);
            int x = on ? r.Ctrl.Right - d - Ui.Px(3) : r.Ctrl.X + Ui.Px(3);
            Rectangle knob = new Rectangle(x, r.Ctrl.Y + Ui.Px(3), d, d);
            using (SolidBrush b = new SolidBrush(Color.White))
            {
                g.FillEllipse(b, knob);
            }
        }

        // ------------------------------------------------------------ 交互
        private void HitTest(Point p, out int row, out int part, out int seg)
        {
            row = -1; part = 0; seg = -1;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                if (r.Kind == KIND_STEP)
                {
                    if (r.Minus.Contains(p)) { row = i; part = PART_MINUS; return; }
                    if (r.Plus.Contains(p)) { row = i; part = PART_PLUS; return; }
                }
                else if (r.Kind == KIND_SEG)
                {
                    if (r.SegArea.Contains(p))
                    {
                        int n = r.Options.Length;
                        int segW = r.SegArea.Width / n;
                        int k = (p.X - r.SegArea.X) / Math.Max(1, segW);
                        if (k < 0) k = 0;
                        if (k >= n) k = n - 1;
                        row = i; part = PART_SEG; seg = k;
                        return;
                    }
                }
                else
                {
                    if (r.Ctrl.Contains(p)) { row = i; part = PART_TOGGLE; return; }
                }
            }
        }

        private void Apply(Row r, int part, int seg)
        {
            if (r.Kind == KIND_STEP)
            {
                int v = r.Get();
                if (part == PART_MINUS) v -= r.StepV;
                else v += r.StepV;
                if (v < r.Min) v = r.Min;
                if (v > r.Max) v = r.Max;
                if (v == r.Get()) return;
                r.Set(v);
            }
            else if (r.Kind == KIND_SEG)
            {
                if (seg < 0 || seg == r.Get()) return;
                r.Set(seg);
            }
            else
            {
                r.SetBool(!r.GetBool());
            }

            _s.Save();
            if (_owner != null) _owner.ApplyVisualSettings();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        protected override IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            switch (m)
            {
                case W.WM_ERASEBKGND:
                    return new IntPtr(1);

                case W.WM_PAINT:
                    {
                        PAINTSTRUCT ps;
                        IntPtr dc = N.BeginPaint(_h, out ps);
                        DoPaint(dc);
                        N.EndPaint(_h, ref ps);
                        return IntPtr.Zero;
                    }

                case W.WM_NCHITTEST:
                    {
                        int sx = (short)(l.ToInt64() & 0xFFFF);
                        int sy = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        POINT p = new POINT(sx, sy);
                        N.ScreenToClient(_h, ref p);
                        if (p.y < Ui.Px(52) && p.x < _w - Ui.Px(140)) return new IntPtr(W.HTCAPTION);
                        return new IntPtr(W.HTCLIENT);
                    }

                case W.WM_LBUTTONDOWN:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        Point p = new Point(x, y);

                        if (_rClose.Contains(p)) { N.ShowWindow(_h, W.SW_HIDE); return IntPtr.Zero; }
                        if (_rDone.Contains(p)) { N.ShowWindow(_h, W.SW_HIDE); return IntPtr.Zero; }
                        if (_rReset.Contains(p)) { ResetVisual(); return IntPtr.Zero; }
                        if (_rTab0.Contains(p)) { if (_tab != 0) { _tab = 0; Rebuild(); } return IntPtr.Zero; }
                        if (_rTab1.Contains(p)) { if (_tab != 1) { _tab = 1; Rebuild(); } return IntPtr.Zero; }

                        int row, part, seg;
                        HitTest(p, out row, out part, out seg);
                        _pressRow = row; _pressPart = part; _pressSeg = seg;
                        return IntPtr.Zero;
                    }

                case W.WM_MOUSEMOVE:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        int row, part, seg;
                        HitTest(new Point(x, y), out row, out part, out seg);
                        if (row != _hoverRow || part != _hoverPart || seg != _hoverSeg)
                        {
                            _hoverRow = row; _hoverPart = part; _hoverSeg = seg;
                            N.InvalidateRect(_h, IntPtr.Zero, false);
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_LBUTTONUP:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        int row, part, seg;
                        HitTest(new Point(x, y), out row, out part, out seg);
                        if (row >= 0 && row == _pressRow && part == _pressPart && seg == _pressSeg)
                        {
                            Apply(_rows[row], part, seg);
                        }
                        _pressRow = -1; _pressPart = 0; _pressSeg = -1;
                        return IntPtr.Zero;
                    }

                case W.WM_CLOSE:
                    N.ShowWindow(_h, W.SW_HIDE);
                    return IntPtr.Zero;

                case W.WM_DESTROY:
                    _created = false;
                    break;
            }
            return base.WndProc(h, m, w, l);
        }
    }
}
