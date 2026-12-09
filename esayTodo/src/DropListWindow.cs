using System;
using System.Collections.Generic;
using System.Drawing;

namespace EsayTodo
{
    /// <summary>
    /// 胶囊点开后的下拉列表（贴边气泡）：直接看待办、勾一条、或展开完整窗口。
    /// </summary>
    internal class DropListWindow : WinBase
    {
        private const int MAX_ROWS = 7;

        private MainWindow _owner;
        private Store _s;
        private List<TodoItem> _items = new List<TodoItem>();
        private List<Rectangle> _rows = new List<Rectangle>();
        private Rectangle _rHead = Rectangle.Empty;
        private Rectangle _rOpen = Rectangle.Empty;
        private int _hotRow = -1;
        private bool _hotOpen;
        private bool _dead;
        private int _born;

        public bool Open(MainWindow owner, Rectangle capRect, string side)
        {
            _owner = owner;
            _s = owner.Data;
            _items = _s.Visible();
            if (_items.Count > MAX_ROWS) _items = _items.GetRange(0, MAX_ROWS);

            int w = Ui.Px(244);
            int rows = Math.Max(1, _items.Count);
            int h = Ui.Px(8) + Ui.Px(26) + rows * Ui.Px(30) + Ui.Px(6) + Ui.Px(30) + Ui.Px(8);

            Rectangle wa = Screen();
            int gap = Ui.Px(6);
            int x, y;
            if (side == "top" || side == "bottom")
            {
                x = capRect.X + capRect.Width / 2 - w / 2;
                y = (side == "top") ? capRect.Bottom + gap : capRect.Top - gap - h;
            }
            else
            {
                bool rightSide = (side == "right") || (capRect.X + capRect.Width / 2 > wa.Left + wa.Width / 2);
                x = rightSide ? capRect.Left - gap - w : capRect.Right + gap;
                y = capRect.Top + capRect.Height / 2 - h / 2;
            }
            if (y < wa.Top + gap) y = wa.Top + gap;
            if (y + h > wa.Bottom - gap) y = wa.Bottom - gap - h;
            if (y < wa.Top) y = wa.Top;
            if (x < wa.Left) x = wa.Left;
            if (x + w > wa.Right) x = wa.Right - w;
            if (y + h > wa.Bottom) y = wa.Bottom - h;

            if (!Create("EsayTodoDrop", "esayTodo", x, y, w, h,
                W.WS_POPUP | W.WS_CLIPCHILDREN, W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST))
            {
                _owner = null;
                return false;
            }

            ApplyRegion(Ui.Px(12));
            _born = Environment.TickCount;
            Layout();

            N.ShowWindow(_h, W.SW_SHOW);
            N.SetForegroundWindow(_h);
            N.InvalidateRect(_h, IntPtr.Zero, false);
            return true;
        }

        public void CloseNow()
        {
            Close();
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
            int pad = Ui.Px(8);
            _rHead = new Rectangle(pad, Ui.Px(9), _w - pad * 2, Ui.Px(24));
            _rows.Clear();
            int y = Ui.Px(8) + Ui.Px(26);
            for (int i = 0; i < _items.Count; i++)
            {
                _rows.Add(new Rectangle(pad, y, _w - pad * 2, Ui.Px(30)));
                y += Ui.Px(30);
            }
            _rOpen = new Rectangle(pad, _hgt - Ui.Px(8) - Ui.Px(30), _w - pad * 2, Ui.Px(30));
        }

        // ---------------------------------------------------------------- 绘制
        protected override void Paint(Graphics g, int w, int h)
        {
            Layout();
            using (SolidBrush b = new SolidBrush(T.Card)) g.FillRectangle(b, 0, 0, w, h);
            T.StrokeRound(g, new Rectangle(0, 0, w - 1, h - 1), Ui.Px(12), T.Border, 1f);

            string name = _s.CurList == null ? "今天" : _s.CurList.Name;
            T.TextLeft(g, name, T.Small, T.AccentDeep, _rHead.X, _rHead.Y, _rHead.Width / 2, _rHead.Height);
            T.Str(g, _s.UndoneCount() + " 项未完成", T.Mini, T.Muted, _rHead,
                StringAlignment.Far, StringAlignment.Center, false);

            if (_items.Count == 0)
            {
                T.Str(g, "这一页还是空的", T.Small, Color.FromArgb(0xB9, 0xC2, 0xB3),
                    new Rectangle(0, _rHead.Bottom, w, Ui.Px(30)),
                    StringAlignment.Center, StringAlignment.Center, false);
            }

            for (int i = 0; i < _items.Count; i++)
            {
                Rectangle r = _rows[i];
                if (i == _hotRow)
                    T.FillRound(g, new Rectangle(r.X, r.Y + Ui.Px(1), r.Width, r.Height - Ui.Px(2)), Ui.Px(7), T.RowHover);
                DrawItem(g, _items[i], r);
            }

            using (Pen p = new Pen(T.Border, 1f))
            {
                int ly = _rOpen.Top - Ui.Px(5);
                g.DrawLine(p, Ui.Px(8), ly, w - Ui.Px(8), ly);
            }

            if (_hotOpen)
                T.FillRound(g, new Rectangle(_rOpen.X, _rOpen.Y + Ui.Px(1), _rOpen.Width, _rOpen.Height - Ui.Px(2)), Ui.Px(7), T.RowHover);
            T.TextCenter(g, "打开完整窗口  ↗", T.Small, T.AccentDeep, _rOpen);
        }

