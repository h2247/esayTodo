using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace EsayTodo
{
    internal class MainWindow : WinBase
    {
        // 菜单命令
        private const int CMD_EDIT = 1;
        private const int CMD_REMIND = 2;
        private const int CMD_CLEAR_REMIND = 3;
        private const int CMD_PIN = 4;
        private const int CMD_MOVE_BASE = 100;
        private const int CMD_DELETE = 900;
        private const int CMD_LIST_BASE = 200;
        private const int CMD_NEW_LIST = 910;
        private const int CMD_RENAME_LIST = 911;
        private const int CMD_DEL_LIST = 912;
        private const int CMD_CLEAR_DONE = 913;
        private const int CMD_ABOUT = 915;
        private const int CMD_SETTINGS = 918;
        private const int CMD_QUIT = 916;
        private const int CMD_NEW_TODO = 917;
        private const int CMD_TRAY_SHOW = 1000;
        private const int CMD_TRAY_TOP = 1001;
        private const int CMD_TRAY_AUTO = 1002;
        private const int CMD_TRAY_CAPSULE = 1003;
        private const int CMD_TRAY_QUIT = 1004;
        private const int CMD_TRAY_SETTINGS = 1005;
        private const int CMD_REM_30M = 300;
        private const int CMD_REM_1H = 301;
        private const int CMD_REM_EVENING = 302;
        private const int CMD_REM_TMR = 303;
        private const int CMD_REM_CUSTOM = 304;
        private const int CMD_REM_5M = 310;
        private const int CMD_REM_10M = 311;
        private const int CMD_REM_15M = 312;
        private const int CMD_REM_TOMORROW = 313;
        private const int CMD_REM_WEEKLY = 314;
        private const int TIMER_CHECK = 1;
        private const int TIMER_DROP = 2;
        private const int TIMER_CAP = 3;
        private const int TIMER_FADE = 4;
        private const int TIMER_REGION = 5;
        private const int REGION_MS = 170;      // 参考时长：用来折算移动速度（全幅走完约这么久）
        private const int FADE_MS = 120;

        private const int WM_APP_SUBMIT = 0x0400 + 7;
        private const int WM_APP_CAPSULE = 0x0400 + 8;
        private const int WM_APP_HIDE = 0x0400 + 9;

        private const int HOT_NONE = 0;
        private const int HOT_PLUS = 1;
        private const int HOT_PIN = 2;
        private const int HOT_MENU = 3;
        private const int HOT_MIN = 4;
        private const int HOT_CAPSULE = 6;

        private Store _s;
        private List<TodoItem> _items = new List<TodoItem>();
        private List<Rectangle> _rows = new List<Rectangle>();
        private int _scroll;
        private int _hot = HOT_NONE;
        private int _hotRow = -1;

        private Rectangle _rPlus, _rPin, _rMenu, _rMin, _rCapsule, _rHeader, _rList, _rInput;
        private Rectangle _editPlaced = Rectangle.Empty;
        private IntPtr _edit = IntPtr.Zero;
        private IntPtr _editFont = IntPtr.Zero;
        private IntPtr _bgBrush = IntPtr.Zero;

        private bool _collapsed;
        private bool _visible = true;
        private CapsuleWindow _cap;


        // 分层窗口渲染资源缓存：尺寸不变就复用，避免每帧新建 DIB / Bitmap / Graphics
        private int _fadeStart;

        // 展开/收起时的矩形裁剪动画
        private Rectangle _regTo;
        private float _regL, _regT, _regR, _regB;   // 当前可见区域的四条边（浮点，补间用）
        private float _regSpeed = 2.6f;         // 像素 / 毫秒：恒定速度追最新目标
        private int _regLast;
        private int _regMode;       // 1 展开 2 收起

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

        private int RowH(bool two)
        {
            double k = _s.S.RowScale * _s.S.FontScale;
            if (k < 0.6) k = 0.6;
            if (k > 1.6) k = 1.6;
            return Ui.Px((int)Math.Round((two ? 58 : 38) * k));
        }

        private int _resizeDir;
        private POINT _resizeDown;
        private RECT _resizeRect;

        private class AlarmTask
        {
            public string Id = "";
            public string Label = "";
        }

        private SettingsWindow _settings;
        private DropListWindow _drop;
        private AlarmWindow _alarm;
        private List<AlarmTask> _alarmQueue = new List<AlarmTask>();

        private IntPtr _icon = IntPtr.Zero;
        private NOTIFYICONDATA _nid;
        private bool _trayAdded;
        private bool _quitting;

        private static SubclassProc _editDel = new SubclassProc(EditProc);
        private static int _editCharLogged;

        public MainWindow(Store s)
        {
            _s = s;
            _collapsed = false;
            _visible = s.S.StartWithPanel;
        }

        // ---------------------------------------------------------------- 创建
        public bool CreateMain()
        {
            int w = Ui.Px((int)(_s.S.WinWidth <= 0 ? 396 : _s.S.WinWidth));
            int h = Ui.Px((int)(_s.S.WinHeight <= 0 ? 576 : _s.S.WinHeight));
            if (w < Ui.Px(320)) w = Ui.Px(320);
            if (h < Ui.Px(400)) h = Ui.Px(400);
            int x = 200, y = 120;
            if (_s.S.WinLeft > -100000 && _s.S.WinTop > -100000 && _s.S.WinLeft >= 0 && _s.S.WinTop >= 0)
            {
                x = Ui.Px((int)_s.S.WinLeft);
                y = Ui.Px((int)_s.S.WinTop);
            }
            else
            {
                Rectangle wa = ScreenRect();
                x = wa.Right - w - Ui.Px(40);
                y = wa.Top + Ui.Px(60);
            }

            int ex = W.WS_EX_TOOLWINDOW;
            int st = W.WS_POPUP | W.WS_CLIPCHILDREN;
            if (!base.Create("EsayTodoMain", "esayTodo", x, y, w, h, st, ex)) return false;

            _icon = MakeIcon();
            CreateEdit();
            if (_s.S.AlwaysOnTop) N.SetWindowPos(_h, W.HWND_TOPMOST, 0, 0, 0, 0, W.SWP_NOMOVE | W.SWP_NOSIZE);
            ApplyRegion(Ui.Px(18));

            SetupTray();
            N.SetTimer(_h, new IntPtr(1), 15000, IntPtr.Zero);
            N.RemoveWindowBorder(_h);
            N.ShowWindow(_h, _visible ? W.SW_SHOW : W.SW_HIDE);
            N.InvalidateRect(_h, IntPtr.Zero, false);
            Log.Write("主窗口已创建 " + _w + "x" + _hgt);
            return true;
        }

        private void CreateEdit()
        {
            _editFont = EditFont();
            if (_editFont == IntPtr.Zero) _editFont = N.GetStockObject(W.DEFAULT_GUI_FONT);
            _edit = N.CreateWindowEx(0, "EDIT", "",
                W.WS_CHILD | W.WS_VISIBLE | W.ES_LEFT | W.ES_AUTOHSCROLL,
                0, 0, 10, 10, _h, IntPtr.Zero, N.GetModuleHandle(null), IntPtr.Zero);
            if (_edit == IntPtr.Zero)
            {
                Log.Write("创建输入框失败 err=" + Marshal.GetLastWin32Error());
                return;
            }
            N.SendMessage(_edit, W.WM_SETFONT, _editFont, new IntPtr(1));
            N.SendMessage(_edit, 0x1501, IntPtr.Zero, "添加一项…"); // EM_SETCUEBANNER
            Log.Write("输入框: unicode=" + N.IsWindowUnicode(_edit) + " font=" + _editFont.ToString() +
                " 生效字体=" + N.SendMessage(_edit, W.WM_GETFONT, IntPtr.Zero, IntPtr.Zero).ToString());
            bool sok = N.SetWindowSubclass(_edit, Marshal.GetFunctionPointerForDelegate(_editDel), new UIntPtr(1), IntPtr.Zero);
            Log.Write("主输入框子类化: " + sok);
            _bgBrush = N.CreateSolidBrush(ColorRef(T.Bg));
        }

        // 用 GDI+ 已经验证可用的字体转成 GDI 句柄，避免字体映射选到没有中文字形的字体
        internal static IntPtr EditFont()
        {
            try { return T.Body.ToHfont(); }
            catch (Exception ex) { Log.Write("生成输入框字体失败: " + ex.Message); return IntPtr.Zero; }
        }

        private static IntPtr EditProc(IntPtr h, uint m, IntPtr w, IntPtr l, UIntPtr id, IntPtr data)
        {
            if (m == W.WM_CHAR && _editCharLogged < 24)
            {
                _editCharLogged++;
                Log.Write("主输入框收到字符 0x" + w.ToInt32().ToString("X4"));
            }
            if (m == W.WM_KEYDOWN)
            {
                int k = w.ToInt32();
                if (N.GetKeyState(0x11) < 0)
                {
                    IntPtr par = N.GetParent(h);
                    if (par != IntPtr.Zero)
                    {
                        if (k == 77) { N.SendMessage(par, WM_APP_CAPSULE, IntPtr.Zero, IntPtr.Zero); return IntPtr.Zero; }
                        if (k == 72) { N.SendMessage(par, WM_APP_HIDE, IntPtr.Zero, IntPtr.Zero); return IntPtr.Zero; }
                    }
                }
                if (k == 13)
                {
                    IntPtr parent = N.GetParent(h);
                    if (parent != IntPtr.Zero) N.SendMessage(parent, WM_APP_SUBMIT, IntPtr.Zero, IntPtr.Zero);
                    return IntPtr.Zero;
                }
                if (k == 27)
                {
                    return IntPtr.Zero;
                }
            }
            return N.DefSubclassProc(h, m, w, l);
        }

        private static uint ColorRef(Color c)
        {
            return (uint)(c.R | (c.G << 8) | (c.B << 16));
        }

        private static Rectangle ScreenRect()
        {
            RECT r;
            if (N.SystemParametersInfo(0x0030, 0, out r, 0))
                return new Rectangle(r.left, r.top, r.right - r.left, r.bottom - r.top);
            return new Rectangle(0, 0, 1920, 1040);
        }

        // ---------------------------------------------------------------- 布局
        private void Layout()
        {
            int w = _w, h = _hgt;
            _rHeader = new Rectangle(0, 0, w, Ui.Px(46));
            _rPlus = new Rectangle(Ui.Px(12), Ui.Px(10), Ui.Px(26), Ui.Px(26));
            int bw = Ui.Px(24), bh = Ui.Px(24), by = Ui.Px(11), gap = Ui.Px(2);
            int x = w - Ui.Px(10) - bw;
            _rMin = new Rectangle(x, by, bw, bh);
            x -= bw + gap; _rMenu = new Rectangle(x, by, bw, bh);
            x -= bw + gap; _rPin = new Rectangle(x, by, bw, bh);
            _rCapsule = new Rectangle(Ui.Px(12), Ui.Px(50), Ui.Px(104), Ui.Px(24));
            _rList = new Rectangle(Ui.Px(6), Ui.Px(78), w - Ui.Px(12), h - Ui.Px(78) - Ui.Px(46));
            if (_rList.Height < 10) _rList.Height = 10;
            _rInput = new Rectangle(Ui.Px(10), h - Ui.Px(46), w - Ui.Px(20), Ui.Px(36));
        }

        private void PlaceEdit()
        {
            if (_edit == IntPtr.Zero) return;
            int eh = Ui.Px(24);
            Rectangle r = new Rectangle(_rInput.X + Ui.Px(30), _rInput.Y + (_rInput.Height - eh) / 2,
                _rInput.Width - Ui.Px(40), eh);
            if (r.Width < 10 || r.Height < 10) return;
            if (r == _editPlaced) return;
            _editPlaced = r;
            N.SetWindowPos(_edit, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, W.SWP_NOZORDER | W.SWP_NOACTIVATE);
        }

        // ---------------------------------------------------------------- 绘制
        protected override void Paint(Graphics g, int w, int h)
        {
            Layout();
            using (SolidBrush b = new SolidBrush(T.Bg)) g.FillRectangle(b, 0, 0, w, h);

            // 标题栏
            DrawIconButton(g, _rPlus, "+", _hot == HOT_PLUS, false);
            T.TextLeft(g, "EsayTodo", T.Title, T.Text, _rPlus.Right + Ui.Px(9), Ui.Px(10), Ui.Px(120), Ui.Px(26));

            DrawIconButton(g, _rPin, _s.S.AlwaysOnTop ? "★" : "☆", _hot == HOT_PIN, _s.S.AlwaysOnTop);
            DrawIconButton(g, _rMenu, "⋯", _hot == HOT_MENU, false);
            DrawMinButton(g);

            // 清单胶囊
            TodoList cur = _s.CurList;
            string listName = cur == null ? "今天" : cur.Name;
            bool capHot = _hot == HOT_CAPSULE;
            T.FillRound(g, _rCapsule, _rCapsule.Height / 2, capHot ? T.CapsuleHover : T.Capsule);
            T.TextLeft(g, listName + "  ▾", T.Small, T.AccentDeep,
                _rCapsule.X + Ui.Px(12), _rCapsule.Y, _rCapsule.Width - Ui.Px(20), _rCapsule.Height);

            int total = _s.TotalCount();
            if (total > 0)
            {
                string cnt = _s.DoneCount() + " / " + total + " 已完成";
                T.Str(g, cnt, T.Small, T.Muted,
                    new Rectangle(_rCapsule.Right, _rCapsule.Y, w - _rCapsule.Right - Ui.Px(14), _rCapsule.Height),
                    StringAlignment.Far, StringAlignment.Center, false);
            }

            // 列表
            Region old = g.Clip;
            g.SetClip(_rList);
            _items = _s.Visible();
            _rows.Clear();

            int[] hs = new int[_items.Count];
            int content = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                int hh = RowH(false);
                if (NeedTwoLines(g, _items[i])) hh = RowH(true);
                hs[i] = hh;
                content += hh;
            }
            int maxS = content - _rList.Height + Ui.Px(4);
            if (maxS < 0) maxS = 0;
            if (_scroll > maxS) _scroll = maxS;
            if (_scroll < 0) _scroll = 0;

            int y = _rList.Y - _scroll + Ui.Px(2);
            for (int i = 0; i < _items.Count; i++)
            {
                Rectangle rr = new Rectangle(_rList.X + Ui.Px(2), y, _rList.Width - Ui.Px(4), hs[i]);
                _rows.Add(rr);
                if (rr.Bottom > _rList.Y && rr.Top < _rList.Bottom) DrawRow(g, _items[i], rr, i);
                y += hs[i];
            }
            if (_items.Count == 0)
            {
                T.Str(g, "这一页还是空的", T.Body, T.Faint,
                    _rList, StringAlignment.Center, StringAlignment.Center, false);
            }
            g.Clip = old;
            old.Dispose();

            // 滚动条
            DrawScrollBar(g);

            // 底部输入
            T.TextLeft(g, "＋", T.Icon, T.Faint, _rInput.X + Ui.Px(6), _rInput.Y, Ui.Px(20), _rInput.Height);

            // 外边框
            T.StrokeRound(g, new Rectangle(0, 0, w - 1, h - 1), Ui.Px(18), T.Border, Math.Max(1f, Ui.Scale));
        }

        private void DrawMinButton(Graphics g)
        {
            if (_hot == HOT_MIN) T.FillRound(g, _rMin, Ui.Px(8), T.RowHover);
            Rectangle pill = new Rectangle(_rMin.X + _rMin.Width / 2 - Ui.Px(5), _rMin.Y + Ui.Px(4), Ui.Px(10), Ui.Px(16));
            T.FillRound(g, pill, Ui.Px(5), _hot == HOT_MIN ? T.AccentDeep : T.Muted);
        }

        private void DrawIconButton(Graphics g, Rectangle r, string glyph, bool hot, bool active)
        {
            if (hot)
            {
                T.FillRound(g, r, Ui.Px(8), T.RowHover);
            }
            Color c = hot ? T.AccentDeep : (active ? T.Accent : T.Muted);
            T.TextCenter(g, glyph, T.Icon, c, r);
        }

        private Rectangle CheckRect(Rectangle row)
        {
            int s = Ui.Px(20);
            return new Rectangle(row.X + Ui.Px(10), row.Y + (row.Height - s) / 2, s, s);
        }

        private Rectangle MoreRect(Rectangle row)
        {
            int s = Ui.Px(22);
            return new Rectangle(row.Right - Ui.Px(6) - s, row.Y + (row.Height - s) / 2, s, s);
        }

        private void DrawRow(Graphics g, TodoItem t, Rectangle rr, int index)
        {
            if (index == _hotRow)
            {
                T.FillRound(g, rr, Ui.Px(10), T.RowHover);
            }

            Rectangle chk = CheckRect(rr);
            if (t.Done)
            {
                T.FillRound(g, chk, Ui.Px(6), T.Accent);
                Rectangle inner = new Rectangle(chk.X + Ui.Px(3), chk.Y + Ui.Px(3), chk.Width - Ui.Px(6), chk.Height - Ui.Px(6));
                T.Check(g, inner, T.OnAccent, Math.Max(1.4f, 1.9f * Ui.Scale));
            }
            else
            {
                T.FillRound(g, chk, Ui.Px(6), T.Field);
                T.StrokeRound(g, chk, Ui.Px(6), T.Border, Math.Max(1f, 1.3f * Ui.Scale));
            }

            int textX = chk.Right + Ui.Px(10);
            int textW = rr.Right - textX - Ui.Px(30);
            if (textW < Ui.Px(60)) textW = Ui.Px(60);

            if (!string.IsNullOrEmpty(t.RemindAt))
            {
                int mw = Ui.Px(96);
                if (textW - mw - Ui.Px(4) >= Ui.Px(60))
                {
                    string meta = RemindText(t);
                    DateTime when;
                    bool overdue = Store.ParseTime(t.RemindAt, out when) && when < DateTime.Now && !t.Done && !t.Weekly;
                    Color mc = overdue ? T.Danger : (t.Weekly ? T.Accent : T.Faint);
                    T.Str(g, meta, T.Small, mc,
                        new Rectangle(rr.Right - Ui.Px(30) - mw, rr.Y, mw, rr.Height),
                        StringAlignment.Far, StringAlignment.Center, true);
                    textW = textW - mw - Ui.Px(4);
                }
                if (textW < Ui.Px(60)) textW = Ui.Px(60);
            }

            if (t.Pinned)
            {
                T.Str(g, "★", T.Small, T.Accent,
                    new Rectangle(textX, rr.Y, Ui.Px(16), rr.Height),
                    StringAlignment.Near, StringAlignment.Center, false);
                textX += Ui.Px(16);
                textW -= Ui.Px(16);
                if (textW < 20) textW = 20;
            }

            if (rr.Height > Ui.Px(44))
            {
                T.TextBlock(g, t.Text, T.Body, t.Done ? T.TextDone : T.Text,
                    textX, rr.Y + Ui.Px(5), textW, rr.Height - Ui.Px(10));
            }
            else
            {
                T.TextLeft(g, t.Text, T.Body, t.Done ? T.TextDone : T.Text, textX, rr.Y, textW, rr.Height);
            }
            if (t.Done && rr.Height <= Ui.Px(44))
            {
                float mw = 0f;
                try { mw = T.MeasureW(g, t.Text, T.Body); }
                catch { mw = textW; }
                if (mw > textW) mw = textW;
                int ly = rr.Y + rr.Height / 2;
                using (Pen p = new Pen(T.TextDone, Math.Max(1f, Ui.Scale)))
                {
                    g.DrawLine(p, textX + 1, ly, textX + 1 + (int)mw, ly);
                }
            }

            Rectangle more = MoreRect(rr);
            T.TextCenter(g, "⋯", T.Icon, T.Faint, more);
        }

        public static string WeekName(DateTime d)
        {
            string[] n = new string[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
            return n[(int)d.DayOfWeek];
        }

        public static string RemindText(TodoItem t)
        {
            DateTime dt;
            if (!Store.ParseTime(t.RemindAt, out dt)) return t.RemindAt == null ? "" : t.RemindAt;
            if (t.Weekly) return "每周" + WeekName(dt) + " " + dt.ToString("HH:mm");
            return ShortRemind(t.RemindAt);
        }

        public static string ShortRemind(string s)
        {
            DateTime dt;
            if (!Store.ParseTime(s, out dt)) return s;
            DateTime today = DateTime.Now.Date;
            if (dt.Date == today) return dt.ToString("HH:mm");
            if (dt.Date == today.AddDays(1)) return "明天 " + dt.ToString("HH:mm");
            if (dt.Date == today.AddDays(-1)) return "昨天 " + dt.ToString("HH:mm");
            return dt.ToString("MM-dd HH:mm");
        }

        // ---------------------------------------------------------------- 胶囊 / 下拉列表
        public Store Data { get { return _s; } }

        public void NotifyChanged()
        {
            _items = _s.Visible();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        public void OnDropClosed(DropListWindow w)
        {
            if (_drop == w) _drop = null;
            if (_cap != null) _cap.SetMenuOpen(false);
        }

        // 从胶囊下拉的清单条进入：切到该清单并展开窗口
        // 菜单里点某个清单：切换面板，菜单本身不关
        public void OnMenuPick(string listId)
        {
            if (_visible && _s.CurrentList == listId)
            {
                HidePanel();                       // 同一个清单再点一次 -> 收回
            }
            else
            {
                _s.Switch(listId);
                _scroll = 0;
                if (!_visible) ShowPanel();
                else N.InvalidateRect(_h, IntPtr.Zero, false);
                _s.Save();
            }

            if (_drop != null) { _drop.Refresh(); _drop.BringToFront(); }
            if (_cap != null) _cap.BringToFront();
        }

        public void OpenListFromCapsule(string listId)
        {
            if (_visible && _s.CurrentList == listId)
            {
                HidePanel();          // 再点同一个清单 -> 收回去
                return;
            }
            _s.Switch(listId);
            _scroll = 0;
            if (_visible) N.InvalidateRect(_h, IntPtr.Zero, false);
            else ShowPanel();
            _s.Save();
        }

        // ---------------------------------------------------------------- 提醒捷径
        private void QuickRemind(TodoItem t, int kind)
        {
            DateTime now = DateTime.Now;
            DateTime when;
            if (kind == 0) when = now.AddMinutes(5);
            else if (kind == 1) when = now.AddMinutes(10);
            else if (kind == 2) when = now.AddMinutes(15);
            else if (kind == 3) when = now.AddMinutes(30);
            else if (kind == 4) when = now.AddHours(1);
            else if (kind == 5) when = now.AddDays(1);
            else when = now.AddDays(7);
            _s.SetRemind(t.Id, when.ToString("yyyy-MM-dd HH:mm"), kind == 6);
        }

        private void PickRemind(TodoItem t)
        {
            DateTime d0;
            if (!Store.ParseTime(t.RemindAt, out d0)) d0 = DateTime.Now.AddHours(1);
            d0 = new DateTime(d0.Year, d0.Month, d0.Day, d0.Hour, d0.Minute, 0);
            RemindWindow rw = new RemindWindow();
            DateTime pick;
            if (!rw.ShowModal(_h, d0, t.Weekly, out pick)) return;
            _s.SetRemind(t.Id, pick.ToString("yyyy-MM-dd HH:mm"), rw.Weekly);
        }

        private int BodyWidthForRow(TodoItem t)
        {
            int rowX = _rList.X + Ui.Px(2);
            int rowW = _rList.Width - Ui.Px(4);
            int textX = rowX + Ui.Px(10) + Ui.Px(20) + Ui.Px(10);
            int w = rowX + rowW - textX - Ui.Px(30);
            if (!string.IsNullOrEmpty(t.RemindAt) && w - Ui.Px(96) - Ui.Px(4) >= Ui.Px(60))
                w -= Ui.Px(96) + Ui.Px(4);
            if (t.Pinned) w -= Ui.Px(16);
            if (w < Ui.Px(60)) w = Ui.Px(60);
            return w;
        }

        private bool NeedTwoLines(Graphics g, TodoItem t)
        {
            if (string.IsNullOrEmpty(t.Text)) return false;
            int w = BodyWidthForRow(t);
            if (w < 40) return false;
            try { return T.MeasureW(g, t.Text, T.Body) > w; }
            catch { return false; }
        }

        private void DrawScrollBar(Graphics g)
        {
            int content = 0;
            foreach (Rectangle r in _rows) content += r.Height;
            int view = _rList.Height;
            if (content <= view) return;

            int barW = Ui.Px(4);
            int x = _rList.Right - barW;
            int trackH = view - Ui.Px(8);
            int thumbH = Math.Max(Ui.Px(28), (int)((double)trackH * view / content));
            int maxScroll = Math.Max(1, content - view);
            int offset = (int)((double)(trackH - thumbH) * _scroll / maxScroll);
            T.FillRound(g, new Rectangle(x, _rList.Y + Ui.Px(4) + offset, barW, thumbH), barW / 2,
                T.ScrollThumb);
        }

        // ---------------------------------------------------------------- 胶囊几何
        // 胶囊定时器按状态调速：动画 16ms，静止 120ms，全屏隐藏/展开态 600ms
        // 分层窗口渲染：32 位预乘 alpha 位图；可选超采样让圆角更细腻
        // 资源按尺寸缓存，静止/淡出时不会每帧重复分配
        // ---------------------------------------------------------------- 消息
        protected override IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            switch (m)
            {
                case W.WM_NCCALCSIZE:
                    if (w != IntPtr.Zero) return IntPtr.Zero;
                    break;

                case W.WM_SIZE:
                    _w = (int)(l.ToInt64() & 0xFFFF);
                    _hgt = (int)((l.ToInt64() >> 16) & 0xFFFF);
                    if (_w > 0 && _hgt > 0)
                    {
                        // 不在这里重建缓冲：EnsureBuffer 会按新尺寸自己重建，
                        // 区域也先不重绘，统一由拖动结束时的那次同步绘制负责，避免中间露白。
                        ApplyRegion(Ui.Px(18), false);
                        Layout();
                        PlaceEdit();
                        N.InvalidateRect(_h, IntPtr.Zero, false);
                    }
                    return IntPtr.Zero;

                case W.WM_ERASEBKGND:
                    return new IntPtr(1);

                case W.WM_PAINT:
                    {
                        PAINTSTRUCT ps;
                        IntPtr dc = N.BeginPaint(_h, out ps);
                        Layout();
                        PlaceEdit();
                        DoPaint(dc);
                        N.EndPaint(_h, ref ps);
                        return IntPtr.Zero;
                    }

                case W.WM_CTLCOLOREDIT:
                    N.SetBkColor(w, ColorRef(T.Bg));
                    N.SetTextColor(w, ColorRef(T.Text));
                    if (_bgBrush != IntPtr.Zero) return _bgBrush;
                    return N.DefWindowProc(h, m, w, l);

                case W.WM_NCHITTEST:
                    return HitTest(l);

                case W.WM_SETCURSOR:
                    {
                        if (_collapsed) break;
                        POINT cp;
                        N.GetCursorPos(out cp);
                        N.ScreenToClient(_h, ref cp);
                        int rd = ResizeDir(new Point(cp.x, cp.y));
                        IntPtr hc = IntPtr.Zero;
                        if (rd == 1 || rd == 2) hc = N.LoadCursor(IntPtr.Zero, new IntPtr(32644));
                        else if (rd == 3 || rd == 4) hc = N.LoadCursor(IntPtr.Zero, new IntPtr(32645));
                        else if (rd == 5 || rd == 8) hc = N.LoadCursor(IntPtr.Zero, new IntPtr(32642));
                        else if (rd == 6 || rd == 7) hc = N.LoadCursor(IntPtr.Zero, new IntPtr(32643));
                        if (hc != IntPtr.Zero) { N.SetCursor(hc); return new IntPtr(1); }
                        break;
                    }

                case W.WM_CAPTURECHANGED:
                    if (_resizeDir != 0)
                    {
                        _resizeDir = 0;
                        SaveGeometry();
                    }
                    return IntPtr.Zero;

                case W.WM_MOUSEMOVE:
                    OnMouseMove(l);
                    return IntPtr.Zero;

                case W.WM_LBUTTONDOWN:
                    OnLeftDown(l);
                    return IntPtr.Zero;

                case W.WM_LBUTTONUP:
                    OnLeftUp();
                    return IntPtr.Zero;

                case W.WM_LBUTTONDBLCLK:
                    OnDoubleClick(l);
                    return IntPtr.Zero;

                case W.WM_RBUTTONUP:
                    OnRightUp(l);
                    return IntPtr.Zero;

                case W.WM_MOUSEWHEEL:
                    OnWheel(w);
                    return IntPtr.Zero;

                case WM_APP_SUBMIT:
                    SubmitInput();
                    return IntPtr.Zero;

                case WM_APP_CAPSULE:
                    ToggleCapsule();
                    return IntPtr.Zero;

                case WM_APP_HIDE:
                    HideToTray();
                    return IntPtr.Zero;

                case W.WM_KEYDOWN:
                    return IntPtr.Zero;

                case W.WM_NCLBUTTONDBLCLK:
                    return IntPtr.Zero;

                case W.WM_EXITSIZEMOVE:
                    SaveGeometry();
                    return IntPtr.Zero;

                case W.WM_TIMER:
                    {
                        long tid = w.ToInt64();
                        if (tid == TIMER_CHECK) CheckReminders();
                        else if (tid == TIMER_FADE) FadeTick();
                        else if (tid == TIMER_REGION) RegionTick();

                        return IntPtr.Zero;
                    }

                case W.WM_TRAYICON:
                    {
                        int msg = (int)(l.ToInt64() & 0xFFFF);
                        if (msg == 0x0205) ShowTrayMenu();
                        else if (msg == 0x0202 || msg == 0x0203)
                        {
                            if (_s.S.TrayClickShowsPanel) ShowFromTray();
                        }
                        return IntPtr.Zero;
                    }

                case 0x0400 + 11:              // 第二个实例发来的"显示面板"
                    ShowPanel();
                    return IntPtr.Zero;

                case W.WM_CLOSE:
                    RequestClose();
                    return IntPtr.Zero;

                case W.WM_DESTROY:
                    CleanUp();
                    N.PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return base.WndProc(h, m, w, l);
        }

        private IntPtr HitTest(IntPtr l)
        {
            if (MenuWindow.AnyOpen) return new IntPtr(W.HTCLIENT);   // 菜单开着：不许起系统拖动循环
            int sx = (short)(l.ToInt64() & 0xFFFF);
            int sy = (short)((l.ToInt64() >> 16) & 0xFFFF);
            POINT p = new POINT(sx, sy);
            N.ScreenToClient(_h, ref p);

            if (_collapsed) return new IntPtr(W.HTCLIENT);

            Layout();
            Point pt = new Point(p.x, p.y);

            int e = Ui.Px(6);
            if (pt.X < e || pt.Y < e || pt.X >= _w - e || pt.Y >= _hgt - e)
                return new IntPtr(W.HTCLIENT);

            if (_rPlus.Contains(pt) || _rPin.Contains(pt) || _rMenu.Contains(pt) ||
                _rMin.Contains(pt) || _rCapsule.Contains(pt) ||
                _rInput.Contains(pt))
                return new IntPtr(W.HTCLIENT);

            // 角/边交给客户区处理（自己实现拉伸），否则贴近角时会被当成标题栏去拖窗口
            if (ResizeDir(pt) != 0) return new IntPtr(W.HTCLIENT);

            if (_rHeader.Contains(pt)) return new IntPtr(W.HTCAPTION);
            return new IntPtr(W.HTCLIENT);
        }

        private void OnMouseMove(IntPtr l)
        {
            if (_resizeDir != 0)
            {
                POINT cur;
                N.GetCursorPos(out cur);
                DoResize(cur);
                return;
            }

            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Point pt = new Point(x, y);
            Layout();

            int hot = HOT_NONE;
            if (_rPlus.Contains(pt)) hot = HOT_PLUS;
            else if (_rPin.Contains(pt)) hot = HOT_PIN;
            else if (_rMenu.Contains(pt)) hot = HOT_MENU;
            else if (_rMin.Contains(pt)) hot = HOT_MIN;
            else if (_rCapsule.Contains(pt)) hot = HOT_CAPSULE;

            int hr = RowAt(pt);

            if (hot != _hot || hr != _hotRow)
            {
                _hot = hot;
                _hotRow = hr;
                N.InvalidateRect(_h, IntPtr.Zero, false);
            }
        }

        // 返回 0=不缩放 1=左 2=右 3=上 4=下 5=左上 6=右上 7=左下 8=右下
        private int ResizeDir(Point p)
        {
            if (_collapsed) return 0;
            // 标题栏按钮优先，抓角不要抢按钮的点击
            if (_rPlus.Contains(p) || _rPin.Contains(p) || _rMenu.Contains(p) || _rMin.Contains(p)) return 0;

            int e = Ui.Px(6);    // 边上 6px 就能拖
            int c = Ui.Px(14);   // 角上放大到 14px，抓对角拉伸不至于要精确对准
            bool left = p.X < e, right = p.X >= _w - e, top = p.Y < e, bottom = p.Y >= _hgt - e;
            bool cl = p.X < c, cr = p.X >= _w - c, ct = p.Y < c, cb = p.Y >= _hgt - c;
            if (ct && cl) return 5;
            if (ct && cr) return 6;
            if (cb && cl) return 7;
            if (cb && cr) return 8;
            if (left) return 1;
            if (right) return 2;
            if (top) return 3;
            if (bottom) return 4;
            return 0;
        }

        private void DoResize(POINT cur)
        {
            int dx = cur.x - _resizeDown.x;
            int dy = cur.y - _resizeDown.y;
            int left = _resizeRect.left, top = _resizeRect.top;
            int right = _resizeRect.right, bottom = _resizeRect.bottom;
            int minW = Ui.Px(320), minH = Ui.Px(400);

            bool L = (_resizeDir == 1 || _resizeDir == 5 || _resizeDir == 7);
            bool R = (_resizeDir == 2 || _resizeDir == 6 || _resizeDir == 8);
            bool T = (_resizeDir == 3 || _resizeDir == 5 || _resizeDir == 6);
            bool B = (_resizeDir == 4 || _resizeDir == 7 || _resizeDir == 8);

            if (L) left += dx;
            if (R) right += dx;
            if (T) top += dy;
            if (B) bottom += dy;

            if (right - left < minW)
            {
                if (L) left = right - minW;
                else right = left + minW;
            }
            if (bottom - top < minH)
            {
                if (T) top = bottom - minH;
                else bottom = top + minH;
            }

            N.SetWindowPos(_h, IntPtr.Zero, left, top, right - left, bottom - top,
                W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            // 立刻画完这一帧，别等消息空闲 —— 否则新露出的区域会先显示底色，看起来就是闪
            N.UpdateWindow(_h);
        }

        private int RowAt(Point p)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Contains(p)) return i;
            }
            return -1;
        }

        private void OnLeftDown(IntPtr l)
        {
            if (MenuWindow.AnyOpen) return;   // 菜单还开着：这次点击只服务菜单
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Point p = new Point(x, y);

            Layout();

            int rd = ResizeDir(p);
            if (rd != 0)
            {
                _resizeDir = rd;
                N.GetCursorPos(out _resizeDown);
                N.GetWindowRect(_h, out _resizeRect);
                N.SetCapture(_h);
                return;
            }

            if (_rPlus.Contains(p)) { FocusEdit(); return; }
            if (_rPin.Contains(p)) { ToggleTop(); return; }
            if (_rMenu.Contains(p)) { ShowMainMenu(new Point(_rMenu.Right, _rMenu.Bottom)); return; }
            if (_rMin.Contains(p)) { ToggleCapsule(); return; }
            if (_rCapsule.Contains(p)) { ShowListMenu(p); return; }

            int idx = RowAt(p);
            if (idx >= 0 && idx < _items.Count)
            {
                Rectangle rr = _rows[idx];
                if (CheckRect(rr).Contains(p))
                {
                    _s.Toggle(_items[idx].Id);
                    RefreshMenu();
                    N.InvalidateRect(_h, IntPtr.Zero, false);
                    return;
                }
                if (MoreRect(rr).Contains(p))
                {
                    ShowRowMenu(idx, p);
                    return;
                }
            }
        }

        private void OnLeftUp()
        {
            if (_resizeDir != 0)
            {
                _resizeDir = 0;
                N.ReleaseCapture();
                SaveGeometry();
                return;
            }

        }

        private void OnDoubleClick(IntPtr l)
        {
            if (_collapsed) return;   // 双击不再展开：从清单列表里点进去
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Point p = new Point(x, y);
            int idx = RowAt(p);
            if (idx < 0 || idx >= _items.Count)
            {
                OnLeftDown(l);   // 没点在待办行上：双击的第二下当普通点击（按钮、清单胶囊、收起按钮等）
                return;
            }
            if (CheckRect(_rows[idx]).Contains(p)) return;
            EditTodo(idx);
        }

        private void OnRightUp(IntPtr l)
        {
            if (_collapsed) return;
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Point p = new Point(x, y);
            int idx = RowAt(p);
            if (idx < 0 || idx >= _items.Count)
            {
                ShowMainMenu(p);
                return;
            }
            ShowRowMenu(idx, p);
        }

        private void OnWheel(IntPtr w)
        {
            if (_collapsed) return;
            Layout();
            int delta = (short)((w.ToInt64() >> 16) & 0xFFFF);
            _scroll -= (delta / 120) * RowH(false) * 3;
            ClampScroll();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ClampScroll()
        {
            int content = 0;
            foreach (Rectangle r in _rows) content += r.Height;
            if (content == 0) content = _items.Count * RowH(false);
            int max = content - _rList.Height + Ui.Px(4);
            if (max < 0) max = 0;
            if (_scroll > max) _scroll = max;
            if (_scroll < 0) _scroll = 0;
        }

        // ---------------------------------------------------------------- 操作
        private void SubmitInput()
        {
            if (_edit == IntPtr.Zero) return;
            StringBuilder sb = new StringBuilder(2048);
            N.GetWindowText(_edit, sb, sb.Capacity);
            string text = sb.ToString();
            Log.Write("提交待办: [" + text + "] 长度=" + text.Length);
            if (text.Trim().Length == 0) return;
            _s.Add(text);
            N.SetWindowText(_edit, "");
            _scroll = 999999;
            RefreshMenu();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void FocusEdit()
        {
            if (_edit == IntPtr.Zero) return;
            N.SetFocus(_edit);
        }

        private void EditTodo(int idx)
        {
            TodoItem t = _items[idx];
            PromptWindow pw = new PromptWindow();
            string val;
            if (!pw.ShowModal(_h, "编辑待办", t.Text, out val)) return;
            Log.Write("编辑待办: [" + val + "] 长度=" + val.Length);
            if (val.Trim().Length == 0) return;
            t.Text = val.Trim();
            _s.Save();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ToggleTop()
        {
            SetTop(!_s.S.AlwaysOnTop);
        }

        public void SetTop(bool on)
        {
            _s.S.AlwaysOnTop = on;
            N.SetWindowPos(_h, on ? W.HWND_TOPMOST : W.HWND_NOTOPMOST, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
            _s.Save();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        // 设置窗口改了视觉参数后立即生效
        // 字体/字间距变了：重建字体、重排列表
        public void ApplyFontSettings()
        {
            T.Init(Ui.Scale * (float)_s.S.FontScale);
            T.CharSpace = _s.S.CharSpace * (float)Ui.Scale;
            if (_edit != IntPtr.Zero)
            {
                if (_editFont != IntPtr.Zero) { N.DeleteObject(_editFont); _editFont = IntPtr.Zero; }
                _editFont = EditFont();
                if (_editFont != IntPtr.Zero) N.SendMessage(_edit, W.WM_SETFONT, _editFont, new IntPtr(1));
            }
            if (_drop != null) _drop.CloseNow();
            if (_cap != null) _cap.ApplyVisual();
            _scroll = 0;
            if (_h != IntPtr.Zero)
            {
                Layout();
                N.InvalidateRect(_h, IntPtr.Zero, false);
            }
        }

        public void ApplyThemeSettings()
        {
            T.ApplyTheme(_s.S.Theme);
            if (_bgBrush != IntPtr.Zero) { N.DeleteObject(_bgBrush); _bgBrush = IntPtr.Zero; }
            _bgBrush = N.CreateSolidBrush(ColorRef(T.Bg));
            if (_cap != null) _cap.ApplyVisual();
            if (_drop != null) _drop.Refresh();          // 菜单开着也直接换成新配色
            if (_settings != null) _settings.Repaint();  // 设置窗自己也跟着换
            if (_h != IntPtr.Zero) N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        public void RefreshList()
        {
            _items = _s.Visible();
            _scroll = 0;
            if (_h != IntPtr.Zero) N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        public void ApplyVisualSettings()
        {
            if (_cap != null) _cap.ApplyVisual();
            if (_h != IntPtr.Zero) N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        public bool IsCollapsed { get { return _collapsed; } }

        // 面板圆角半径：绘制与窗口裁剪必须用同一个值，否则边缘会露出底板色，看起来像毛边
        private int RoundR { get { return Ui.Px(18); } }

        public void OpenSettings()
        {
            if (_settings == null) _settings = new SettingsWindow();
            _settings.Open(this, _s);
        }

        private void ToggleCapsule()
        {
            if (_visible) HidePanel();
            else ShowPanel();
        }

        public void AttachCapsule(CapsuleWindow cap)
        {
            _cap = cap;
        }

        public bool PanelVisible { get { return _visible; } }

        public void OpenMenuFromCapsule(CapsuleWindow cap)
        {
            if (_drop != null)
            {
                if (_drop.IsClosing) { _drop.CancelClose(); cap.SetMenuOpen(true); return; }   // 收回途中再点：原路滑回来
                _drop.CloseAnimated();                                   // 点胶囊收回：播收回动画
                cap.SetMenuOpen(false);                                  // 箭头立刻跟着变，不等动画播完
                return;
            }
            Rectangle r = cap.ScreenRect();
            DropListWindow w = new DropListWindow();
            if (w.Open(this, r, cap.Side))
            {
                _drop = w;
                cap.SetMenuOpen(true);
            }
        }

        public void ShowPanelMenuAtCursor()
        {
            if (_visible) HidePanel();
            else ShowPanel();
        }

        public void ShowPanel()
        {
            if (_h == IntPtr.Zero) return;
            if (_visible)
            {
                N.SetForegroundWindow(_h);
                return;
            }
            _visible = true;
            _s.S.Collapsed = false;

            int w = Ui.Px((int)(_s.S.WinWidth <= 0 ? 396 : _s.S.WinWidth));
            int h = Ui.Px((int)(_s.S.WinHeight <= 0 ? 576 : _s.S.WinHeight));
            if (w < Ui.Px(320)) w = Ui.Px(320);
            if (h < Ui.Px(400)) h = Ui.Px(400);
            Rectangle wa = ScreenRect();
            int left = _s.S.WinLeft >= 0 ? (int)(_s.S.WinLeft * Ui.Scale) : (wa.Right - w - Ui.Px(40));
            int top = _s.S.WinTop >= 0 ? (int)(_s.S.WinTop * Ui.Scale) : (wa.Top + Ui.Px(60));
            if (left + w > wa.Right) left = wa.Right - w;
            if (left < wa.Left) left = wa.Left;
            if (top + h > wa.Bottom) top = wa.Bottom - h;
            if (top < wa.Top) top = wa.Top;

            bool wasShowing = N.IsWindowVisible(_h);   // 收缩动画中被打断时窗口还显示着
            N.SetWindowPos(_h, IntPtr.Zero, left, top, w, h, W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            N.SetWindowPos(_h, _s.S.AlwaysOnTop ? W.HWND_TOPMOST : W.HWND_NOTOPMOST,
                0, 0, 0, 0, W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
            N.ShowWindow(_h, W.SW_SHOW);
            if (_edit != IntPtr.Zero) N.ShowWindow(_edit, W.SW_HIDE);
            N.InvalidateRect(_h, IntPtr.Zero, false);
            if (!wasShowing) StartFadeIn();
            StartRegion(new Rectangle(0, 0, Ui.Px(64), Ui.Px(64)), new Rectangle(0, 0, _w, _hgt), 1);
            N.SetForegroundWindow(_h);
            if (_cap != null) _cap.BringToFront();   // 胶囊始终可点
            _s.Save();
        }

        public void SetMenuForFullScreen(bool visible)
        {
            if (_drop == null) return;
            if (visible) _drop.ShowTemp();
            else _drop.HideTemp();
        }

        public bool MenuOpen { get { return _drop != null; } }

        public void CloseMenu()
        {
            if (_drop != null) _drop.CloseNow();
        }

        // 数据一变就通知常驻的清单菜单重新读一遍（清单增删改、数量增减、当前清单切换）
        private void RefreshMenu()
        {
            if (_drop == null) return;
            if (_cap != null) _drop.UpdateAnchor(_cap.ScreenRect());
            _drop.Refresh();
            _drop.BringToFront();
        }

        public void HidePanel()
        {
            if (!_visible || _h == IntPtr.Zero) return;
            _visible = false;
            // 还在淡入就立刻停掉并恢复不透明，避免和收缩动画打架
            N.KillTimer(_h, new IntPtr(TIMER_FADE));
            try
            {
                IntPtr ex = N.GetWindowLongPtrSafe(_h, W.GWL_EXSTYLE);
                if ((ex.ToInt64() & (long)W.WS_EX_LAYERED) != 0)
                    N.SetWindowLongPtr(_h, W.GWL_EXSTYLE, new IntPtr(ex.ToInt64() & ~(long)W.WS_EX_LAYERED));
            }
            catch { }
            StartRegion(new Rectangle(0, 0, _w, _hgt), new Rectangle(0, 0, Ui.Px(2), Ui.Px(2)), 2);
        }

        private void HidePanelCore()
        {
            SaveGeometry();
            // 先隐藏再写盘：写文件可能阻塞几十毫秒，放在隐藏之后就不会拖住动画最后一帧
            N.ShowWindow(_h, W.SW_HIDE);
            if (_edit != IntPtr.Zero) N.ShowWindow(_edit, W.SW_HIDE);
            if (_cap != null) _cap.BringToFront();   // 面板让位后把胶囊提到最前，避免露出未重绘的空白
            _s.S.Collapsed = true;
            _s.Save();
        }

        // 展开时 120ms 淡入，避免"啪"地跳出来
        private void StartFadeIn()
        {
            try
            {
                IntPtr ex = N.GetWindowLongPtrSafe(_h, W.GWL_EXSTYLE);
                N.SetWindowLongPtr(_h, W.GWL_EXSTYLE, new IntPtr(ex.ToInt64() | (long)W.WS_EX_LAYERED));
                N.SetLayeredWindowAttributes(_h, 0, 0, W.LWA_ALPHA);
                _fadeStart = Environment.TickCount;
                N.SetTimer(_h, new IntPtr(TIMER_FADE), 16, IntPtr.Zero);
            }
            catch { }
        }

        private void FadeTick()
        {
            int p = unchecked(Environment.TickCount - _fadeStart);
            int alpha = p >= FADE_MS ? 255 : p * 255 / FADE_MS;
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            try { N.SetLayeredWindowAttributes(_h, 0, (byte)alpha, W.LWA_ALPHA); }
            catch { }

            if (alpha >= 255)
            {
                N.KillTimer(_h, new IntPtr(TIMER_FADE));
                try
                {
                    IntPtr ex = N.GetWindowLongPtrSafe(_h, W.GWL_EXSTYLE);
                    N.SetWindowLongPtr(_h, W.GWL_EXSTYLE, new IntPtr(ex.ToInt64() & ~(long)W.WS_EX_LAYERED));
                }
                catch { }
            }
        }

        // ---- 展开/收起的矩形裁剪动画：展开从左上方长出，收起往右下方缩回
        // 补间模型：记录当前边界，每段从当前值走向目标；时长按剩余距离折算，可随时打断
        private void StartRegion(Rectangle from, Rectangle to, int mode)
        {
            if (_regMode == 0)
            {
                _regL = from.Left; _regT = from.Top; _regR = from.Right; _regB = from.Bottom;
            }
            _regTo = to;
            _regMode = mode;
            // 速度按窗口全幅折算：全幅约走 REGION_MS，剩余越少走得越快；打断时目标一换，直接接着追
            float span = Math.Max(1f, Math.Max((float)_w, (float)_hgt));
            _regSpeed = span / REGION_MS;
            _regLast = Environment.TickCount;

            int l = (int)Math.Round(_regL), tp = (int)Math.Round(_regT);
            int r = (int)Math.Round(_regR), b = (int)Math.Round(_regB);
            int rad = RoundR * 2;
            if (rad > r - l) rad = Math.Max(2, r - l);
            if (rad > b - tp) rad = Math.Max(2, b - tp);
            IntPtr rgn = N.CreateRoundRectRgn(l, tp, r, b, rad, rad);
            N.SetWindowRgn(_h, rgn, true);
            N.SetTimer(_h, new IntPtr(TIMER_REGION), 16, IntPtr.Zero);
        }

        private void RegionTick()
        {
            int now = Environment.TickCount;
            float dt = unchecked(now - _regLast);
            if (dt < 0f) dt = 0f;
            if (dt > 50f) dt = 50f;      // 卡了一下也别一下跳太远
            _regLast = now;

            float d = Math.Max(Math.Max(Math.Abs(_regTo.Left - _regL), Math.Abs(_regTo.Top - _regT)),
                               Math.Max(Math.Abs(_regTo.Right - _regR), Math.Abs(_regTo.Bottom - _regB)));
            float step = _regSpeed * dt;
            bool reached = false;
            if (step >= d)
            {
                _regL = _regTo.Left; _regT = _regTo.Top; _regR = _regTo.Right; _regB = _regTo.Bottom;
                reached = true;
            }
            else if (d > 0.01f)
            {
                float k = step / d;
                _regL += (_regTo.Left - _regL) * k;
                _regT += (_regTo.Top - _regT) * k;
                _regR += (_regTo.Right - _regR) * k;
                _regB += (_regTo.Bottom - _regB) * k;
            }

            int l = (int)Math.Round(_regL);
            int tp = (int)Math.Round(_regT);
            int r = (int)Math.Round(_regR);
            int b = (int)Math.Round(_regB);
            if (r < l + 2) r = l + 2;
            if (b < tp + 2) b = tp + 2;

            // 收起的最后一段：区域小到看不出了就直接收尾，不再显示这个小方块
            bool done = reached || (_regMode == 2 && (r - l) <= 6 && (b - tp) <= 6);

            // 动画的每一步也用圆角区域：矩形区域会把面板的圆角切成直角，展开时左上角就会露出来
            int rad = RoundR * 2;
            if (rad > r - l) rad = Math.Max(2, r - l);
            if (rad > b - tp) rad = Math.Max(2, b - tp);
            IntPtr rgn = N.CreateRoundRectRgn(l, tp, r, b, rad, rad);
            N.SetWindowRgn(_h, rgn, true);

            if (done)
            {
                N.KillTimer(_h, new IntPtr(TIMER_REGION));

                if (_regMode == 1)
                {
                    N.SetWindowRgn(_h, IntPtr.Zero, true);
                    ApplyRegion(RoundR);
                    if (_edit != IntPtr.Zero) N.ShowWindow(_edit, W.SW_SHOW);
                    N.InvalidateRect(_h, IntPtr.Zero, false);
                }
                else
                {
                    // 先隐藏窗口，再清掉裁剪区域。
                    // 反过来写（先 SetWindowRgn(NULL)）会让整块面板在一帧内重新可见 —— 就是那一下闪烁。
                    HidePanelCore();
                    N.SetWindowRgn(_h, IntPtr.Zero, true);
                    N.TrimWorkingSet();   // 收起动画结束：把这一轮重绘用的页面还给系统
                }
                _regMode = 0;
            }
        }

        // 关闭按钮 / Alt+F4：按设置决定是收托盘还是直接退出
        private void RequestClose()
        {
            if (_quitting) return;
            if (_s.S.CloseToTray && _trayAdded) HideToTray();
            else QuitApp();
        }

        private void HideToTray()
        {
            SaveGeometry();
            N.ShowWindow(_h, W.SW_HIDE);
            // 窗口不可见了，把用不到的页还给系统，任务管理器里的内存立刻降下来
            N.TrimWorkingSet();
        }

        private void ShowFromTray()
        {
            N.RemoveWindowBorder(_h);
            ShowPanel();
            N.SetForegroundWindow(_h);
        }

        private void SaveGeometry()
        {
            RECT rc;
            N.GetWindowRect(_h, out rc);
            if (!_collapsed)
            {
                _s.S.WinLeft = rc.left / Ui.Scale;
                _s.S.WinTop = rc.top / Ui.Scale;
                _s.S.WinWidth = _w / Ui.Scale;
                _s.S.WinHeight = _hgt / Ui.Scale;
            }
            else
            {
                _s.S.CapsuleTop = rc.top / Ui.Scale;
                _s.S.CapsuleSide = (rc.left + _w / 2 > ScreenRect().Left + ScreenRect().Width / 2) ? "right" : "left";
            }
            _s.Save();
        }

        // ---------------------------------------------------------------- 菜单
        private void ShowRowMenu(int idx, Point clientPt)
        {
            TodoItem t = _items[idx];

            DateTime nowRem = DateTime.Now;

            List<MenuWindow.Item> remItems = new List<MenuWindow.Item>();
            remItems.Add(new MenuWindow.Item("5 分钟后", (uint)CMD_REM_5M));
            remItems.Add(new MenuWindow.Item("10 分钟后", (uint)CMD_REM_10M));
            remItems.Add(new MenuWindow.Item("15 分钟后", (uint)CMD_REM_15M));
            remItems.Add(new MenuWindow.Item("30 分钟后", (uint)CMD_REM_30M));
            remItems.Add(new MenuWindow.Item("1 小时后", (uint)CMD_REM_1H));
            remItems.Add(MenuWindow.Item.Sep());
            remItems.Add(new MenuWindow.Item("明天同一时间 " + nowRem.ToString("HH:mm"), (uint)CMD_REM_TOMORROW));
            remItems.Add(new MenuWindow.Item("每周同一时间 " + WeekName(nowRem) + " " + nowRem.ToString("HH:mm"), (uint)CMD_REM_WEEKLY));
            remItems.Add(MenuWindow.Item.Sep());
            remItems.Add(new MenuWindow.Item("自定义时间…", (uint)CMD_REM_CUSTOM));
            if (!string.IsNullOrEmpty(t.RemindAt))
                remItems.Add(new MenuWindow.Item("清除提醒", (uint)CMD_CLEAR_REMIND));

            List<TodoList> others = new List<TodoList>();
            foreach (TodoList l in _s.Lists) if (l.Id != t.ListId) others.Add(l);
            List<MenuWindow.Item> moveItems = new List<MenuWindow.Item>();
            if (others.Count == 0)
            {
                MenuWindow.Item none = new MenuWindow.Item("没有其他清单", 0);
                none.Enabled = false;
                moveItems.Add(none);
            }
            else
            {
                for (int i = 0; i < others.Count && i < 20; i++)
                    moveItems.Add(new MenuWindow.Item(others[i].Name, (uint)(CMD_MOVE_BASE + i)));
            }

            MenuWindow.Item remIt = new MenuWindow.Item("提醒", 0);
            remIt.Sub = remItems;
            MenuWindow.Item moveIt = new MenuWindow.Item("移动到", 0);
            moveIt.Sub = moveItems;

            List<MenuWindow.Item> items = new List<MenuWindow.Item>();
            items.Add(new MenuWindow.Item("编辑…", (uint)CMD_EDIT));
            items.Add(remIt);
            items.Add(new MenuWindow.Item(t.Pinned ? "取消置顶" : "置顶", (uint)CMD_PIN));
            items.Add(moveIt);
            items.Add(MenuWindow.Item.Sep());
            MenuWindow.Item delIt = new MenuWindow.Item("删除", (uint)CMD_DELETE);
            delIt.Danger = true;
            items.Add(delIt);

            POINT scr = new POINT(clientPt.X, clientPt.Y);
            N.ClientToScreen(_h, ref scr);
            uint cmd = new MenuWindow().ShowModal(_h, items, scr.x, scr.y);

            int c = (int)cmd;
            if (c == 0) return;

            if (c == CMD_EDIT) { EditTodo(idx); return; }
            if (c == CMD_REM_5M) QuickRemind(t, 0);
            else if (c == CMD_REM_10M) QuickRemind(t, 1);
            else if (c == CMD_REM_15M) QuickRemind(t, 2);
            else if (c == CMD_REM_30M) QuickRemind(t, 3);
            else if (c == CMD_REM_1H) QuickRemind(t, 4);
            else if (c == CMD_REM_TOMORROW) QuickRemind(t, 5);
            else if (c == CMD_REM_WEEKLY) QuickRemind(t, 6);
            else if (c == CMD_REM_CUSTOM || c == CMD_REMIND) PickRemind(t);
            else if (c == CMD_CLEAR_REMIND) _s.SetRemind(t.Id, "");
            else if (c == CMD_PIN) { t.Pinned = !t.Pinned; _s.Save(); }
            else if (c == CMD_DELETE) _s.Remove(t.Id);
            else if (c >= CMD_MOVE_BASE && c < CMD_MOVE_BASE + 20)
            {
                int mi = c - CMD_MOVE_BASE;
                if (mi < others.Count) _s.Move(t.Id, others[mi].Id);
            }
            RefreshMenu();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ShowListMenu(Point clientPt)
        {
            List<MenuWindow.Item> items = new List<MenuWindow.Item>();
            for (int i = 0; i < _s.Lists.Count && i < 30; i++)
            {
                MenuWindow.Item it = new MenuWindow.Item(_s.Lists[i].Name, (uint)(CMD_LIST_BASE + i));
                it.Checked = (_s.Lists[i].Id == _s.CurrentList);
                items.Add(it);
            }
            items.Add(MenuWindow.Item.Sep());
            items.Add(new MenuWindow.Item("新建清单…", (uint)CMD_NEW_LIST));
            items.Add(new MenuWindow.Item("重命名当前清单…", (uint)CMD_RENAME_LIST));
            MenuWindow.Item delIt = new MenuWindow.Item("删除当前清单…", (uint)CMD_DEL_LIST);
            delIt.Danger = true;
            delIt.Enabled = _s.Lists.Count > 1;
            items.Add(delIt);

            POINT scr = new POINT(_rCapsule.X, _rCapsule.Bottom);
            N.ClientToScreen(_h, ref scr);
            uint cmd = new MenuWindow().ShowModal(_h, items, scr.x, scr.y);

            int c = (int)cmd;
            if (c == 0) return;
            if (c >= CMD_LIST_BASE && c < CMD_LIST_BASE + 30)
            {
                int i = c - CMD_LIST_BASE;
                if (i < _s.Lists.Count) { _s.Switch(_s.Lists[i].Id); _scroll = 0; }
            }
            else if (c == CMD_NEW_LIST)
            {
                PromptWindow pw = new PromptWindow();
                string val;
                if (pw.ShowModal(_h, "新建清单", "", out val)) _s.AddList(val);
                _scroll = 0;
            }
            else if (c == CMD_RENAME_LIST)
            {
                PromptWindow pw = new PromptWindow();
                string val;
                if (pw.ShowModal(_h, "重命名清单", _s.CurList == null ? "" : _s.CurList.Name, out val)) _s.RenameList(val);
            }
            else if (c == CMD_DEL_LIST)
            {
                if (_s.Lists.Count > 1)
                {
                    string name = _s.CurList == null ? "" : _s.CurList.Name;
                    ConfirmWindow cw = new ConfirmWindow();
                    if (cw.Ask(_h, "删除清单", "删除「" + name + "」？\n里面的待办也会一起删掉。", "删除", true))
                        _s.DeleteList();
                }
            }
            RefreshMenu();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ShowMainMenu(Point clientPt)
        {
            List<MenuWindow.Item> items = new List<MenuWindow.Item>();
            items.Add(new MenuWindow.Item("新建待办", (uint)CMD_NEW_TODO));
            items.Add(new MenuWindow.Item("新建清单…", (uint)CMD_NEW_LIST));
            items.Add(new MenuWindow.Item("清除已完成", (uint)CMD_CLEAR_DONE));
            items.Add(MenuWindow.Item.Sep());
            items.Add(new MenuWindow.Item("设置…", (uint)CMD_SETTINGS));
            items.Add(MenuWindow.Item.Sep());
            items.Add(new MenuWindow.Item("关于 esayTodo", (uint)CMD_ABOUT));
            items.Add(new MenuWindow.Item("退出", (uint)CMD_QUIT));

            POINT scr = new POINT(clientPt.X, clientPt.Y);
            N.ClientToScreen(_h, ref scr);
            uint cmd = new MenuWindow().ShowModal(_h, items, scr.x, scr.y);

            int c = (int)cmd;
            if (c == 0) return;
            if (c == CMD_NEW_TODO) { FocusEdit(); return; }
            if (c == CMD_NEW_LIST)
            {
                PromptWindow pw = new PromptWindow();
                string val;
                if (pw.ShowModal(_h, "新建清单", "", out val)) _s.AddList(val);
            }
            else if (c == CMD_CLEAR_DONE) _s.ClearDone();
            else if (c == CMD_SETTINGS) OpenSettings();
            else if (c == CMD_ABOUT)
            {
                ConfirmWindow cw = new ConfirmWindow();
                cw.Info(_h, "关于 esayTodo", "纯 Win32 版 1.0 · 零安装\n数据：" + _s.FilePath);
            }
            else if (c == CMD_QUIT) QuitApp();
            RefreshMenu();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        // ---------------------------------------------------------------- 托盘
        private void SetupTray()
        {
            _nid = new NOTIFYICONDATA();
            _nid.cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONDATA));
            _nid.hWnd = _h;
            _nid.uID = 1;
            _nid.uFlags = W.NIF_MESSAGE | W.NIF_ICON | W.NIF_TIP;
            _nid.uCallbackMessage = W.WM_TRAYICON;
            _nid.hIcon = _icon;
            _nid.szTip = "esayTodo · 待办";
            _trayAdded = N.Shell_NotifyIcon(W.NIM_ADD, ref _nid);
            if (!_trayAdded) Log.Write("托盘添加失败");
        }

        private void ShowTrayMenu()
        {
            List<MenuWindow.Item> items = new List<MenuWindow.Item>();
            MenuWindow.Item top = new MenuWindow.Item("窗口置顶", (uint)CMD_TRAY_TOP);
            top.Checked = _s.S.AlwaysOnTop;
            items.Add(top);
            MenuWindow.Item aut = new MenuWindow.Item("开机自启", (uint)CMD_TRAY_AUTO);
            aut.Checked = AutoStartOn();
            items.Add(aut);
            items.Add(MenuWindow.Item.Sep());
            items.Add(new MenuWindow.Item("设置…", (uint)CMD_TRAY_SETTINGS));
            items.Add(new MenuWindow.Item("退出", (uint)CMD_TRAY_QUIT));

            POINT p;
            N.GetCursorPos(out p);
            uint cmd = new MenuWindow().ShowModal(_h, items, p.x, p.y);

            int c = (int)cmd;
            if (c == 0) return;
            if (c == CMD_TRAY_TOP) ToggleTop();
            else if (c == CMD_TRAY_AUTO) SetAutoStart(!AutoStartOn());
            else if (c == CMD_TRAY_SETTINGS) OpenSettings();
            else if (c == CMD_TRAY_QUIT) QuitApp();
        }

        private static string ExePath()
        {
            try { return Process.GetCurrentProcess().MainModule.FileName; }
            catch { return ""; }
        }

        public static bool AutoStartOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (k == null) return false;
                    if (k.GetValue("EsayTodo") != null) return true;
                    // 老版本（PaperTo）留下的自启项，顺手搬到新名字下
                    if (k.GetValue("PaperTo") != null)
                    {
                        k.SetValue("EsayTodo", "\"" + ExePath() + "\"");
                        k.DeleteValue("PaperTo", false);
                        Log.Write("自启项已从 PaperTo 迁移到 EsayTodo");
                        return true;
                    }
                    return false;
                }
            }
            catch { return false; }
        }

        public static void SetAutoStart(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (k == null) return;
                    if (on) k.SetValue("EsayTodo", "\"" + ExePath() + "\"");
                    else { k.DeleteValue("EsayTodo", false); k.DeleteValue("PaperTo", false); }
                }
            }
            catch (Exception ex) { Log.Write("自启设置失败: " + ex.Message); }
        }

        // ---------------------------------------------------------------- 提醒
        private void CheckReminders()
        {
            DateTime now = DateTime.Now;
            List<TodoItem> due = _s.Due(now);
            if (due.Count == 0) return;
            foreach (TodoItem t in due)
            {
                string label = RemindText(t);
                if (t.Weekly)
                {
                    t.Done = false;
                    _s.AdvanceWeekly(t, now);
                }
                else
                {
                    t.Reminded = true;
                }
                bool exists = false;
                foreach (AlarmTask a in _alarmQueue) if (a.Id == t.Id) { exists = true; break; }
                if (!exists)
                {
                    AlarmTask e = new AlarmTask();
                    e.Id = t.Id;
                    e.Label = label;
                    _alarmQueue.Add(e);
                }
                Balloon("esayTodo · 提醒", t.Text);
            }
            _s.Save();
            TryShowAlarm();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void TryShowAlarm()
        {
            if (_quitting || _alarm != null) return;
            while (_alarmQueue.Count > 0)
            {
                AlarmTask e = _alarmQueue[0];
                _alarmQueue.RemoveAt(0);
                TodoItem t = _s.FindTodo(e.Id);
                if (t == null || t.Done) continue;
                AlarmWindow w = new AlarmWindow();
                if (w.Open(this, t, e.Label, _alarmQueue.Count))
                {
                    _alarm = w;
                    return;
                }
            }
        }

        public void AlarmFinished(AlarmWindow w, string id, int action)
        {
            if (_alarm == w) _alarm = null;
            TodoItem t = _s.FindTodo(id);
            if (t != null)
            {
                if (action == AlarmWindow.ACT_DONE)
                {
                    if (!t.Done) { t.Done = true; _s.Save(); }
                }
                else if (action == AlarmWindow.ACT_SNOOZE)
                {
                    _s.SetRemind(t.Id, DateTime.Now.AddMinutes(5).ToString("yyyy-MM-dd HH:mm"));
                }
            }
            N.InvalidateRect(_h, IntPtr.Zero, false);
            TryShowAlarm();
        }

        private void Balloon(string title, string text)
        {
            if (!_trayAdded) return;
            NOTIFYICONDATA d = _nid;
            d.uFlags = W.NIF_INFO;
            d.szInfoTitle = title;
            d.szInfo = text;
            d.dwInfoFlags = W.NIIF_INFO;
            N.Shell_NotifyIcon(W.NIM_MODIFY, ref d);
        }

        // ---------------------------------------------------------------- 图标
        private static IntPtr MakeIcon()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(32, 32))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.Clear(Color.Transparent);
                        Rectangle r = new Rectangle(1, 1, 30, 30);
                        T.FillRound(g, r, 9, T.Accent);
                        Rectangle inner = new Rectangle(9, 9, 15, 15);
                        T.Check(g, inner, T.OnAccent, 3.2f);
                    }
                    return bmp.GetHicon();
                }
            }
            catch (Exception ex)
            {
                Log.Write("生成图标失败: " + ex.Message);
                return IntPtr.Zero;
            }
        }

        // ---------------------------------------------------------------- 退出
        private void QuitApp()
        {
            _quitting = true;
            if (_drop != null) { _drop.CloseNow(); _drop = null; }
            if (_cap != null) { _cap.HideNow(); _cap = null; }
            if (_settings != null) { _settings.CloseNow(); _settings = null; }
            if (_alarm != null) { _alarm.Shutdown(); _alarm = null; }
            SaveGeometry();
            if (_trayAdded)
            {
                NOTIFYICONDATA d = _nid;
                N.Shell_NotifyIcon(W.NIM_DELETE, ref d);
                _trayAdded = false;
            }
            N.DestroyWindow(_h);
        }

        private void CleanUp()
        {
            N.KillTimer(_h, new IntPtr(TIMER_CHECK));
            N.KillTimer(_h, new IntPtr(TIMER_DROP));
            N.KillTimer(_h, new IntPtr(TIMER_CAP));
            try { N.PlaySound(null, IntPtr.Zero, 0); }
            catch { }
            if (_drop != null) { _drop.CloseNow(); _drop = null; }
            if (_alarm != null) { _alarm.Shutdown(); _alarm = null; }
            if (_trayAdded)
            {
                NOTIFYICONDATA d = _nid;
                N.Shell_NotifyIcon(W.NIM_DELETE, ref d);
                _trayAdded = false;
            }
            if (_icon != IntPtr.Zero) { N.DestroyIcon(_icon); _icon = IntPtr.Zero; }
            if (_bgBrush != IntPtr.Zero) N.DeleteObject(_bgBrush);
            if (_editFont != IntPtr.Zero) { N.DeleteObject(_editFont); _editFont = IntPtr.Zero; }
            ReleaseBuffer();
        }
    }
}
