using System;
using System.Drawing;

namespace EsayTodo
{
    /// <summary>
    /// 闹钟式提醒窗：置顶显示、循环播放提示音，直到点「完成 / 稍后 / 关闭」才停。
    /// </summary>
    internal class AlarmWindow : WinBase
    {
        protected override bool DropShadow { get { return true; } }

        public const int ACT_DONE = 1;
        public const int ACT_SNOOZE = 2;
        public const int ACT_CLOSE = 3;

        private MainWindow _owner;
        private TodoItem _todo;
        private string _text = "";
        private string _time = "";
        private int _others;
        private bool _weekly;

        private Rectangle _rDone, _rSnooze, _rClose;
        private int _hot;
        private bool _dead;

        public bool Open(MainWindow owner, TodoItem t, string label, int others)
        {
            _owner = owner;
            _todo = t;
            _text = t == null ? "" : t.Text;
            _time = label == null ? "" : label;
            _weekly = t != null && t.Weekly;
            _others = others;

            int w = Ui.Px(356), h = Ui.Px(170);
            Rectangle wa = Screen();
            int x = wa.Right - w - Ui.Px(28);
            int y = wa.Bottom - h - Ui.Px(28);
            if (x < wa.Left) x = wa.Left;

            if (!Create("EsayTodoAlarm", "esayTodo 提醒", x, y, w, h,
                W.WS_POPUP | W.WS_CLIPCHILDREN, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST))
            {
                _owner = null;
                return false;
            }

            ApplyRegion(Ui.Px(16));
            Layout();

            N.ShowWindow(_h, W.SW_SHOWNA);
            N.SetWindowPos(_h, W.HWND_TOPMOST, 0, 0, 0, 0, W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
            N.InvalidateRect(_h, IntPtr.Zero, false);

            StartSound();
            return true;
        }

        public void Shutdown()
        {
            if (_dead) return;
            _dead = true;
            N.KillTimer(_h, new IntPtr(TIMER_RING));
            StopSound();
            _owner = null;
            N.DestroyWindow(_h);
        }

        public void StopSound()
        {
            try { N.PlaySound(null, IntPtr.Zero, 0); }
            catch { }
        }

        private const int TIMER_RING = 3;

        private void StartSound()
        {
            Ring();
            int ms = 2500;
            try { if (_owner != null) ms = Math.Max(1, _owner.Data.S.RingSeconds) * 1000; } catch { }
            N.SetTimer(_h, new IntPtr(TIMER_RING), (uint)ms, IntPtr.Zero);
        }

        private void Ring()
        {
            try
            {
                if (_owner != null && _owner.Data.S.MuteAlarm) return;
                bool ok = N.PlaySound("SystemExclamation", IntPtr.Zero, W.SND_ALIAS | W.SND_ASYNC | W.SND_NODEFAULT);
                if (!ok) N.MessageBeep(0x00000030);
            }
            catch (Exception ex)
            {
                Log.Write("提示音播放失败: " + ex.Message);
            }
        }

        private void Finish(int action)
        {
            if (_dead) return;
            _dead = true;
            N.KillTimer(_h, new IntPtr(TIMER_RING));
            StopSound();
            MainWindow owner = _owner;
            string id = _todo == null ? "" : _todo.Id;
            _owner = null;
            N.DestroyWindow(_h);
            if (owner != null) owner.AlarmFinished(this, id, action);
        }

        private static Rectangle Screen()
        {
            RECT r;
            if (N.SystemParametersInfo(0x0030, 0, out r, 0))
                return new Rectangle(r.left, r.top, r.right - r.left, r.bottom - r.top);
            return new Rectangle(0, 0, 1920, 1040);
        }

        private void Layout()
        {
            int y = _hgt - Ui.Px(16) - Ui.Px(36);
            if (_weekly)
            {
                _rDone = new Rectangle(Ui.Px(18), y, Ui.Px(180), Ui.Px(36));
                _rSnooze = Rectangle.Empty;
                _rClose = new Rectangle(Ui.Px(206), y, Ui.Px(132), Ui.Px(36));
            }
            else
            {
                _rDone = new Rectangle(Ui.Px(18), y, Ui.Px(100), Ui.Px(36));
                _rSnooze = new Rectangle(Ui.Px(126), y, Ui.Px(118), Ui.Px(36));
                _rClose = new Rectangle(Ui.Px(252), y, Ui.Px(86), Ui.Px(36));
            }
        }

        // ---------------------------------------------------------------- 绘制
        protected override void Paint(Graphics g, int w, int h)
        {
            Layout();
            T.DialogFrame(g, w, h, Ui.Px(16));

            // 顶部小圆点 + 标题
            T.FillRound(g, new Rectangle(Ui.Px(18), Ui.Px(20), Ui.Px(8), Ui.Px(8)), Ui.Px(4), T.Accent);
            string head = "提醒 · " + _time;
            if (_others > 0) head += "　·　另有 " + _others + " 条到期";
            T.TextLeft(g, head, T.Mini, T.Muted, Ui.Px(32), Ui.Px(14), w - Ui.Px(50), Ui.Px(20));

            string wrapped = Wrap2(g, _text, T.BodyBold, w - Ui.Px(36));
            T.Str(g, wrapped, T.BodyBold, T.Text,
                new Rectangle(Ui.Px(18), Ui.Px(40), w - Ui.Px(36), Ui.Px(50)),
                StringAlignment.Near, StringAlignment.Center, false);

            T.Btn(g, _rDone, "完成", 1, true);

            if (!_weekly)
            {
                T.FillRound(g, _rSnooze, Ui.Px(9), T.Capsule);
                T.TextCenter(g, "稍后 5 分钟", T.Body, T.AccentDeep, _rSnooze);
            }

            T.Btn(g, _rClose, "关闭", 0, false);
        }

        private static float MW(Graphics g, string s, Font f)
        {
            if (s == null || s.Length == 0) return 0f;
            float w = g.MeasureString(s, f).Width;
            if (T.CharSpace > 0.01f && s.Length > 1) w += (s.Length - 1) * T.CharSpace;
            return w;
        }

        private static string Wrap2(Graphics g, string text, Font f, float maxW)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (MW(g, text, f) <= maxW) return text;
            int cut = text.Length;
            while (cut > 1 && MW(g, text.Substring(0, cut), f) > maxW) cut--;
            string l1 = text.Substring(0, cut);
            string rest = text.Substring(cut);
            if (MW(g, rest, f) <= maxW) return l1 + "\n" + rest;
            int cut2 = rest.Length;
            while (cut2 > 1 && MW(g, rest.Substring(0, cut2) + "…", f) > maxW) cut2--;
            return l1 + "\n" + rest.Substring(0, cut2) + "…";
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

                case W.WM_NCHITTEST:
                    {
                        int sx = (short)(l.ToInt64() & 0xFFFF);
                        int sy = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        POINT p = new POINT(sx, sy);
                        N.ScreenToClient(_h, ref p);
                        if (p.y < Ui.Px(38) && p.x < _w - Ui.Px(60)) return new IntPtr(W.HTCAPTION);
                        return new IntPtr(W.HTCLIENT);
                    }

                case W.WM_MOUSEMOVE:
                    {
                        Point p = MousePt(l);
                        int hot = 0;
                        if (_rDone.Contains(p)) hot = 1;
                        else if (_rSnooze.Contains(p)) hot = 2;
                        else if (_rClose.Contains(p)) hot = 3;
                        if (hot != _hot)
                        {
                            _hot = hot;
                            N.InvalidateRect(_h, IntPtr.Zero, false);
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_LBUTTONDOWN:
                    {
                        Point p = MousePt(l);
                        if (_rDone.Contains(p)) { Finish(ACT_DONE); return IntPtr.Zero; }
                        if (_rSnooze.Contains(p)) { Finish(ACT_SNOOZE); return IntPtr.Zero; }
                        if (_rClose.Contains(p)) { Finish(ACT_CLOSE); return IntPtr.Zero; }
                        return IntPtr.Zero;
                    }

                case W.WM_TIMER:
                    if (w.ToInt64() == TIMER_RING) Ring();
                    return IntPtr.Zero;

                case W.WM_KEYDOWN:
                    {
                        int k = w.ToInt32();
                        if (k == 27) { Finish(ACT_CLOSE); return IntPtr.Zero; }
                        if (k == 13) { Finish(ACT_DONE); return IntPtr.Zero; }
                        break;
                    }

                case W.WM_CLOSE:
                    Finish(ACT_CLOSE);
                    return IntPtr.Zero;
            }
            return base.WndProc(h, m, w, l);
        }

        private static Point MousePt(IntPtr l)
        {
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            return new Point(x, y);
        }
    }
}
