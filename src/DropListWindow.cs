using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EsayTodo
{
    /// <summary>
    /// 胶囊点开的清单菜单：每枚清单是一颗独立小白胶囊，背景完全透明（分层窗口逐像素渲染）。
    /// 菜单贴屏幕边，鼠标移到某颗上它从边缘滑出来一点（原来给胶囊的伸缩效果搬到了这里），
    /// 右侧显示该清单未完成的待办数量。
    /// </summary>
    internal class DropListWindow : WinBase
    {
        private const int MAX_ROWS = 12;
        private const int ROW_H = 27;
        private const int GAP_Y = 5;
        private const int PAD = 3;
        private const int SLIDE = 8;      // 悬停滑出距离
        private const int SLIDE_MS = 110;
        private const int TIMER_ANIM = 1;
        private const int TIMER_TWEEN = 2;
        private const int TWEEN_MS = 170;      // 参考时长：用来折算移动速度
        private const int WM_MOUSELEAVE = 0x02A3;
        private const int TME_LEAVE = 0x00000002;

        private MainWindow _owner;
        private Store _s;
        private Rectangle _capRect = Rectangle.Empty;
        private string _side = "";
        private List<TodoList> _lists = new List<TodoList>();
        private List<Rectangle> _rows = new List<Rectangle>();
        private List<int> _wids = new List<int>();
        private List<int> _counts = new List<int>();
        private List<int> _nameW = new List<int>();
        private List<int> _numW = new List<int>();
        private int _hotRow = -1;
        private bool _dead;
        private bool _closing;                                  // 正在收回（走到位就销毁）
        private bool _openTarget = true;                        // 动画目标：true 展开 / false 收回
        private float _twSpeed = 1f;                            // 像素 / 毫秒
        private int _twLast;

        private int _dirX = -1;           // -1: 往左滑  +1: 往右滑
        private float _off;
        private float _offFrom;
        private int _animStart;
        private int _wx, _wy;
        private int _flat = 2;
        private float _fade = 1f;
        private bool _tracking;
        private float _drawX, _drawY;
        private float _drawFromX, _drawFromY;

        // 分层窗口渲染缓存
        private IntPtr _rdc = IntPtr.Zero;
        private IntPtr _rdib = IntPtr.Zero;
        private IntPtr _rdibOld = IntPtr.Zero;
        private Bitmap _rbmp;
        private Graphics _rg;
        private int _cw, _ch;

        public bool Open(MainWindow owner, Rectangle capRect, string side)
        {
            _owner = owner;
            _s = owner.Data;
            _capRect = capRect;
            _side = side;

            int w, h, x, y;
            ComputeLayout(out w, out h, out x, out y);

            if (!Create("EsayTodoDrop", "esayTodo", x, y, w, h,
                W.WS_POPUP, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST | W.WS_EX_LAYERED | W.WS_EX_NOACTIVATE))
            {
                _owner = null;
                return false;
            }

            _wx = x; _wy = y;
            _fade = 0f;

            // 抽屉效果：整块内容从贴的那个边外面滑进来
            bool vertical = (_side == "top" || _side == "bottom");
            if (vertical) { _drawFromX = 0; _drawFromY = (_side == "top") ? -h : h; }
            else { _drawFromX = (_dirX < 0) ? w : -w; _drawFromY = 0; }
            _drawX = _drawFromX;
            _drawY = _drawFromY;
            _openTarget = true;
            _closing = false;

            Layout();
            Render();
            StartTween();
            N.ShowWindow(_h, W.SW_SHOWNA);
            return true;
        }

        // 胶囊位置变了（被拖动）后同步锚点，保证 Sync 重算位置时贴着胶囊
        public void UpdateAnchor(Rectangle capRect)
        {
            _capRect = capRect;
        }

        // 清单被增删改、或者当前清单变了之后调用：菜单是常驻窗口，内容不会自己更新
        public void Sync()
        {
            if (_h == IntPtr.Zero || _s == null) return;
            int w, h, x, y;
            ComputeLayout(out w, out h, out x, out y);
            if (w != _w || h != _hgt || x != _wx || y != _wy)
            {
                _w = w; _hgt = h; _wx = x; _wy = y;
                if (_hotRow >= _lists.Count) { _hotRow = -1; _off = 0f; }
                N.SetWindowPos(_h, IntPtr.Zero, x, y, w, h, W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            }
            Layout();
            Render();
        }

        // 读数据 + 算窗口尺寸 + 算窗口位置（Open 和 Sync 共用）
        private void ComputeLayout(out int w, out int h, out int x, out int y)
        {
            _lists = new List<TodoList>(_s.Lists);
            if (_lists.Count > MAX_ROWS) _lists = _lists.GetRange(0, MAX_ROWS);

            _wids.Clear();
            _counts.Clear();
            _nameW.Clear();
            _numW.Clear();
            int maxW = Ui.Px(100);
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    for (int i = 0; i < _lists.Count; i++)
                    {
                        int tw = (int)Math.Ceiling(T.MeasureW(g, _lists[i].Name, T.Body));
                        int c = CountOf(_lists[i].Id);
                        int cw = (c > 0) ? (int)Math.Ceiling(T.MeasureW(g, c.ToString(), T.Mini)) : 0;
                        // |✓ 文字 数字| —— 左右只留 3px，内容紧贴边缘
                        int wid = Ui.Px(3) + Ui.Px(13) + Ui.Px(2) + tw
                                  + (c > 0 ? Ui.Px(3) + cw : 0) + Ui.Px(3);
                        _nameW.Add(tw);
                        _numW.Add(cw);
                        _wids.Add(wid);
                        _counts.Add(c);
                        if (wid > maxW) maxW = wid;
                    }
                }
            }
            catch
            {
                for (int i = 0; i < _lists.Count; i++) { _wids.Add(Ui.Px(90)); _counts.Add(0); _nameW.Add(Ui.Px(60)); _numW.Add(0); }
                maxW = Ui.Px(90);
            }

            int rowH = Ui.Px(ROW_H);
            int gapY = Ui.Px(GAP_Y);
            int pad = Ui.Px(PAD);
            int slide = Ui.Px(SLIDE);
            int n = Math.Max(1, _lists.Count);
            h = pad * 2 + n * rowH + (n - 1) * gapY;

            Rectangle wa = Screen();
            bool vertical = (_side == "top" || _side == "bottom");
            bool rightSide = !vertical && ((_side == "right") ||
                (_capRect.X + _capRect.Width / 2 > wa.Left + wa.Width / 2));

            if (vertical) { _dirX = 0; _flat = (_side == "top") ? 3 : 4; }
            else { _dirX = rightSide ? -1 : 1; _flat = rightSide ? 2 : 1; }

            // 只有左右贴边才需要给滑出留空间
            w = maxW + Ui.Px(2) + (vertical ? 0 : slide);

            if (vertical)
            {
                x = _capRect.X + _capRect.Width / 2 - w / 2;
                y = (_side == "top") ? _capRect.Bottom : _capRect.Top - h;
            }
            else
            {
                x = rightSide ? wa.Right - w : wa.Left;   // 贴屏幕边，不留缝
                y = _capRect.Bottom;
                if (y + h > wa.Bottom) y = _capRect.Top - h;   // 下面放不下就翻到上方
            }
            if (y < wa.Top) y = wa.Top;
            if (y + h > wa.Bottom) y = wa.Bottom - h;
            if (x < wa.Left) x = wa.Left;
            if (x + w > wa.Right) x = wa.Right - w;
        }

        private int CountOf(string listId)
        {
            int n = 0;
            for (int i = 0; i < _s.Todos.Count; i++)
            {
                if (_s.Todos[i].ListId == listId && !_s.Todos[i].Done) n++;
            }
            return n;
        }

        public void CloseNow()
        {
            Close();
        }

        public bool IsClosing { get { return _closing; } }

        // 收回：改目标为"关"，补间会从当前位移/透明度一路滑回去，走到位再销毁
        public void CloseAnimated()
        {
            if (_h == IntPtr.Zero || _dead || _closing) return;
            _closing = true;
            _openTarget = false;
            N.KillTimer(_h, new IntPtr(TIMER_ANIM));
            StartTween();
        }

        // 收回途中又点了胶囊：目标改成"开"，从当前位置原路滑回来
        public void CancelClose()
        {
            if (!_closing || _h == IntPtr.Zero) return;
            _closing = false;
            _openTarget = true;
            StartTween();
        }

        // 速度制：值始终以恒定速度追"最新目标"。连点时目标一变就直接接着追，前面的操作不用走完
        private void StartTween()
        {
            float span = Math.Max(1f, Math.Max(Math.Abs(_drawFromX), Math.Abs(_drawFromY)));
            _twSpeed = span / TWEEN_MS;
            _twLast = Environment.TickCount;
            N.SetTimer(_h, new IntPtr(TIMER_TWEEN), 16, IntPtr.Zero);
        }

        private void TweenTick()
        {
            int now = Environment.TickCount;
            float dt = unchecked(now - _twLast);
            if (dt < 0f) dt = 0f;
            if (dt > 50f) dt = 50f;
            _twLast = now;

            float tx = _openTarget ? 0f : _drawFromX;
            float ty = _openTarget ? 0f : _drawFromY;
            float tf = _openTarget ? 1f : 0f;

            float span = Math.Max(1f, Math.Max(Math.Abs(_drawFromX), Math.Abs(_drawFromY)));
            float d = Math.Max(Math.Max(Math.Abs(tx - _drawX), Math.Abs(ty - _drawY)), Math.Abs(tf - _fade) * span);
            float step = _twSpeed * dt;

            if (step >= d)
            {
                _drawX = tx; _drawY = ty; _fade = tf;
                Render();
                N.KillTimer(_h, new IntPtr(TIMER_TWEEN));
                if (!_openTarget) Close();
                return;
            }
            if (d > 0.001f)
            {
                float k = step / d;
                _drawX += (tx - _drawX) * k;
                _drawY += (ty - _drawY) * k;
                _fade += (tf - _fade) * k;
            }
            Render();
        }

        // 全屏游戏时临时藏起来，退出全屏再放回来（不销毁，状态全保留）
        public void HideTemp()
        {
            if (_h != IntPtr.Zero) N.ShowWindow(_h, W.SW_HIDE);
        }

        public void ShowTemp()
        {
            if (_h == IntPtr.Zero) return;
            N.ShowWindow(_h, W.SW_SHOWNA);
            N.SetWindowPos(_h, W.HWND_TOPMOST, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
            Render();
        }

        public void BringToFront()
        {
            if (_h == IntPtr.Zero) return;
            N.SetWindowPos(_h, W.HWND_TOPMOST, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
        }

        public void Refresh()
        {
            Sync();
        }

        private void Close()
        {
            if (_dead) return;
            _dead = true;
            if (_owner != null) _owner.OnDropClosed(this);
            _owner = null;
            N.DestroyWindow(_h);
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
            int rowH = Ui.Px(ROW_H);
            int gapY = Ui.Px(GAP_Y);
            int pad = Ui.Px(PAD);
            _rows.Clear();
            int y = pad;
            for (int i = 0; i < _lists.Count; i++)
            {
                int wid = (i < _wids.Count) ? _wids[i] : Ui.Px(100);
                int x;
                if (_dirX < 0) x = _w - Ui.Px(1) - wid;      // 贴右：右边缘齐屏
                else if (_dirX > 0) x = Ui.Px(1);            // 贴左：左边缘齐屏
                else x = (_w - wid) / 2;                     // 贴上下：居中
                _rows.Add(new Rectangle(x, y, wid, rowH));
                y += rowH + gapY;
            }
        }

        // ------------------------------------------------------------ 渲染
        private void Render()
        {
            if (_h == IntPtr.Zero) return;
            int w = _w, h = _hgt;
            if (w <= 0 || h <= 0) return;
            if (!EnsureCache(w, h)) return;

            _rg.Clear(Color.Transparent);
            _rg.ResetTransform();
            if (_drawX != 0f || _drawY != 0f) _rg.TranslateTransform(_drawX, _drawY);
            for (int i = 0; i < _rows.Count && i < _lists.Count; i++)
            {
                Rectangle r = _rows[i];
                if (i == _hotRow)
                {
                    int e = Ui.Px(2);
                    int dx = (int)Math.Round(_off) * _dirX;
                    r = new Rectangle(r.X + dx - e, r.Y - e, r.Width + e * 2, r.Height + e * 2);
                }
                PaintChip(_rg, r, i, i == _hotRow);
            }

            _rg.ResetTransform();
            IntPtr screenDC = N.GetDC(IntPtr.Zero);
            try
            {
                POINT dst = new POINT(_wx, _wy);
                POINT src = new POINT(0, 0);
                SIZE size = new SIZE(w, h);
                BLENDFUNCTION bf = new BLENDFUNCTION();
                bf.BlendOp = 0;
                bf.BlendFlags = 0;
                int fa = (int)Math.Round(_fade * 255f);
                if (fa < 0) fa = 0;
                if (fa > 255) fa = 255;
                bf.SourceConstantAlpha = (byte)fa;
                bf.AlphaFormat = 1;
                N.UpdateLayeredWindow(_h, screenDC, ref dst, ref size, _rdc, ref src, 0, ref bf, W.ULW_ALPHA);
            }
            catch (Exception ex)
            {
                Log.Write("清单菜单渲染失败: " + ex.Message);
            }
            finally
            {
                N.ReleaseDC(IntPtr.Zero, screenDC);
            }
        }

        private void PaintChip(Graphics g, Rectangle r, int idx, bool hot)
        {
            bool cur = (_s.CurList != null && _lists[idx].Id == _s.CurList.Id);
            int rad = r.Height / 2;

            int shAlpha = hot ? 44 : 20;
            T.FillEdge(g, new Rectangle(r.X, r.Y + Ui.Px(2), r.Width, r.Height),
                rad, _flat, Color.FromArgb(shAlpha, T.Shadow.R, T.Shadow.G, T.Shadow.B));

            Color fill = hot ? T.RowHover : T.Card;
            Color border = cur ? T.Accent : T.Border;
            T.ChipEdge(g, r, rad, _flat, border, fill);

            float a = Math.Max(1f, Ui.Scale);

            // 对勾紧挨文字
            int tickSize = Ui.Px(13);
            int x = r.X + Ui.Px(3);
            Rectangle box = new Rectangle(x, r.Y + (r.Height - tickSize) / 2, tickSize, tickSize);
            if (cur) T.Check(g, box, T.Accent, Math.Max(1.3f, 1.6f * a));

            int textX = x + tickSize + Ui.Px(2);
            int nameW = (idx < _nameW.Count) ? _nameW[idx] : Ui.Px(70);

            T.TextLeft(g, _lists[idx].Name, cur ? T.BodyBold : T.Body, T.Text,
                textX, r.Y, nameW + Ui.Px(6), r.Height);

            // 数字紧跟标题
            if (idx < _counts.Count && _counts[idx] > 0)
            {
                int nw = (idx < _numW.Count && _numW[idx] > 0) ? _numW[idx] : Ui.Px(10);
                T.TextLeft(g, _counts[idx].ToString(), T.Mini, cur ? T.AccentDeep : T.Muted,
                    textX + nameW + Ui.Px(3), r.Y, nw + Ui.Px(2), r.Height);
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
                Log.Write("清单菜单资源创建失败: " + ex.Message);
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
            _cw = 0; _ch = 0;
        }

        // ------------------------------------------------------------ 滑出动画
        private void StartSlide()
        {
            _offFrom = _off;
            _animStart = Environment.TickCount;
            N.SetTimer(_h, new IntPtr(TIMER_ANIM), 16, IntPtr.Zero);
        }

        private void AnimTick()
        {
            int t = unchecked(Environment.TickCount - _animStart);
            float p = t / (float)SLIDE_MS;
            if (p < 0f) p = 0f;
            if (p > 1f) p = 1f;
            float e = 1f - (1f - p) * (1f - p) * (1f - p);
            _off = _offFrom + (Ui.Px(SLIDE) - _offFrom) * e;
            Render();
            if (p >= 1f)
            {
                _off = Ui.Px(SLIDE);
                N.KillTimer(_h, new IntPtr(TIMER_ANIM));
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

                case W.WM_TIMER:
                    if (w.ToInt64() == TIMER_TWEEN) { TweenTick(); return IntPtr.Zero; }
                    if (w.ToInt64() == TIMER_ANIM) { AnimTick(); return IntPtr.Zero; }
                    break;

                case WM_MOUSELEAVE:
                    _tracking = false;
                    if (_hotRow != -1)
                    {
                        _hotRow = -1;
                        _off = 0f;
                        Render();
                    }
                    return IntPtr.Zero;

                case W.WM_MOUSEMOVE:
                    {
                        if (!_tracking)
                        {
                            N.TRACKMOUSEEVENT t = new N.TRACKMOUSEEVENT();
                            t.cbSize = Marshal.SizeOf(typeof(N.TRACKMOUSEEVENT));
                            t.dwFlags = TME_LEAVE;
                            t.hwndTrack = _h;
                            N.TrackMouseEvent(ref t);
                            _tracking = true;
                        }
                        Point p = MousePt(l);
                        int hr = -1;
                        for (int i = 0; i < _rows.Count; i++)
                        {
                            Rectangle r = _rows[i];
                            r.Inflate(Ui.Px(4), Ui.Px(3));
                            if (r.Contains(p)) { hr = i; break; }
                        }
                        if (hr != _hotRow)
                        {
                            _hotRow = hr;
                            if (hr >= 0)
                            {
                                _off = 0;
                                StartSlide();
                            }
                            else
                            {
                                _off = 0;
                                                Render();
                            }
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_LBUTTONDOWN:
                case W.WM_LBUTTONDBLCLK:      // 快速连点时第二下会变成 DBLCLK，一样当点击处理
                    {
                        Point p = MousePt(l);
                        for (int i = 0; i < _rows.Count; i++)
                        {
                            if (_rows[i].Contains(p) && i < _lists.Count)
                            {
                                if (_closing) CancelClose();   // 收回动画中点到项：先恢复再执行
                                MainWindow owner = _owner;
                                if (owner != null) owner.OnMenuPick(_lists[i].Id);
                                return IntPtr.Zero;
                            }
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_KEYDOWN:
                    if (w.ToInt32() == 27) { Close(); return IntPtr.Zero; }
                    break;

                case W.WM_DESTROY:
                    N.KillTimer(_h, new IntPtr(TIMER_ANIM));
                    N.KillTimer(_h, new IntPtr(TIMER_TWEEN));
                    ReleaseCache();
                    break;
            }
            return base.WndProc(h, m, w, l);
        }

        private Point MousePt(IntPtr l)
        {
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            // 抽屉动画还没播完时画面是平移绘制的，点击判定也要跟着平移，否则点下去不中
            return new Point((int)Math.Round(x - _drawX), (int)Math.Round(y - _drawY));
        }
    }
}
