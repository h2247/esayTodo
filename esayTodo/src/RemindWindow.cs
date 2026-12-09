using System;
using System.Drawing;

namespace EsayTodo
{
    /// <summary>
    /// 自定义提醒时间：月历 + 左右两列「时 / 分」滚轮，全部点选或滚轮，不用打字。
    /// </summary>
    internal class RemindWindow : WinBase
    {
        private const int PAD = 16;
        private const int CELL_W = 41;
        private const int CELL_H = 26;

        private bool _closed;
        private bool _ok;
        private bool _weekly;
        private DateTime _pick = DateTime.Now.AddHours(1);
        private int _calY, _calM;

        private DateTime[] _dayDates = new DateTime[42];
        private Rectangle[] _dayRects = new Rectangle[42];

        private Rectangle _rPrev, _rNext, _rOk, _rCancel, _rWeekly, _rHourList, _rMinList;

        public bool Weekly { get { return _weekly; } }

        public bool ShowModal(IntPtr parent, DateTime initial, bool weekly, out DateTime value)
        {
            _closed = false;
            _ok = false;
            _weekly = weekly;

            _pick = new DateTime(initial.Year, initial.Month, initial.Day, initial.Hour, initial.Minute, 0);
            _calY = _pick.Year;
            _calM = _pick.Month;

            int w = Ui.Px(320), h = Ui.Px(466);
            int px = 200, py = 160;
            if (parent != IntPtr.Zero)
            {
                RECT pr;
                if (N.GetWindowRect(parent, out pr))
                {
                    px = pr.left + ((pr.right - pr.left) - w) / 2;
                    py = pr.top + ((pr.bottom - pr.top) - h) / 2;
                }
            }
            Rectangle wa = Screen();
            if (px + w > wa.Right) px = wa.Right - w;
            if (py + h > wa.Bottom) py = wa.Bottom - h;
            if (px < wa.Left) px = wa.Left;
            if (py < wa.Top) py = wa.Top;

            if (!Create("EsayTodoRemind2", "选择提醒时间", px, py, w, h,
                W.WS_POPUP | W.WS_CLIPCHILDREN, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST))
            {
                value = initial;
                return false;
            }
            ApplyRegion(Ui.Px(16));
            Layout();

            if (parent != IntPtr.Zero) N.EnableWindow(parent, false);
            N.ShowWindow(_h, W.SW_SHOW);
            N.SetForegroundWindow(_h);
            N.BringWindowToTop(_h);
            N.SetFocus(_h);
            N.InvalidateRect(_h, IntPtr.Zero, false);

            MSG msg;
            int gret = 1;
            while (!_closed && (gret = N.GetMessage(out msg, IntPtr.Zero, 0, 0)) > 0)
            {
                N.TranslateMessage(ref msg);
                N.DispatchMessage(ref msg);
            }

            if (!_closed)
            {
                _closed = true;
                N.DestroyWindow(_h);
            }
            if (gret == 0) N.PostQuitMessage(0);

            if (parent != IntPtr.Zero)
            {
                N.EnableWindow(parent, true);
                N.SetForegroundWindow(parent);
            }
            value = _pick;
            return _ok;
        }

