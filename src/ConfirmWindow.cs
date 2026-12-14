using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Runtime.InteropServices;

namespace EsayTodo
{
    /// <summary>
    /// 跟主题一致的确认/提示窗。位置居中于父窗口（而不是系统 MessageBox 那样跑到屏幕正中），
    /// 圆角、配色、按钮风格都和设置面板、输入框保持一致。
    /// </summary>
    internal class ConfirmWindow : WinBase
    {
        private string _title = "";
        private string _text = "";
        private string _okLabel = "确定";
        private bool _danger;
        private bool _single;
        private bool _topmost = true;
        private List<string> _lines = new List<string>();
        private bool _ok;
        private bool _closed;
        private bool _painted;
        private Rectangle _rOk, _rCancel;

        protected override bool DropShadow { get { return true; } }


        // 两个按钮的确认框（返回 true 表示点了主按钮）
        public bool Ask(IntPtr parent, string title, string text, string okLabel, bool danger)
        {
            return Run(parent, title, text, okLabel, false, danger, true, 340);
        }

        // 只有一个按钮的提示框：不做置顶窗口，免得一直压着别的程序
        public void Info(IntPtr parent, string title, string text)
        {
            Run(parent, title, text, "好", true, false, false, 400);
        }

        private bool Run(IntPtr parent, string title, string text, string okLabel, bool single, bool danger,
            bool topmost, int widthLogical)
        {
            _topmost = topmost;
            _title = title == null ? "" : title;
            _text = text == null ? "" : text;
            _okLabel = string.IsNullOrEmpty(okLabel) ? "确定" : okLabel;
            _single = single;
            _danger = danger;
            _closed = false;
            _ok = false;

            int w = Ui.Px(widthLogical);
            int avail = w - Ui.Px(36);
            _lines = new List<string>();
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    _lines = WrapLines(g, _text, T.Body, avail);
                }
            }
            catch
            {
                _lines = new List<string>(_text.Split('\n'));
            }
            if (_lines.Count == 0) _lines.Add("");
            int h = Ui.Px(46) + _lines.Count * Ui.Px(24) + Ui.Px(56);

            int px = 100, py = 100;
            if (parent != IntPtr.Zero)
            {
                RECT pr;
                if (N.GetWindowRect(parent, out pr))
                {
                    px = pr.left + ((pr.right - pr.left) - w) / 2;
                    py = pr.top + ((pr.bottom - pr.top) - h) / 2;
                }
            }
            Rectangle wa = ScreenRect();
            if (px + w > wa.Right) px = wa.Right - w;
            if (py + h > wa.Bottom) py = wa.Bottom - h;
            if (px < wa.Left) px = wa.Left;
            if (py < wa.Top) py = wa.Top;

            _painted = false;
            int exs = W.WS_EX_TOOLWINDOW;
            if (_topmost) exs |= W.WS_EX_TOPMOST;
            bool made = Create("EsayTodoConfirm", _title, px, py, w, h, W.WS_POPUP, exs);
            Log.Write("确认窗: 创建=" + made + " size=" + w + "x" + h + " at " + px + "," + py + " hwnd=" + _h);
            if (!made) return false;

            // 挂到父窗口上面（owned window）：永远压在面板之上，不会跑到面板后面去
            if (parent != IntPtr.Zero) N.SetWindowLongPtr(_h, -8, parent);
            ApplyRegion(Ui.Px(16));

            int bw = Ui.Px(84), bh = Ui.Px(32), by = h - Ui.Px(16) - bh;
            _rOk = new Rectangle(w - Ui.Px(18) - bw, by, bw, bh);
            _rCancel = new Rectangle(_rOk.X - Ui.Px(8) - bw, by, bw, bh);

            // 先把窗口显示到最上层，再禁用父窗口；反过来写会出现窗口不显示、点击只听到系统提示音的情况
            N.SetWindowPos(_h, _topmost ? W.HWND_TOPMOST : IntPtr.Zero, px, py, w, h,
                W.SWP_SHOWWINDOW | W.SWP_NOACTIVATE);
            N.ShowWindow(_h, W.SW_SHOW);
            N.SetForegroundWindow(_h);
            N.SetFocus(_h);
            N.InvalidateRect(_h, IntPtr.Zero, false);
            N.EnableWindow(parent, false);
            Log.Write("确认窗: 显示后 visible=" + N.IsWindowVisible(_h));

