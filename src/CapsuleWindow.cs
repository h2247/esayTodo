using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EsayTodo
{
    /// <summary>
    /// 常驻贴边的独立小胶囊窗口（34×34 半圆）。
    /// 面板窗口独立存在，胶囊只管自己：吸附、拖动、闲置淡出、全屏避让、点开清单菜单。
    /// </summary>
    internal class CapsuleWindow : WinBase
    {
        private const int TIMER_TICK = 1;
        private int _tickMs = 200;        // 当前定时器间隔（全屏隐藏时降到 3 秒，减少唤醒）
        private const int CAP_FADE_DELAY = 500;

        private Store _s;
        private MainWindow _panel;

        private string _side = "right";
        private int _edgePos;
        private bool _pressed, _moved, _dragging;
        private bool _hiddenByFs;
        private bool _menuOpen;
        private bool _menuBeforeDrag;
        private POINT _down;

        private int _alpha = 255;
        private int _alphaTarget = 255;
        private int _idleAt;
        private int _lastTrim;

        // 分层窗口渲染缓存
        private IntPtr _rdc = IntPtr.Zero;
        private IntPtr _rdib = IntPtr.Zero;
        private IntPtr _rdibOld = IntPtr.Zero;
        private Bitmap _rbmp;
        private Graphics _rg;
        private Bitmap _rbig;
        private Graphics _rbigG;
        private int _cw, _ch, _css;

        public string Side { get { return _side; } }

        private float CapScale
        {
            get
            {
                double v = _s.S.CapsuleScale;
                if (v < 0.75) v = 0.75;
                if (v > 1.60) v = 1.60;
                return (float)v;
            }
        }

        private int CapSize { get { return Ui.Pxf(34 * CapScale); } }

        public bool Create(Store s, MainWindow panel)
        {
            _s = s;
            _panel = panel;

            string side = s.S.CapsuleSide;
            if (side != "left" && side != "right" && side != "top" && side != "bottom") side = "right";
            _side = side;

            int size = CapSize;
            Rectangle wa = Screen();
            int ex = s.S.CapsuleLeft >= 0 ? (int)(s.S.CapsuleLeft * Ui.Scale) : -1;
            int ey = s.S.CapsuleTop >= 0 ? (int)(s.S.CapsuleTop * Ui.Scale) : -1;
            _edgePos = (_side == "left" || _side == "right") ? ey : ex;
            if (_edgePos < 0) _edgePos = (_side == "left" || _side == "right")
                ? wa.Top + wa.Height / 3
                : wa.Left + wa.Width / 2;

            Rectangle r = CapsuleRect();
            if (!base.Create("EsayTodoCapsule", "esayTodo", r.X, r.Y, size, size,
                W.WS_POPUP, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST | W.WS_EX_LAYERED))
                return false;

            _idleAt = Environment.TickCount;
            EnterLayered();
            Render();
            N.ShowWindow(_h, W.SW_SHOWNA);
            N.SetTimer(_h, new IntPtr(TIMER_TICK), 200, IntPtr.Zero);
            return true;
        }

        private static Rectangle Screen()
        {
            RECT r;
            if (N.SystemParametersInfo(0x0030, 0, out r, 0))
                return new Rectangle(r.left, r.top, r.right - r.left, r.bottom - r.top);
            return new Rectangle(0, 0, 1920, 1040);
        }

        public Rectangle ScreenRect()
        {
            RECT rc;
            if (N.GetWindowRect(_h, out rc))
                return new Rectangle(rc.left, rc.top, rc.right - rc.left, rc.bottom - rc.top);
            return CapsuleRect();
        }

        private Rectangle CapsuleRect()
        {
            Rectangle wa = Screen();
            int size = CapSize;
            int x, y;
            if (_side == "left") { x = wa.Left; y = _edgePos; }
            else if (_side == "right") { x = wa.Right - size; y = _edgePos; }
            else if (_side == "top") { x = _edgePos; y = wa.Top; }
            else { x = _edgePos; y = wa.Bottom - size; }

            if (_side == "left" || _side == "right")
            {
                if (y < wa.Top) y = wa.Top;
                if (y + size > wa.Bottom) y = wa.Bottom - size;
            }
            else
            {
                if (x < wa.Left) x = wa.Left;
                if (x + size > wa.Right) x = wa.Right - size;
            }
            return new Rectangle(x, y, size, size);
        }

        private void ApplyPos()
        {
            Rectangle r = CapsuleRect();
            N.SetWindowPos(_h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height,
                W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            N.SetWindowPos(_h, W.HWND_TOPMOST, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
            Render();
        }

        private void SavePos()
        {
            Rectangle r = CapsuleRect();
            _s.S.CapsuleSide = _side;
            _s.S.CapsuleLeft = r.X / (double)Ui.Scale;
            _s.S.CapsuleTop = r.Y / (double)Ui.Scale;
            _s.Save();
        }

        public void SetMenuOpen(bool open)
        {
            if (_menuOpen == open) return;
            _menuOpen = open;
            if (open) _alphaTarget = 255;
            Render();
        }

        public void ApplyVisual()
        {
            ApplyPos();
        }

        public void BringToFront()
        {
            if (_h == IntPtr.Zero) return;
            N.SetWindowPos(_h, W.HWND_TOPMOST, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
        }

        public void HideNow()
        {
            N.KillTimer(_h, new IntPtr(TIMER_TICK));
            ReleaseCache();
            N.DestroyWindow(_h);
        }

        // ------------------------------------------------------------ 渲染
        private void EnterLayered()
        {
            IntPtr ex = N.GetWindowLongPtrSafe(_h, W.GWL_EXSTYLE);
            N.SetWindowLongPtr(_h, W.GWL_EXSTYLE, new IntPtr(ex.ToInt64() | (long)W.WS_EX_LAYERED));
            N.SetWindowPos(_h, IntPtr.Zero, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOZORDER | W.SWP_NOACTIVATE | W.SWP_FRAMECHANGED);
            N.RemoveWindowBorder(_h);
        }

        private void Render()
        {
            if (_h == IntPtr.Zero) return;
            int w = _w, h = _hgt;
            if (w <= 0 || h <= 0) return;

            int ss = _s.S.CapsuleSmooth;
            if (ss < 1) ss = 1;
            if (ss > 4) ss = 4;
            if (!EnsureCache(w, h, ss)) return;

            if (ss > 1)
            {
                _rbigG.ResetTransform();
                _rbigG.Clear(Color.Transparent);
                _rbigG.ScaleTransform(ss, ss);
                PaintCapsule(_rbigG, w, h);

                _rg.CompositingMode = CompositingMode.SourceCopy;
                _rg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                _rg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                _rg.DrawImage(_rbig, new Rectangle(0, 0, w, h));
                _rg.CompositingMode = CompositingMode.SourceOver;
            }
            else
            {
                _rg.Clear(Color.Transparent);
                PaintCapsule(_rg, w, h);
            }

            RECT rc;
            N.GetWindowRect(_h, out rc);
            IntPtr screenDC = N.GetDC(IntPtr.Zero);
            try
            {
                POINT dst = new POINT(rc.left, rc.top);
                POINT src = new POINT(0, 0);
                SIZE size = new SIZE(w, h);
                BLENDFUNCTION bf = new BLENDFUNCTION();
                bf.BlendOp = 0;
                bf.BlendFlags = 0;
                int a = _alpha;
                if (a < 0) a = 0;
                if (a > 255) a = 255;
                bf.SourceConstantAlpha = (byte)a;
                bf.AlphaFormat = 1;
                N.UpdateLayeredWindow(_h, screenDC, ref dst, ref size, _rdc, ref src, 0, ref bf, W.ULW_ALPHA);
            }
            catch (Exception ex)
            {
                Log.Write("胶囊渲染失败: " + ex.Message);
            }
            finally
            {
                N.ReleaseDC(IntPtr.Zero, screenDC);
            }
        }

        private void PaintCapsule(Graphics g, int w, int h)
        {
            int rad = Math.Min(w, h) / 2;
            int flat = 0;
            if (_side == "right") flat = 2;
            else if (_side == "left") flat = 1;
            else if (_side == "top") flat = 3;
            else flat = 4;
            T.FillEdge(g, new Rectangle(-1, -1, w + 2, h + 2), rad + 1, flat, T.Capsule);

            float a = Math.Max(1f, Ui.Scale);
            float ax = w / 2f, ay = h / 2f;

            PointF[] tri = new PointF[3];
            if (_menuOpen)
            {
                tri[0] = new PointF(ax - 4.5f * a, ay - 2f * a);
                tri[1] = new PointF(ax + 4.5f * a, ay - 2f * a);
                tri[2] = new PointF(ax, ay + 3.5f * a);
            }
            else if (_side == "left" || _side == "right")
            {
                float d = (_side == "left") ? 1f : -1f;
                tri[0] = new PointF(ax - 2 * a * d, ay - 4.5f * a);
                tri[1] = new PointF(ax - 2 * a * d, ay + 4.5f * a);
                tri[2] = new PointF(ax + 3.5f * a * d, ay);
            }
            else
            {
                float d = (_side == "top") ? 1f : -1f;
                tri[0] = new PointF(ax - 4.5f * a, ay - 2 * a * d);
                tri[1] = new PointF(ax + 4.5f * a, ay - 2 * a * d);
                tri[2] = new PointF(ax, ay + 3.5f * a * d);
            }
            using (SolidBrush b = new SolidBrush(T.AccentDeep))
            {
                g.FillPolygon(b, tri);
            }
        }

        private bool EnsureCache(int w, int h, int ss)
        {
            if (_rdc != IntPtr.Zero && _cw == w && _ch == h && _css == ss) return true;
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

                if (ss > 1)
                {
                    _rbig = new Bitmap(w * ss, h * ss, PixelFormat.Format32bppPArgb);
                    _rbigG = Graphics.FromImage(_rbig);
                    _rbigG.SmoothingMode = SmoothingMode.AntiAlias;
                    _rbigG.CompositingQuality = CompositingQuality.HighQuality;
                    _rbigG.PixelOffsetMode = PixelOffsetMode.None;
                }

                _cw = w; _ch = h; _css = ss;
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("胶囊资源创建失败: " + ex.Message);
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
            if (_rbigG != null) { _rbigG.Dispose(); _rbigG = null; }
            if (_rbig != null) { _rbig.Dispose(); _rbig = null; }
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
            _cw = 0; _ch = 0; _css = 0;
        }

        // ------------------------------------------------------------ 定时任务
        private void SetTickRate(int ms)
        {
            if (_tickMs == ms || _h == IntPtr.Zero) return;
            _tickMs = ms;
            N.KillTimer(_h, new IntPtr(TIMER_TICK));
            N.SetTimer(_h, new IntPtr(TIMER_TICK), (uint)ms, IntPtr.Zero);
        }

        private void Tick()
        {
            bool fs = _s.S.CapsuleHideFullScreen && IsFullScreenApp();
            if (fs != _hiddenByFs)
            {
                _hiddenByFs = fs;
                if (fs)
                {
                    N.ShowWindow(_h, W.SW_HIDE);
                    N.TrimWorkingSet();
                    SetTickRate(3000);       // 全屏游戏：每 3 秒醒一次检查是否退出就够，别一直把页面拉回内存
                    if (_panel != null) _panel.SetMenuForFullScreen(false);   // 菜单也不挡游戏
                }
                else
                {
                    SetTickRate(200);
                    N.ShowWindow(_h, W.SW_SHOWNA);
                    N.TrimWorkingSet();
                    if (_panel != null) _panel.SetMenuForFullScreen(true);
                }
            }
            if (fs) { N.TrimWorkingSet(); return; }   // 每次醒来检查完立刻把页面还给系统

            POINT cur;
            N.GetCursorPos(out cur);
            Rectangle r = ScreenRect();
            r.Inflate(Ui.Px(8), Ui.Px(8));
            bool hover = r.Contains(new Point(cur.x, cur.y));

            if (hover || _menuOpen)
            {
                _idleAt = Environment.TickCount;
                _alphaTarget = 255;
            }
            else if (unchecked(Environment.TickCount - _idleAt) >= CAP_FADE_DELAY)
            {
                _alphaTarget = (int)Math.Round(_s.S.CapsuleIdleAlpha * 2.55);
            }

            if (_alpha != _alphaTarget)
            {
                int d = _alphaTarget - _alpha;
                int step = Math.Abs(d) / 3;
                if (step < 6) step = 6;
                if (d > 0) _alpha = Math.Min(_alphaTarget, _alpha + step);
                else _alpha = Math.Max(_alphaTarget, _alpha - step);
                Render();
            }

            if (hover || _menuOpen) _lastTrim = Environment.TickCount;
            else
            {
                int gap = unchecked(Environment.TickCount - _lastTrim);
                if (gap > 300000) { _lastTrim = Environment.TickCount; N.TrimWorkingSet(); }
                else if (gap < 0) _lastTrim = Environment.TickCount;
            }
        }

        private bool IsFullScreenApp()
        {
            try
            {
                IntPtr fg = N.GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == _h) return false;
                if (_panel != null && fg == _panel.Handle) return false;
                System.Text.StringBuilder sb = new System.Text.StringBuilder(64);
                N.GetClassName(fg, sb, 64);
                string cls = sb.ToString();
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
                RECT r;
                if (!N.GetWindowRect(fg, out r)) return false;
                int sw = N.GetSystemMetrics(0);
                int sh = N.GetSystemMetrics(1);
                if (sw <= 0 || sh <= 0) return false;
                return r.left <= 0 && r.top <= 0 && r.right >= sw && r.bottom >= sh;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ 吸附
        private void Snap()
        {
            _dragging = false;
            RECT rc;
            N.GetWindowRect(_h, out rc);
            Rectangle wa = Screen();
            int cx = rc.left + _w / 2;
            int cy = rc.top + _hgt / 2;
            int dL = cx - wa.Left;
            int dR = wa.Right - cx;
            int dT = cy - wa.Top;
            int dB = wa.Bottom - cy;
            int m = Math.Min(Math.Min(dL, dR), Math.Min(dT, dB));

            if (m == dL) { _side = "left"; _edgePos = rc.top; }
            else if (m == dR) { _side = "right"; _edgePos = rc.top; }
            else if (m == dT) { _side = "top"; _edgePos = rc.left; }
            else { _side = "bottom"; _edgePos = rc.left; }

            ApplyPos();
            SavePos();
            if (_menuBeforeDrag)
            {
                _menuBeforeDrag = false;
                if (_panel != null) _panel.OpenMenuFromCapsule(this);
            }
        }

        // ------------------------------------------------------------ 消息
        protected override IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            switch (m)
            {
                case W.WM_ERASEBKGND:
                    return new IntPtr(1);

                case W.WM_PAINT:
                    {
                        PAINTSTRUCT ps;
                        N.BeginPaint(_h, out ps);
                        N.EndPaint(_h, ref ps);
                        return IntPtr.Zero;
                    }

                case W.WM_SIZE:
                    _w = (int)(l.ToInt64() & 0xFFFF);
                    _hgt = (int)((l.ToInt64() >> 16) & 0xFFFF);
                    ReleaseCache();
                    Render();
                    return IntPtr.Zero;

                case W.WM_TIMER:
                    if (w.ToInt64() == TIMER_TICK) { Tick(); return IntPtr.Zero; }
                    break;

                case W.WM_LBUTTONDOWN:
                case W.WM_LBUTTONDBLCLK:      // 快速连点时第二下会变成 DBLCLK，一样当按下处理
                    N.GetCursorPos(out _down);
                    _pressed = true;
                    _moved = false;
                    N.SetCapture(_h);
                    return IntPtr.Zero;

                case W.WM_MOUSEMOVE:
                    if (_pressed)
                    {
                        POINT cur;
                        N.GetCursorPos(out cur);
                        int dx = cur.x - _down.x;
                        int dy = cur.y - _down.y;
                        if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)
                        {
                            _moved = true;
                            _pressed = false;
                            _dragging = true;
                            // 拖动时菜单先藏起来，松手后跟着胶囊重新出现
                            _menuBeforeDrag = (_panel != null && _panel.MenuOpen);
                            if (_panel != null) _panel.CloseMenu();
                            N.ReleaseCapture();
                            IntPtr lp = new IntPtr((cur.y << 16) | (cur.x & 0xFFFF));
                            N.SendMessage(_h, 0x00A1, new IntPtr(W.HTCAPTION), lp);
                        }
                    }
                    return IntPtr.Zero;

                case W.WM_LBUTTONUP:
                    if (!_pressed) return IntPtr.Zero;
                    _pressed = false;
                    N.ReleaseCapture();
                    if (_moved) return IntPtr.Zero;
                    if (_panel != null) _panel.OpenMenuFromCapsule(this);
                    return IntPtr.Zero;

                case W.WM_RBUTTONUP:
                    if (_panel != null) _panel.ShowPanelMenuAtCursor();
                    return IntPtr.Zero;

                case W.WM_EXITSIZEMOVE:
                    if (_dragging) Snap();
                    break;

                case W.WM_DESTROY:
                    N.KillTimer(_h, new IntPtr(TIMER_TICK));
                    ReleaseCache();
                    break;
            }
            return base.WndProc(h, m, w, l);
        }
    }
}