        private void Finish(bool ok)
        {
            if (_closed) return;
            _closed = true;
            _ok = ok;
            N.DestroyWindow(_h);
            N.PostThreadMessage(N.GetCurrentThreadId(), 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static Rectangle Screen()
        {
            RECT r;
            if (N.SystemParametersInfo(0x0030, 0, out r, 0))
                return new Rectangle(r.left, r.top, r.right - r.left, r.bottom - r.top);
            return new Rectangle(0, 0, 1920, 1040);
        }

        // ---------------------------------------------------------------- 布局
        private void Layout()
        {
            _rPrev = new Rectangle(Ui.Px(PAD), Ui.Px(42), Ui.Px(24), Ui.Px(24));
            _rNext = new Rectangle(_w - Ui.Px(PAD) - Ui.Px(24), Ui.Px(42), Ui.Px(24), Ui.Px(24));

            DateTime first = new DateTime(_calY, _calM, 1);
            int offset = ((int)first.DayOfWeek + 6) % 7;
            DateTime start = first.AddDays(-offset);

            int gx = Ui.Px(PAD), gy = Ui.Px(88);
            int cw = Ui.Px(CELL_W), chh = Ui.Px(CELL_H);
            for (int i = 0; i < 42; i++)
            {
                int col = i % 7, row = i / 7;
                _dayDates[i] = start.AddDays(i);
                _dayRects[i] = new Rectangle(gx + col * cw, gy + row * chh, cw, chh);
            }

            int lw = Ui.Px(136);
            _rHourList = new Rectangle(Ui.Px(PAD), Ui.Px(268), lw, Ui.Px(110));
            _rMinList = new Rectangle(_w - Ui.Px(PAD) - lw, Ui.Px(268), lw, Ui.Px(110));

            _rWeekly = new Rectangle(Ui.Px(PAD), Ui.Px(384), Ui.Px(180), Ui.Px(26));
            _rOk = new Rectangle(_w - Ui.Px(PAD) - Ui.Px(76), Ui.Px(418), Ui.Px(76), Ui.Px(34));
            _rCancel = new Rectangle(_rOk.X - Ui.Px(8) - Ui.Px(76), Ui.Px(418), Ui.Px(76), Ui.Px(34));
        }

        // ---------------------------------------------------------------- 绘制
        protected override void Paint(Graphics g, int w, int h)
        {
            Layout();
            using (SolidBrush b = new SolidBrush(T.Card)) g.FillRectangle(b, 0, 0, w, h);
            T.StrokeRound(g, new Rectangle(0, 0, w - 1, h - 1), Ui.Px(16), T.Border, 1f);

            T.TextLeft(g, "选择提醒时间", T.BodyBold, T.Text, Ui.Px(PAD), Ui.Px(12), Ui.Px(140), Ui.Px(20));
            T.Str(g, _pick.ToString("yyyy-MM-dd HH:mm"), T.Mini, T.AccentDeep,
                new Rectangle(Ui.Px(PAD) + Ui.Px(140), Ui.Px(12), w - Ui.Px(PAD) * 2 - Ui.Px(140), Ui.Px(20)),
                StringAlignment.Far, StringAlignment.Center, false);

            DrawNav(g, _rPrev, "<");
            DrawNav(g, _rNext, ">");
            T.TextCenter(g, _calY + " 年 " + _calM + " 月", T.Small, T.Text,
                new Rectangle(Ui.Px(PAD) + Ui.Px(24), Ui.Px(42), w - (Ui.Px(PAD) + Ui.Px(24)) * 2, Ui.Px(24)));

            string[] wk = new string[] { "一", "二", "三", "四", "五", "六", "日" };
            for (int i = 0; i < 7; i++)
            {
                Rectangle r = new Rectangle(Ui.Px(PAD) + i * Ui.Px(CELL_W), Ui.Px(70), Ui.Px(CELL_W), Ui.Px(16));
                T.Str(g, wk[i], T.Mini, T.Muted, r, StringAlignment.Center, StringAlignment.Center, false);
            }

            DateTime today = DateTime.Today;
            for (int i = 0; i < 42; i++)
            {
                DateTime d = _dayDates[i];
                Rectangle r = _dayRects[i];
                Rectangle box = new Rectangle(r.X, r.Y + Ui.Px(1), r.Width, r.Height - Ui.Px(2));
                bool sel = (d.Date == _pick.Date);
                bool cur = (d.Month == _calM);
                bool isToday = (d.Date == today);

                if (sel)
                    T.FillRound(g, box, Ui.Px(6), T.Accent);
                else if (isToday)
                    T.StrokeRound(g, box, Ui.Px(6), Color.FromArgb(0xBF, 0xD2, 0xAA), Math.Max(1f, Ui.Scale));

                Color c = sel ? Color.White : (cur ? (isToday ? T.AccentDeep : T.Text) : T.TextDone);
                T.Str(g, d.Day.ToString(), T.Small, c, box, StringAlignment.Center, StringAlignment.Center, false);
            }

            T.TextLeft(g, "时", T.Mini, T.Muted, Ui.Px(PAD), Ui.Px(250), Ui.Px(40), Ui.Px(14));
            T.TextLeft(g, "分", T.Mini, T.Muted, _rMinList.X, Ui.Px(250), Ui.Px(40), Ui.Px(14));

            DrawPicker(g, _rHourList, _pick.Hour, 24);
            DrawPicker(g, _rMinList, _pick.Minute, 60);

            Rectangle wbox = new Rectangle(Ui.Px(PAD), Ui.Px(388), Ui.Px(16), Ui.Px(16));
            if (_weekly)
            {
                T.FillRound(g, wbox, Ui.Px(5), T.Accent);
                Rectangle inner = new Rectangle(wbox.X + Ui.Px(3), wbox.Y + Ui.Px(3), wbox.Width - Ui.Px(6), wbox.Height - Ui.Px(6));
                T.Check(g, inner, Color.White, Math.Max(1.3f, 1.6f * Ui.Scale));
            }
            else
            {
                T.FillRound(g, wbox, Ui.Px(5), Color.White);
                T.StrokeRound(g, wbox, Ui.Px(5), Color.FromArgb(0xCF, 0xD9, 0xC4), Math.Max(1f, 1.2f * Ui.Scale));
            }
            T.TextLeft(g, "每周重复", T.Small, _weekly ? T.AccentDeep : T.Text,
                wbox.Right + Ui.Px(8), Ui.Px(386), Ui.Px(72), Ui.Px(20));
            if (_weekly)
            {
                T.Str(g, "每周" + WeekNameOf(_pick) + " " + _pick.ToString("HH:mm"), T.Mini, T.Accent,
                    new Rectangle(Ui.Px(PAD) + Ui.Px(88), Ui.Px(386), _w - Ui.Px(PAD) * 2 - Ui.Px(88), Ui.Px(20)),
                    StringAlignment.Near, StringAlignment.Center, false);
            }

            T.FillRound(g, _rOk, Ui.Px(9), T.Accent);
            T.TextCenter(g, "确定", T.BodyBold, Color.White, _rOk);
            T.FillRound(g, _rCancel, Ui.Px(9), Color.FromArgb(0xF0, 0xF2, 0xEA));
            T.TextCenter(g, "取消", T.Body, T.Muted, _rCancel);
        }

        private void DrawNav(Graphics g, Rectangle r, string glyph)
        {
            T.TextCenter(g, glyph, T.Body, T.Muted, r);
        }

        // 竖直滚轮：中间行是选中项，上下各两行淡显
        private void DrawPicker(Graphics g, Rectangle r, int sel, int count)
        {
            int rowH = Ui.Px(22);
            int cy = r.Y + r.Height / 2;

            Rectangle hi = new Rectangle(r.X + Ui.Px(4), cy - rowH / 2, r.Width - Ui.Px(8), rowH);
            T.FillRound(g, hi, Ui.Px(8), T.Capsule);

            for (int k = -2; k <= 2; k++)
            {
                int v = sel + k;
                if (v < 0 || v >= count) continue;
                int y = cy + k * rowH - rowH / 2;
                Color c;
                Font fo;
                if (k == 0) { c = T.AccentDeep; fo = T.BodyBold; }
                else if (k == 1 || k == -1) { c = T.Muted; fo = T.Body; }
                else { c = Color.FromArgb(0xC8, 0xD0, 0xC2); fo = T.Body; }
                T.Str(g, v.ToString("00"), fo, c, new Rectangle(r.X, y, r.Width, rowH),
                    StringAlignment.Center, StringAlignment.Center, false);
            }
        }

        // ---------------------------------------------------------------- 取值
        private void SetHour(int v)
        {
            if (v < 0) v = 0;
            if (v > 23) v = 23;
            _pick = new DateTime(_pick.Year, _pick.Month, _pick.Day, v, _pick.Minute, 0);
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void SetMin(int v)
        {
            if (v < 0) v = 0;
            if (v > 59) v = 59;
            _pick = new DateTime(_pick.Year, _pick.Month, _pick.Day, _pick.Hour, v, 0);
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        // 点在某一行上 → 返回相对中间行的偏移（-2..2）
        private static int RowOffset(Rectangle r, int y)
        {
            int rowH = Ui.Px(22);
            int top = r.Y + r.Height / 2 - rowH / 2;
            int k = (y - top) / rowH;
            return k - 2;
        }

        // ---------------------------------------------------------------- 消息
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
                        Layout();
                        DoPaint(dc);
                        N.EndPaint(_h, ref ps);
                        return IntPtr.Zero;
                    }

                case W.WM_MOUSEWHEEL:
                    {
                        int delta = (short)((w.ToInt64() >> 16) & 0xFFFF);
                        int step = delta > 0 ? -1 : 1;
                        POINT pt;
                        N.GetCursorPos(out pt);
                        N.ScreenToClient(_h, ref pt);
                        Point p = new Point(pt.x, pt.y);
                        Layout();
                        if (_rHourList.Contains(p)) SetHour(_pick.Hour + step);
                        else SetMin(_pick.Minute + step);
                        return IntPtr.Zero;
                    }

                case W.WM_NCHITTEST:
                    {
                        int sx = (short)(l.ToInt64() & 0xFFFF);
                        int sy = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        POINT p = new POINT(sx, sy);
                        N.ScreenToClient(_h, ref p);
                        if (p.y < Ui.Px(36)) return new IntPtr(W.HTCAPTION);
                        return new IntPtr(W.HTCLIENT);
                    }

                case W.WM_LBUTTONDOWN:
                    {
                        Point p = MousePt(l);
                        Layout();
                        if (_rOk.Contains(p)) { Finish(true); return IntPtr.Zero; }
                        if (_rCancel.Contains(p)) { Finish(false); return IntPtr.Zero; }
                        if (_rWeekly.Contains(p))
                        {
                            _weekly = !_weekly;
                            N.InvalidateRect(_h, IntPtr.Zero, false);
                            return IntPtr.Zero;
                        }
                        if (_rPrev.Contains(p)) { ShiftMonth(-1); return IntPtr.Zero; }
                        if (_rNext.Contains(p)) { ShiftMonth(1); return IntPtr.Zero; }

                        if (_rHourList.Contains(p))
                        {
                            SetHour(_pick.Hour + RowOffset(_rHourList, p.Y));
                            return IntPtr.Zero;
                        }
                        if (_rMinList.Contains(p))
                        {
                            SetMin(_pick.Minute + RowOffset(_rMinList, p.Y));
                            return IntPtr.Zero;
                        }

                        for (int i = 0; i < 42; i++)
                        {
                            if (_dayRects[i].Contains(p))
                            {
                                DateTime d = _dayDates[i];
                                _pick = new DateTime(d.Year, d.Month, d.Day, _pick.Hour, _pick.Minute, 0);
                                if (d.Month != _calM) { _calY = d.Year; _calM = d.Month; }
                                N.InvalidateRect(_h, IntPtr.Zero, false);
                                return IntPtr.Zero;
                            }
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_KEYDOWN:
                    {
                        int k = w.ToInt32();
                        if (k == 27) { Finish(false); return IntPtr.Zero; }
                        if (k == 13) { Finish(true); return IntPtr.Zero; }
                        break;
                    }

                case W.WM_CLOSE:
                    Finish(false);
                    return IntPtr.Zero;
            }
            return base.WndProc(h, m, w, l);
        }

        private static string WeekNameOf(DateTime d)
        {
            string[] n = new string[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
            return n[(int)d.DayOfWeek];
        }

        private void ShiftMonth(int delta)
        {
            int m = _calM + delta;
            int y = _calY;
            if (m < 1) { m = 12; y--; }
            if (m > 12) { m = 1; y++; }
            _calY = y;
            _calM = m;
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private static Point MousePt(IntPtr l)
        {
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            return new Point(x, y);
        }
    }
}