        private void DrawItem(Graphics g, TodoItem t, Rectangle r)
        {
            int s = Ui.Px(16);
            Rectangle box = new Rectangle(r.X + Ui.Px(4), r.Y + (r.Height - s) / 2, s, s);
            if (t.Done)
            {
                T.FillRound(g, box, Ui.Px(5), T.Accent);
                Rectangle inner = new Rectangle(box.X + Ui.Px(3), box.Y + Ui.Px(3), box.Width - Ui.Px(6), box.Height - Ui.Px(6));
                T.Check(g, inner, Color.White, Math.Max(1.3f, 1.6f * Ui.Scale));
            }
            else
            {
                T.FillRound(g, box, Ui.Px(5), Color.White);
                T.StrokeRound(g, box, Ui.Px(5), Color.FromArgb(0xCF, 0xD9, 0xC4), Math.Max(1f, 1.2f * Ui.Scale));
            }

            int textX = box.Right + Ui.Px(9);
            int textW = r.Right - textX - Ui.Px(4);

            if (!string.IsNullOrEmpty(t.RemindAt))
            {
                int mw = Ui.Px(88);
                DateTime when;
                bool overdue = Store.ParseTime(t.RemindAt, out when) && when < DateTime.Now && !t.Done && !t.Weekly;
                Color mc = overdue ? T.Danger : (t.Weekly ? T.Accent : Color.FromArgb(0xA9, 0xB4, 0x9F));
                T.Str(g, MainWindow.RemindText(t), T.Mini, mc,
                    new Rectangle(r.Right - mw, r.Y, mw, r.Height),
                    StringAlignment.Far, StringAlignment.Center, true);
                textW -= mw;
            }
            if (textW < 20) textW = 20;

            T.TextLeft(g, t.Text, T.Body, t.Done ? T.TextDone : T.Text, textX, r.Y, textW, r.Height);

            if (t.Done)
            {
                float mw = 0f;
                try { mw = g.MeasureString(t.Text, T.Body).Width; }
                catch { mw = textW; }
                if (mw > textW) mw = textW;
                int ly = r.Y + r.Height / 2;
                using (Pen p = new Pen(T.TextDone, Math.Max(1f, Ui.Scale)))
                {
                    g.DrawLine(p, textX + 1, ly, textX + 1 + (int)mw, ly);
                }
            }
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
                        DoPaint(dc);
                        N.EndPaint(_h, ref ps);
                        return IntPtr.Zero;
                    }

                case W.WM_ACTIVATE:
                    {
                        int state = (int)(w.ToInt64() & 0xFFFF);
                        if (state == W.WA_INACTIVE && Environment.TickCount - _born > 250)
                        {
                            Close();
                            return IntPtr.Zero;
                        }
                        break;
                    }

                case W.WM_MOUSEMOVE:
                    {
                        Point p = MousePt(l);
                        int hr = -1;
                        Layout();
                        for (int i = 0; i < _rows.Count; i++) if (_rows[i].Contains(p)) { hr = i; break; }
                        bool ho = _rOpen.Contains(p);
                        if (hr != _hotRow || ho != _hotOpen)
                        {
                            _hotRow = hr;
                            _hotOpen = ho;
                            N.InvalidateRect(_h, IntPtr.Zero, false);
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_LBUTTONDOWN:
                    {
                        Point p = MousePt(l);
                        Layout();
                        if (_rOpen.Contains(p))
                        {
                            MainWindow owner = _owner;
                            Close();
                            if (owner != null) owner.OpenFromCapsule();
                            return IntPtr.Zero;
                        }
                        for (int i = 0; i < _rows.Count; i++)
                        {
                            if (_rows[i].Contains(p) && i < _items.Count)
                            {
                                _s.Toggle(_items[i].Id);
                                if (_owner != null) _owner.NotifyChanged();
                                N.InvalidateRect(_h, IntPtr.Zero, false);
                                return IntPtr.Zero;
                            }
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_KEYDOWN:
                    if (w.ToInt32() == 27) { Close(); return IntPtr.Zero; }
                    break;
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
