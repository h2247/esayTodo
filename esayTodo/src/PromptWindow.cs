using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace EsayTodo
{
    internal class PromptWindow : WinBase
    {
        private IntPtr _edit = IntPtr.Zero;
        private IntPtr _font = IntPtr.Zero;
        private IntPtr _brush = IntPtr.Zero;
        private string _title = "";
        private string _value = "";
        private bool _closed;
        private bool _ok;
        private Rectangle _rField, _rOk, _rCancel;

        private static SubclassProc _del = new SubclassProc(EditProc);
        private static int _charLogged;
        private static PromptWindow _current;

        public bool ShowModal(IntPtr parent, string title, string initial, out string value)
        {
            _title = title;
            _current = this;
            _charLogged = 0;

            int w = Ui.Px(360), h = Ui.Px(162);
            int px = 200, py = 200;
            if (parent != IntPtr.Zero)
            {
                RECT pr;
                if (N.GetWindowRect(parent, out pr))
                {
                    px = pr.left + ((pr.right - pr.left) - w) / 2;
                    py = pr.top + ((pr.bottom - pr.top) - h) / 2;
                }
            }
            if (px < 0) px = 0;
            if (py < 0) py = 0;

            if (!Create("EsayTodoPrompt", title, px, py, w, h,
                W.WS_POPUP | W.WS_CLIPCHILDREN, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST))
            {
                _current = null;
                value = "";
                return false;
            }
            ApplyRegion(Ui.Px(16));

            _rField = new Rectangle(Ui.Px(18), Ui.Px(52), w - Ui.Px(36), Ui.Px(34));
            _rOk = new Rectangle(w - Ui.Px(18) - Ui.Px(76), h - Ui.Px(18) - Ui.Px(32), Ui.Px(76), Ui.Px(32));
            _rCancel = new Rectangle(_rOk.X - Ui.Px(8) - Ui.Px(76), _rOk.Y, Ui.Px(76), Ui.Px(32));

            _font = MainWindow.EditFont();
            if (_font == IntPtr.Zero) _font = N.GetStockObject(W.DEFAULT_GUI_FONT);
            _edit = N.CreateWindowEx(0, "EDIT", "",
                W.WS_CHILD | W.WS_VISIBLE | W.ES_LEFT | W.ES_AUTOHSCROLL,
                _rField.X + Ui.Px(8), _rField.Y + Ui.Px(7),
                _rField.Width - Ui.Px(16), _rField.Height - Ui.Px(14),
                _h, IntPtr.Zero, N.GetModuleHandle(null), IntPtr.Zero);

            if (_edit != IntPtr.Zero)
            {
                N.SendMessage(_edit, W.WM_SETFONT, _font, new IntPtr(1));
                Log.Write("编辑框: unicode=" + N.IsWindowUnicode(_edit) + " font=" + _font.ToString() +
                    " 生效字体=" + N.SendMessage(_edit, W.WM_GETFONT, IntPtr.Zero, IntPtr.Zero).ToString());
                N.SetWindowText(_edit, initial == null ? "" : initial);
                bool sok = N.SetWindowSubclass(_edit, Marshal.GetFunctionPointerForDelegate(_del), new UIntPtr(1), IntPtr.Zero);
                Log.Write("编辑框子类化: " + sok);
            }
            else
            {
                Log.Write("输入框创建失败 err=" + Marshal.GetLastWin32Error());
            }
            _brush = N.CreateSolidBrush(0x00FFFFFF);

            N.EnableWindow(parent, false);
            N.ShowWindow(_h, W.SW_SHOW);
            N.SetForegroundWindow(_h);
            N.BringWindowToTop(_h);
            N.SetFocus(_edit);
            if (_edit != IntPtr.Zero) N.SendMessage(_edit, 0x00B1, IntPtr.Zero, new IntPtr(-1)); // 拿到焦点后再全选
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

            N.EnableWindow(parent, true);
            if (parent != IntPtr.Zero) N.SetForegroundWindow(parent);
            _current = null;
            value = _ok ? _value : "";
            return _ok;
        }

        private void Finish(bool ok)
        {
            if (_closed) return;
            _closed = true;
            _ok = ok;
            if (ok && _edit != IntPtr.Zero)
            {
                StringBuilder sb = new StringBuilder(2048);
                N.GetWindowText(_edit, sb, sb.Capacity);
                _value = sb.ToString();
            }
            N.DestroyWindow(_h);
            N.PostThreadMessage(N.GetCurrentThreadId(), 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static IntPtr EditProc(IntPtr h, uint m, IntPtr w, IntPtr l, UIntPtr id, IntPtr data)
        {
            if (m == W.WM_CHAR && _charLogged < 24)
            {
                _charLogged++;
                Log.Write("编辑框收到字符 0x" + w.ToInt32().ToString("X4"));
            }
            if (m == W.WM_KEYDOWN)
            {
                int k = w.ToInt32();
                if (k == 13) { if (_current != null) _current.Finish(true); return IntPtr.Zero; }
                if (k == 27) { if (_current != null) _current.Finish(false); return IntPtr.Zero; }
            }
            return N.DefSubclassProc(h, m, w, l);
        }

        protected override void Paint(Graphics g, int w, int h)
        {
            using (SolidBrush b = new SolidBrush(T.Card)) g.FillRectangle(b, 0, 0, w, h);
            T.StrokeRound(g, new Rectangle(0, 0, w - 1, h - 1), Ui.Px(16), T.Border, 1f);
            T.TextLeft(g, _title, T.BodyBold, T.Text, Ui.Px(18), Ui.Px(18), w - Ui.Px(36), Ui.Px(26));

            T.FillRound(g, _rField, Ui.Px(9), Color.White);
            T.StrokeRound(g, _rField, Ui.Px(9), Color.FromArgb(0xD8, 0xDF, 0xD0), 1f);

            T.FillRound(g, _rOk, Ui.Px(9), T.Accent);
            T.TextCenter(g, "确定", T.BodyBold, Color.White, _rOk);

            T.FillRound(g, _rCancel, Ui.Px(9), Color.FromArgb(0xF0, 0xF2, 0xEA));
            T.TextCenter(g, "取消", T.Body, T.Muted, _rCancel);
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

                case W.WM_CTLCOLOREDIT:
                    N.SetBkColor(w, 0x00FFFFFF);
                    N.SetTextColor(w, (uint)(T.Text.R | (T.Text.G << 8) | (T.Text.B << 16)));
                    if (_brush != IntPtr.Zero) return _brush;
                    break;

                case W.WM_NCHITTEST:
                    {
                        int sx = (short)(l.ToInt64() & 0xFFFF);
                        int sy = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        POINT p = new POINT(sx, sy);
                        N.ScreenToClient(_h, ref p);
                        if (p.y < Ui.Px(46) && p.x < _w - Ui.Px(120)) return new IntPtr(W.HTCAPTION);
                        return new IntPtr(W.HTCLIENT);
                    }

                case W.WM_LBUTTONDOWN:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        Point p = new Point(x, y);
                        if (_rOk.Contains(p)) { Finish(true); return IntPtr.Zero; }
                        if (_rCancel.Contains(p)) { Finish(false); return IntPtr.Zero; }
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

                case W.WM_DESTROY:
                    if (_font != IntPtr.Zero) { N.DeleteObject(_font); _font = IntPtr.Zero; }
                    if (_brush != IntPtr.Zero) { N.DeleteObject(_brush); _brush = IntPtr.Zero; }
                    break;
            }
            return base.WndProc(h, m, w, l);
        }
    }
}