            MSG msg;
            int gret = 1;
            while (!_closed && (gret = N.GetMessage(out msg, IntPtr.Zero, 0, 0)) > 0)
            {
                N.TranslateMessage(ref msg);
                N.DispatchMessage(ref msg);
            }
            if (gret == 0) N.PostQuitMessage(0);

            N.EnableWindow(parent, true);
            if (parent != IntPtr.Zero) N.SetForegroundWindow(parent);
            return _ok;
        }

        // 按实际显示宽度折行（中文按字断，英文/路径也按字断，简单稳妥）
        private static List<string> WrapLines(Graphics g, string text, Font f, int maxW)
        {
            List<string> outp = new List<string>();
            if (text == null) return outp;
            string[] raw = text.Split('\n');
            for (int r = 0; r < raw.Length; r++)
            {
                string line = raw[r];
                if (line.Length == 0) { outp.Add(""); continue; }
                StringBuilder cur = new StringBuilder();
                for (int i = 0; i < line.Length; i++)
                {
                    cur.Append(line[i]);
                    bool atEnd = (i == line.Length - 1);
                    if (cur.Length >= 2 && (atEnd || cur.Length % 3 == 0))
                    {
                        if (T.MeasureW(g, cur.ToString(), f) > maxW)
                        {
                            outp.Add(cur.ToString(0, cur.Length - 1));
                            cur.Length = 0;
                            cur.Append(line[i]);
                        }
                    }
                }
                if (cur.Length > 0) outp.Add(cur.ToString());
            }
            return outp;
        }

        private void Finish(bool ok)
        {
            if (_closed) return;
            Log.Write("确认窗: 关闭 ok=" + ok);
            _closed = true;
            _ok = ok;
            N.DestroyWindow(_h);
            N.PostThreadMessage(N.GetCurrentThreadId(), 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static Rectangle ScreenRect()
        {
            RECT r;
            if (N.SystemParametersInfo(0x0030, 0, out r, 0))
                return new Rectangle(r.left, r.top, r.right - r.left, r.bottom - r.top);
            return new Rectangle(0, 0, 1920, 1040);
        }

        protected override void Paint(Graphics g, int w, int h)
        {
            T.DialogFrame(g, w, h, Ui.Px(16));
            T.TextLeft(g, _title, T.BodyBold, T.Text, Ui.Px(18), Ui.Px(14), w - Ui.Px(36), Ui.Px(26));

            int avail = w - Ui.Px(36);
            for (int i = 0; i < _lines.Count; i++)
            {
                T.TextLeft(g, _lines[i], T.Body, T.Muted, Ui.Px(18), Ui.Px(44) + i * Ui.Px(24), avail, Ui.Px(22));
            }

            T.Btn(g, _rOk, _okLabel, _danger ? 2 : 1, true);

            if (!_single)
            {
                T.Btn(g, _rCancel, "取消", 0, false);
            }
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
                        if (!_painted) { _painted = true; Log.Write("确认窗: 首次绘制完成"); }
                        return IntPtr.Zero;
                    }

                case W.WM_NCHITTEST:
                    {
                        int sx = (short)(l.ToInt64() & 0xFFFF);
                        int sy = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        POINT p = new POINT(sx, sy);
                        N.ScreenToClient(_h, ref p);
                        if (p.y < Ui.Px(44) && p.x < _w - Ui.Px(140)) return new IntPtr(W.HTCAPTION);
                        return new IntPtr(W.HTCLIENT);
                    }

                case W.WM_LBUTTONDOWN:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        Point p = new Point(x, y);
                        if (_rOk.Contains(p)) { Finish(true); return IntPtr.Zero; }
                        if (!_single && _rCancel.Contains(p)) { Finish(false); return IntPtr.Zero; }
                        break;
                    }

                case W.WM_KEYDOWN:
                    {
                        int k = w.ToInt32();
                        if (k == 13) { Finish(true); return IntPtr.Zero; }
                        if (k == 27) { Finish(false); return IntPtr.Zero; }
                        break;
                    }

                case W.WM_CLOSE:
                    Finish(false);
                    return IntPtr.Zero;
            }
            return base.WndProc(h, m, w, l);
        }
    }
}
