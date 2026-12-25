using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EsayTodo
{
    /// <summary>
    /// 自绘弹出菜单：跟 app 其他窗口同一套配色与圆角，取代系统 TrackPopupMenu。
    /// 支持勾选、禁用、分隔线、危险项和一层子菜单。
    /// </summary>
    internal class MenuWindow : WinBase
    {
        internal class Item
        {
            public string Text = "";
            public uint Cmd;
            public bool Checked;
            public bool Enabled = true;
            public bool Separator;
            public bool Danger;
            public List<Item> Sub;

            public Item() { }
            public Item(string text, uint cmd) { Text = text; Cmd = cmd; }
            public static Item Sep() { Item i = new Item(); i.Separator = true; return i; }
        }

        private const int ITEM_H = 30;
        private const int SEP_H = 9;
        private const int PAD = 6;
        private const int PADX = 10;
        private const int CHECK_W = 22;
        private const int ARROW_W = 14;
        private const int MIN_W = 140;
        private const int SHADOW = 4;

        private List<Item> _items = new List<Item>();
        private List<Rectangle> _rows = new List<Rectangle>();
        private int _hot = -1;
        private bool _done;
        private uint _result;
        private Item _pendingSub;
        private int _wx, _wy;
        private bool _wasDown;      // 上一轮鼠标按键状态（用于检测"新按下"）
        private bool _outsideClick; // 本次关闭是因为点了外面（子菜单要把这个信号传回父菜单）

        // 分层窗口缓冲
        private IntPtr _rdc = IntPtr.Zero;
        private IntPtr _rdib = IntPtr.Zero;
        private IntPtr _rdibOld = IntPtr.Zero;
        private Bitmap _rbmp;
        private Graphics _rg;
        private int _cw, _ch;

        private static int _openCount;

        // 有菜单开着：主窗口这时不该再响应点击，否则会叠出第二个菜单
        public static bool AnyOpen { get { return _openCount > 0; } }

        public uint ShowModal(IntPtr owner, List<Item> items, int x, int y)
        {
            if (items == null || items.Count == 0) return 0;
            _items = items;
            _done = false;
            _result = 0;
            _hot = -1;
            _pendingSub = null;
            _outsideClick = false;

            int w, h;
            Measure(out w, out h);

            Rectangle wa = Screen();
            if (x + w > wa.Right) x = x - w;
            if (y + h > wa.Bottom) y = y - h;
            if (x < wa.Left) x = wa.Left;
            if (y < wa.Top) y = wa.Top;

            _openCount++;
            try
            {
                if (!Create("EsayTodoMenu", "esayTodo", x, y, w, h,
                    W.WS_POPUP, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST | W.WS_EX_LAYERED | W.WS_EX_NOACTIVATE))
                    return 0;

                _wx = x; _wy = y;
                Layout(w, h);
                Render();
                N.ShowWindow(_h, W.SW_SHOWNA);
                N.SetWindowPos(_h, W.HWND_TOPMOST, x, y, w, h, W.SWP_NOACTIVATE | W.SWP_SHOWWINDOW);

                // 不用 SetCapture：托盘/任务栏会抢走捕获，导致菜单关不掉。
                // 改成「点菜单内正常收消息 + 轮询全局鼠标，点外面就关」。
                _wasDown = IsMouseDown();

                MSG msg;
                while (!_done)
                {
                    bool got = false;
                    while (!_done && N.PeekMessage(out msg, IntPtr.Zero, 0, 0, 1))
                    {
                        // 菜单开着时点在外面：关掉菜单，并吞掉这次点击（不再传给主窗口）
                        if (msg.message == 0x0201 || msg.message == 0x0204)
                        {
                            if (!InWindow()) { _done = true; _outsideClick = true; break; }
                        }
                        got = true;
                        if (msg.message == 0x0012) { _done = true; break; }         // WM_QUIT
                        if (msg.message == W.WM_KEYDOWN && msg.wParam.ToInt32() == 27) { _done = true; break; }
                        N.TranslateMessage(ref msg);
                        N.DispatchMessage(ref msg);
                    }
                    if (_done) break;

                    if (_pendingSub != null) { OpenSub(); continue; }

                    bool down = IsMouseDown();
                    if (down && !_wasDown && !InWindow()) { _done = true; _outsideClick = true; }
                    _wasDown = down;
                    if (!got) System.Threading.Thread.Sleep(8);
                }
                return _result;
            }
            finally
            {
                _done = true;
                if (_h != IntPtr.Zero) N.DestroyWindow(_h);
                _h = IntPtr.Zero;
                ReleaseCache();
                _openCount--;
            }
        }

        private bool InWindow()
        {
            if (_h == IntPtr.Zero) return false;
            POINT p;
            N.GetCursorPos(out p);
            RECT rc;
            if (!N.GetWindowRect(_h, out rc)) return true;
            return p.x >= rc.left && p.x < rc.right && p.y >= rc.top && p.y < rc.bottom;
        }

        private void OpenSub()
        {
            Item it = _pendingSub;
            _pendingSub = null;
            if (it == null || it.Sub == null) return;

            int idx = _items.IndexOf(it);
            int ry = (idx >= 0 && idx < _rows.Count) ? _rows[idx].Y : 0;

            MenuWindow sub = new MenuWindow();
            // 先量一下子菜单多大，判断右侧放不放得下
            sub._items = it.Sub;
            int sw, sh;
            sub.Measure(out sw, out sh);
            sub._items = new List<Item>();

            Rectangle wa = Screen();
            int sx = _wx + _w - Ui.Px(4);          // 默认贴主菜单右边
            if (sx + sw > wa.Right)
            {
                sx = _wx - sw + Ui.Px(4);          // 右边放不下 → 翻到主菜单左边，不盖住主菜单
                if (sx < wa.Left) sx = wa.Left;
            }
            int sy = _wy + ry;
            if (sy + sh > wa.Bottom) sy = wa.Bottom - sh;
            if (sy < wa.Top) sy = wa.Top;
            uint res = sub.ShowModal(_h, it.Sub, sx, sy);

            // 子菜单是因为"点了外面"关闭的：一级菜单也一起关掉，不要把菜单留在屏幕上
            if (sub._outsideClick) { _done = true; _outsideClick = true; return; }
            if (res != 0) { _result = res; _done = true; return; }

            // 子菜单关掉、外层继续
            _hot = -1;
            _wasDown = IsMouseDown();
            Render();
        }

        private static bool IsMouseDown()
        {
            return ((N.GetAsyncKeyState(0x01) & 0x8000) != 0) || ((N.GetAsyncKeyState(0x02) & 0x8000) != 0);
        }

        private static Rectangle Screen()
        {
            RECT r;
            if (N.SystemParametersInfo(0x0030, 0, out r, 0))
                return new Rectangle(r.left, r.top, r.right - r.left, r.bottom - r.top);
            return new Rectangle(0, 0, 1920, 1040);
        }

        private void Measure(out int w, out int h)
        {
            int wid = Ui.Px(MIN_W);
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    for (int i = 0; i < _items.Count; i++)
                    {
                        Item it = _items[i];
                        if (it.Separator) continue;
                        int tw = (int)Math.Ceiling(T.MeasureW(g, it.Text, T.Body));
                        int need = Ui.Px(PADX) + Ui.Px(CHECK_W) + tw + Ui.Px(PADX) + Ui.Px(8)
                                   + (it.Sub != null ? Ui.Px(ARROW_W) : 0);
                        if (need > wid) wid = need;
                    }
                }
            }
            catch { }

            Rectangle wa = Screen();
            int limit = (int)(wa.Width * 0.4f);
            if (wid > limit) wid = limit;

            int hh = Ui.Px(PAD) * 2;
            for (int i = 0; i < _items.Count; i++)
                hh += _items[i].Separator ? Ui.Px(SEP_H) : Ui.Px(ITEM_H);

            w = wid;
            h = hh + Ui.Px(SHADOW);
        }

        private void Layout(int w, int h)
        {
            _rows.Clear();
            int y = Ui.Px(PAD);
            for (int i = 0; i < _items.Count; i++)
            {
                int ih = _items[i].Separator ? Ui.Px(SEP_H) : Ui.Px(ITEM_H);
                _rows.Add(new Rectangle(Ui.Px(2), y, w - Ui.Px(4), ih));
                y += ih;
            }
        }

        private int RowAt(int x, int y)
        {
            for (int i = 0; i < _rows.Count; i++)
                if (_rows[i].Contains(x, y)) return i;
            return -1;
        }

        // ------------------------------------------------------------ 渲染
        private void Render()
        {
            if (_h == IntPtr.Zero) return;
            int w = _w, h = _hgt;
            if (w <= 0 || h <= 0) return;
            if (!EnsureCache(w, h)) return;

            _rg.Clear(Color.Transparent);

            int rad = Ui.Px(12);
            int cardH = h - Ui.Px(SHADOW);
            // 柔和投影
            for (int i = SHADOW; i >= 1; i--)
            {
                int a = 26 - i * 4;
                if (a < 6) a = 6;
                T.FillRound(_rg, new Rectangle(Ui.Px(i), Ui.Px(i) + Ui.Px(1), w - Ui.Px(i) * 2, cardH - Ui.Px(i)),
                    rad, Color.FromArgb(a, T.Shadow.R, T.Shadow.G, T.Shadow.B));
            }
            T.FillRound(_rg, new Rectangle(0, 0, w, cardH), rad, T.Card);
            T.StrokeRound(_rg, new Rectangle(0, 0, w - 1, cardH - 1), rad, T.Border, 1f);

            float lw = Math.Max(1f, Ui.Scale);
            for (int i = 0; i < _items.Count && i < _rows.Count; i++)
            {
                Item it = _items[i];
                Rectangle r = _rows[i];
                if (it.Separator)
                {
                    using (Pen p = new Pen(T.Border, lw))
                        _rg.DrawLine(p, r.X + Ui.Px(8), r.Y + r.Height / 2, r.Right - Ui.Px(8), r.Y + r.Height / 2);
                    continue;
                }

                if (i == _hot && it.Enabled)
                    T.FillRound(_rg, r, Ui.Px(8), T.RowHover);

                Color c = !it.Enabled ? T.TextDone : (it.Danger ? T.Danger : T.Text);
                Font f = it.Checked ? T.BodyBold : T.Body;
                int tx = r.X + Ui.Px(PADX) + Ui.Px(CHECK_W);

                if (it.Checked)
                {
                    int s = Ui.Px(13);
                    Rectangle box = new Rectangle(r.X + Ui.Px(PADX) + Ui.Px(3), r.Y + (r.Height - s) / 2, s, s);
                    T.Check(_rg, box, T.Accent, Math.Max(1.3f, 1.6f * Ui.Scale));
                }

                int tw = r.Right - Ui.Px(PADX) - tx - (it.Sub != null ? Ui.Px(ARROW_W) : 0);
                T.TextLeft(_rg, it.Text, f, c, tx, r.Y, tw, r.Height);

                if (it.Sub != null)
                    T.TextCenter(_rg, "›", T.Body, T.Faint,
                        new Rectangle(r.Right - Ui.Px(PADX) - Ui.Px(ARROW_W), r.Y, Ui.Px(ARROW_W), r.Height));
            }

            IntPtr screenDC = N.GetDC(IntPtr.Zero);
            try
            {
                POINT dst = new POINT(_wx, _wy);
                POINT src = new POINT(0, 0);
                SIZE size = new SIZE(w, h);
                BLENDFUNCTION bf = new BLENDFUNCTION();
                bf.BlendOp = 0;
                bf.BlendFlags = 0;
                bf.SourceConstantAlpha = 255;
                bf.AlphaFormat = 1;
                N.UpdateLayeredWindow(_h, screenDC, ref dst, ref size, _rdc, ref src, 0, ref bf, W.ULW_ALPHA);
            }
            catch (Exception ex)
            {
                Log.Write("菜单渲染失败: " + ex.Message);
            }
            finally
            {
                N.ReleaseDC(IntPtr.Zero, screenDC);
            }
        }

        private bool EnsureCache(int w, int h)
        {
            if (_rdc != IntPtr.Zero && _cw == w && _ch == h) return true;
            ReleaseCache();

            IntPtr screen = N.GetDC(IntPtr.Zero);
            try
            {
                _rdc = N.CreateCompatibleDC(screen);
                if (_rdc == IntPtr.Zero) return false;

                BITMAPINFO bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h;
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0;

                IntPtr bits;
                _rdib = N.CreateDIBSection(_rdc, ref bmi, 0, out bits, IntPtr.Zero, 0);
                if (_rdib == IntPtr.Zero)
                {
                    N.DeleteDC(_rdc);
                    _rdc = IntPtr.Zero;
                    return false;
                }
                _rdibOld = N.SelectObject(_rdc, _rdib);

                _rbmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
                _rg = Graphics.FromImage(_rbmp);
                _rg.SmoothingMode = SmoothingMode.AntiAlias;
                _rg.CompositingQuality = CompositingQuality.HighQuality;
                _rg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                _rg.PixelOffsetMode = PixelOffsetMode.None;

                _cw = w; _ch = h;
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("菜单缓冲创建失败: " + ex.Message);
                ReleaseCache();
                return false;
            }
            finally
            {
                N.ReleaseDC(IntPtr.Zero, screen);
            }
        }

        private void ReleaseCache()
        {
            if (_rg != null) { _rg.Dispose(); _rg = null; }
            if (_rbmp != null) { _rbmp.Dispose(); _rbmp = null; }
            try
            {
                if (_rdc != IntPtr.Zero)
                {
                    if (_rdib != IntPtr.Zero)
                    {
                        N.SelectObject(_rdc, _rdibOld);
                        N.DeleteObject(_rdib);
                        _rdib = IntPtr.Zero;
                    }
                    N.DeleteDC(_rdc);
                    _rdc = IntPtr.Zero;
                }
            }
            catch { }
            _cw = 0; _ch = 0;
        }

        // ------------------------------------------------------------ 消息
        protected override IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            switch (m)
            {
                case W.WM_ERASEBKGND:
                    return new IntPtr(1);

                case W.WM_MOUSEMOVE:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        int idx = RowAt(x, y);
                        if (idx >= 0 && idx < _items.Count && (_items[idx].Separator || !_items[idx].Enabled)) idx = -1;
                        if (idx != _hot)
                        {
                            _hot = idx;
                            Render();
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_LBUTTONDOWN:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        if (x < 0 || y < 0 || x >= _w || y >= _hgt)
                        {
                            _done = true;      // 点在外面：关掉菜单，并吃掉这次点击
                            _outsideClick = true;
                            return IntPtr.Zero;
                        }
                        break;
                    }

                case W.WM_LBUTTONUP:
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        if (x < 0 || y < 0 || x >= _w || y >= _hgt) { _done = true; return IntPtr.Zero; }

                        int idx = RowAt(x, y);
                        if (idx >= 0 && idx < _items.Count)
                        {
                            Item it = _items[idx];
                            if (!it.Separator && it.Enabled)
                            {
                                if (it.Sub != null)
                                {
                                    _pendingSub = it;
                                    return IntPtr.Zero;
                                }
                                _result = it.Cmd;
                                _done = true;
                            }
                        }
                        return IntPtr.Zero;
                    }

                case 0x0204:              // WM_RBUTTONDOWN
                    {
                        int x = (short)(l.ToInt64() & 0xFFFF);
                        int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
                        if (x < 0 || y < 0 || x >= _w || y >= _hgt) { _done = true; return IntPtr.Zero; }
                        break;
                    }
            }
            return base.WndProc(h, m, w, l);
        }
    }
}
