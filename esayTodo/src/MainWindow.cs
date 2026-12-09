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
        private const int CMD_CAPSULE = 914;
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

        private const int WM_APP_SUBMIT = 0x0400 + 7;
        private const int WM_APP_CAPSULE = 0x0400 + 8;
        private const int WM_APP_HIDE = 0x0400 + 9;

        private const int HOT_NONE = 0;
        private const int HOT_PLUS = 1;
        private const int HOT_PIN = 2;
        private const int HOT_MENU = 3;
        private const int HOT_MIN = 4;
        private const int HOT_CLOSE = 5;
        private const int HOT_CAPSULE = 6;

        private Store _s;
        private List<TodoItem> _items = new List<TodoItem>();
        private List<Rectangle> _rows = new List<Rectangle>();
        private int _scroll;
        private int _hot = HOT_NONE;
        private int _hotRow = -1;

        private Rectangle _rPlus, _rPin, _rMenu, _rMin, _rClose, _rCapsule, _rHeader, _rList, _rInput;
        private Rectangle _editPlaced = Rectangle.Empty;
        private IntPtr _edit = IntPtr.Zero;
        private IntPtr _editFont = IntPtr.Zero;
        private IntPtr _bgBrush = IntPtr.Zero;

        private bool _collapsed;
        private bool _capPressed;
        private bool _capMoved;
        private bool _hadDrop;
        private string _capSide = "right";
        private int _capEdgePos = 0;
        private int _capInset = 0;
        private bool _capHiddenByFs;
        private int _capAnimFrom;
        private int _capAnimTo;
        private int _capAnimStart;
        private bool _capAnimating;
        private int _capTick;
        private bool _layered;
        private bool _capDragging;
        private const int CAP_ANIM_MS = 170;
        private const int CAP_FADE_DELAY = 1000;

        private int _capAlpha = 255;
        private int _capAlphaTarget = 255;
        private int _capIdleAt;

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

        private int HalfInset()
        {
            Rectangle full = CapsuleRect(0);
            return (full.Width < full.Height) ? full.Height / 2 : full.Width / 2;
        }
        private int _resizeDir;
        private POINT _resizeDown;
        private RECT _resizeRect;
        private POINT _capDown;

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
            _collapsed = s.S.Collapsed;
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

            if (_collapsed) EnterCapsule(true);

            SetupTray();
            N.SetTimer(_h, new IntPtr(1), 15000, IntPtr.Zero);
            N.SetTimer(_h, new IntPtr(TIMER_CAP), 16, IntPtr.Zero);
            N.RemoveWindowBorder(_h);
            N.ShowWindow(_h, W.SW_SHOW);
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
            _rClose = new Rectangle(x, by, bw, bh);
            x -= bw + gap; _rMin = new Rectangle(x, by, bw, bh);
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

            if (_collapsed)
            {
                PaintCapsule(g, w, h);
                return;
            }

            // 标题栏
            DrawIconButton(g, _rPlus, "+", _hot == HOT_PLUS, false);
            T.TextLeft(g, "EsayTodo", T.Title, T.Text, _rPlus.Right + Ui.Px(9), Ui.Px(10), Ui.Px(120), Ui.Px(26));

            DrawIconButton(g, _rPin, _s.S.AlwaysOnTop ? "★" : "☆", _hot == HOT_PIN, _s.S.AlwaysOnTop);
            DrawIconButton(g, _rMenu, "⋯", _hot == HOT_MENU, false);
            DrawMinButton(g);
            DrawIconButton(g, _rClose, "✕", _hot == HOT_CLOSE, false);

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
                int hh = Ui.Px(38);
                if (NeedTwoLines(g, _items[i])) hh = Ui.Px(58);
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
                T.Str(g, "这一页还是空的", T.Body, Color.FromArgb(0xB9, 0xC2, 0xB3),
                    _rList, StringAlignment.Center, StringAlignment.Center, false);
            }
            g.Clip = old;
            old.Dispose();

            // 滚动条
            DrawScrollBar(g);

            // 底部输入
            T.TextLeft(g, "＋", T.Icon, Color.FromArgb(0xA9, 0xB4, 0x9F), _rInput.X + Ui.Px(6), _rInput.Y, Ui.Px(20), _rInput.Height);

            // 外边框
            T.StrokeRound(g, new Rectangle(0, 0, w - 1, h - 1), Ui.Px(18), Color.FromArgb(0xE3, 0xE9, 0xDA), Math.Max(1f, Ui.Scale));
        }

        private void DrawMinButton(Graphics g)
        {
            if (_hot == HOT_MIN) T.FillRound(g, _rMin, Ui.Px(8), Color.FromArgb(0xEF, 0xF3, 0xE7));
            Rectangle pill = new Rectangle(_rMin.X + _rMin.Width / 2 - Ui.Px(5), _rMin.Y + Ui.Px(4), Ui.Px(10), Ui.Px(16));
            T.FillRound(g, pill, Ui.Px(5), _hot == HOT_MIN ? T.AccentDeep : T.Muted);
        }

        private void DrawIconButton(Graphics g, Rectangle r, string glyph, bool hot, bool active)
        {
            if (hot)
            {
                T.FillRound(g, r, Ui.Px(8), Color.FromArgb(0xEF, 0xF3, 0xE7));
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
                T.Check(g, inner, Color.White, Math.Max(1.4f, 1.9f * Ui.Scale));
            }
            else
            {
                T.FillRound(g, chk, Ui.Px(6), Color.White);
                T.StrokeRound(g, chk, Ui.Px(6), Color.FromArgb(0xCF, 0xD9, 0xC4), Math.Max(1f, 1.3f * Ui.Scale));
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
                    Color mc = overdue ? T.Danger : (t.Weekly ? T.Accent : Color.FromArgb(0xA9, 0xB4, 0x9F));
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
                try { mw = g.MeasureString(t.Text, T.Body).Width; }
                catch { mw = textW; }
                if (mw > textW) mw = textW;
                int ly = rr.Y + rr.Height / 2;
                using (Pen p = new Pen(T.TextDone, Math.Max(1f, Ui.Scale)))
                {
                    g.DrawLine(p, textX + 1, ly, textX + 1 + (int)mw, ly);
                }
            }

            Rectangle more = MoreRect(rr);
            T.TextCenter(g, "⋯", T.Icon, Color.FromArgb(0xC4, 0xCD, 0xC0), more);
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

        private void ToggleDropList()
        {
            if (_drop != null)
            {
                _drop.CloseNow();
                return;
            }
            RECT rc;
            N.GetWindowRect(_h, out rc);
            Rectangle capRect = new Rectangle(rc.left, rc.top, rc.right - rc.left, rc.bottom - rc.top);
            DropListWindow w = new DropListWindow();
            if (w.Open(this, capRect, _capSide)) _drop = w;
        }

        public void OnDropClosed(DropListWindow w)
        {
            if (_drop == w) _drop = null;
        }

        public void OpenFromCapsule()
        {
            N.ShowWindow(_h, W.SW_SHOW);
            ExpandFromCapsule();
            N.SetForegroundWindow(_h);
        }

        private void SnapCapsule()
        {
            _capDragging = false;
            RECT rc;
            N.GetWindowRect(_h, out rc);
            Rectangle wa = ScreenRect();
            int cx = rc.left + _w / 2;
            int cy = rc.top + _hgt / 2;
            int dL = cx - wa.Left;
            int dR = wa.Right - cx;
            int dT = cy - wa.Top;
            int dB = wa.Bottom - cy;
            int m = Math.Min(Math.Min(dL, dR), Math.Min(dT, dB));

            if (m == dL) _capSide = "left";
            else if (m == dR) _capSide = "right";
            else if (m == dT) _capSide = "top";
            else _capSide = "bottom";

            _capEdgePos = (_capSide == "left" || _capSide == "right") ? rc.top : rc.left;
            _capInset = 0;
            ApplyCapsulePos();
            SaveCapsuleGeometry();
            _s.Save();
            N.InvalidateRect(_h, IntPtr.Zero, false);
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
            try { return g.MeasureString(t.Text, T.Body).Width > w; }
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
                Color.FromArgb(0xDC, 0xE2, 0xD2));
        }

        private void PaintCapsule(Graphics g, int w, int h)
        {
            int rad = Math.Min(w, h) / 2;
            T.FillRound(g, new Rectangle(-1, -1, w + 2, h + 2), rad + 1, T.Capsule);

            string cnt = _s.UndoneCount().ToString();
            float a = Math.Max(1f, Ui.Scale);
            bool horiz = (_capSide == "left" || _capSide == "right");

            float ax, ay;
            Rectangle numRect;
            if (_capSide == "right")
            {
                ax = w * 0.26f; ay = h / 2f;
                numRect = new Rectangle(w / 2, 0, w - w / 2, h);
            }
            else if (_capSide == "left")
            {
                ax = w * 0.74f; ay = h / 2f;
                numRect = new Rectangle(0, 0, w / 2, h);
            }
            else if (_capSide == "bottom")
            {
                ax = w / 2f; ay = h * 0.26f;
                numRect = new Rectangle(0, h / 2, w, h - h / 2);
            }
            else
            {
                ax = w / 2f; ay = h * 0.74f;
                numRect = new Rectangle(0, 0, w, h / 2);
            }

            T.Str(g, cnt, T.Mini, T.AccentDeep, numRect, StringAlignment.Center, StringAlignment.Center, false);

            PointF[] tri = new PointF[3];
            if (horiz)
            {
                float d = (_capSide == "left") ? 1f : -1f;
                tri[0] = new PointF(ax - 2 * a * d, ay - 4.5f * a);
                tri[1] = new PointF(ax - 2 * a * d, ay + 4.5f * a);
                tri[2] = new PointF(ax + 3.5f * a * d, ay);
            }
            else
            {
                float d = (_capSide == "top") ? 1f : -1f;
                tri[0] = new PointF(ax - 4.5f * a, ay - 2 * a * d);
                tri[1] = new PointF(ax + 4.5f * a, ay - 2 * a * d);
                tri[2] = new PointF(ax, ay + 3.5f * a * d);
            }
            using (SolidBrush b = new SolidBrush(T.AccentDeep))
            {
                g.FillPolygon(b, tri);
            }
        }

        // ---------------------------------------------------------------- 胶囊几何
        private Rectangle CapsuleRect(int inset)
        {
            Rectangle wa = ScreenRect();
            bool horiz = (_capSide == "left" || _capSide == "right");
            float k = CapScale;
            int cw = Ui.Pxf((horiz ? 56 : 34) * k);
            int ch = Ui.Pxf((horiz ? 34 : 56) * k);
            int x, y;
            if (_capSide == "left")
            {
                x = wa.Left - inset;
                y = _capEdgePos;
                if (y < wa.Top) y = wa.Top;
                if (y + ch > wa.Bottom) y = wa.Bottom - ch;
            }
            else if (_capSide == "right")
            {
                x = wa.Right - cw + inset;
                y = _capEdgePos;
                if (y < wa.Top) y = wa.Top;
                if (y + ch > wa.Bottom) y = wa.Bottom - ch;
            }
            else if (_capSide == "top")
            {
                x = _capEdgePos;
                if (x < wa.Left) x = wa.Left;
                if (x + cw > wa.Right) x = wa.Right - cw;
                y = wa.Top - inset;
            }
            else
            {
                x = _capEdgePos;
                if (x < wa.Left) x = wa.Left;
                if (x + cw > wa.Right) x = wa.Right - cw;
                y = wa.Bottom - ch + inset;
            }
            return new Rectangle(x, y, cw, ch);
        }

        private void ApplyCapsulePos()
        {
            if (!_collapsed) return;
            if (_layered) { RenderCapsuleLayered(); return; }
            Rectangle r = CapsuleRect(_capInset);
            if (r.Width == _w && r.Height == _hgt)
                N.SetWindowPos(_h, IntPtr.Zero, r.X, r.Y, 0, 0,
                    W.SWP_NOSIZE | W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            else
                N.SetWindowPos(_h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height,
                    W.SWP_NOZORDER | W.SWP_NOACTIVATE);
        }

        private void SaveCapsuleGeometry()
        {
            Rectangle r = CapsuleRect(0);
            _s.S.CapsuleSide = _capSide;
            _s.S.CapsuleLeft = r.X / (double)Ui.Scale;
            _s.S.CapsuleTop = r.Y / (double)Ui.Scale;
        }

        private void CapsuleTick()
        {
            if (!_collapsed) { _capAnimating = false; return; }

            // 透明度：缩回后延迟 1 秒变淡，鼠标靠近立即恢复
            UpdateCapAlpha();

            // 动画中：按时间做 ease-out，16ms 一帧
            if (_capAnimating)
            {
                int t = Environment.TickCount - _capAnimStart;
                float p = t / (float)CAP_ANIM_MS;
                if (p < 0f) p = 0f;
                if (p > 1f) p = 1f;
                float e = 1f - (1f - p) * (1f - p) * (1f - p);
                _capInset = (int)Math.Round(_capAnimFrom + (_capAnimTo - _capAnimFrom) * e);
                ApplyCapsulePos();
                if (p >= 1f)
                {
                    _capInset = _capAnimTo;
                    _capAnimating = false;
                    if (_capInset > 0) _capIdleAt = Environment.TickCount;
                }
                return;
            }

            if (_capPressed || _capDragging || _resizeDir != 0) return;

            // 静止时节流：约每 128ms 检查一次
            _capTick++;
            if (_capTick % 8 != 0) return;

            bool fs = _s.S.CapsuleHideFullScreen && IsFullScreenApp();
            if (fs != _capHiddenByFs)
            {
                _capHiddenByFs = fs;
                if (fs) N.ShowWindow(_h, W.SW_HIDE);
                else N.ShowWindow(_h, W.SW_SHOWNA);
            }
            if (fs) return;

            POINT cur;
            N.GetCursorPos(out cur);
            Rectangle full = CapsuleRect(0);
            Rectangle hit = full;
            hit.Inflate(Ui.Px(10), Ui.Px(10));
            bool hover = hit.Contains(new Point(cur.x, cur.y));

            int half = HalfInset();
            int target = (hover || !_s.S.CapsuleAutoShrink) ? 0 : half;
            if (_capInset != target) StartCapAnim(target);
            else if (_layered) RenderCapsuleLayered();

            int idleAlpha = (int)Math.Round(_s.S.CapsuleIdleAlpha * 2.55);
            bool idle = !hover && target > 0 && _capInset > 0 &&
                        (Environment.TickCount - _capIdleAt >= CAP_FADE_DELAY);
            _capAlphaTarget = idle ? idleAlpha : 255;
        }

        private void UpdateCapAlpha()
        {
            if (_capAlpha == _capAlphaTarget) return;
            int d = _capAlphaTarget - _capAlpha;
            int step = Math.Abs(d) / 3;
            if (step < 8) step = 8;
            if (d > 0) _capAlpha = Math.Min(_capAlphaTarget, _capAlpha + step);
            else _capAlpha = Math.Max(_capAlphaTarget, _capAlpha - step);
            if (_layered) RenderCapsuleLayered();
        }

        private void StartCapAnim(int to)
        {
            if (to == _capInset && !_capAnimating) return;
            _capAnimFrom = _capInset;
            _capAnimTo = to;
            _capAnimStart = Environment.TickCount;
            _capAnimating = true;
        }

        private void EnterLayeredMode()
        {
            if (_layered || _h == IntPtr.Zero) return;
            IntPtr ex = N.GetWindowLongPtrSafe(_h, W.GWL_EXSTYLE);
            N.SetWindowLongPtr(_h, W.GWL_EXSTYLE, new IntPtr(ex.ToInt64() | (long)W.WS_EX_LAYERED));
            N.SetWindowRgn(_h, IntPtr.Zero, true);
            N.SetWindowPos(_h, IntPtr.Zero, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOZORDER | W.SWP_NOACTIVATE | W.SWP_FRAMECHANGED);
            N.RemoveWindowBorder(_h);
            _layered = true;
        }

        private void ExitLayeredMode()
        {
            if (!_layered || _h == IntPtr.Zero) return;
            IntPtr ex = N.GetWindowLongPtrSafe(_h, W.GWL_EXSTYLE);
            N.SetWindowLongPtr(_h, W.GWL_EXSTYLE, new IntPtr(ex.ToInt64() & ~(long)W.WS_EX_LAYERED));
            N.SetWindowPos(_h, IntPtr.Zero, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOZORDER | W.SWP_NOACTIVATE | W.SWP_FRAMECHANGED);
            _layered = false;
            N.SetWindowRgn(_h, IntPtr.Zero, true);
            N.InvalidateRect(_h, IntPtr.Zero, true);
        }

        // 分层窗口渲染：32 位预乘 alpha 位图；可选超采样让圆角更细腻
        private void RenderCapsuleLayered()
        {
            if (!_layered || _h == IntPtr.Zero) return;
            Rectangle r = CapsuleRect(_capInset);
            int w = r.Width, h = r.Height;
            if (w <= 0 || h <= 0) return;

            int ss = _s.S.CapsuleSmooth;
            if (ss < 1) ss = 1;
            if (ss > 4) ss = 4;

            IntPtr screenDC = N.GetDC(IntPtr.Zero);
            IntPtr memDC = N.CreateCompatibleDC(screenDC);
            try
            {
                BITMAPINFO bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h;
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0;

                IntPtr bits;
                IntPtr hbmp = N.CreateDIBSection(memDC, ref bmi, 0, out bits, IntPtr.Zero, 0);
                if (hbmp == IntPtr.Zero) return;

                IntPtr old = N.SelectObject(memDC, hbmp);
                try
                {
                    using (Bitmap bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits))
                    {
                        if (ss == 1)
                        {
                            using (Graphics g = Graphics.FromImage(bmp))
                            {
                                SetupCapGraphics(g);
                                g.Clear(Color.Transparent);
                                PaintCapsule(g, w, h);
                            }
                        }
                        else
                        {
                            int bw = w * ss, bh = h * ss;
                            using (Bitmap big = new Bitmap(bw, bh, PixelFormat.Format32bppPArgb))
                            {
                                using (Graphics g = Graphics.FromImage(big))
                                {
                                    SetupCapGraphics(g);
                                    g.ScaleTransform(ss, ss);
                                    g.Clear(Color.Transparent);
                                    PaintCapsule(g, w, h);
                                }
                                using (Graphics g2 = Graphics.FromImage(bmp))
                                {
                                    g2.CompositingMode = CompositingMode.SourceCopy;
                                    g2.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                    g2.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                    g2.DrawImage(big, new Rectangle(0, 0, w, h));
                                }
                            }
                        }
                    }

                    POINT dst = new POINT(r.X, r.Y);
                    POINT src = new POINT(0, 0);
                    SIZE size = new SIZE(w, h);
                    BLENDFUNCTION bf = new BLENDFUNCTION();
                    bf.BlendOp = 0;
                    bf.BlendFlags = 0;
                    int alpha = _capAlpha;
                    if (alpha < 0) alpha = 0;
                    if (alpha > 255) alpha = 255;
                    bf.SourceConstantAlpha = (byte)alpha;
                    bf.AlphaFormat = 1;
                    N.UpdateLayeredWindow(_h, screenDC, ref dst, ref size, memDC, ref src, 0, ref bf, W.ULW_ALPHA);
                }
                finally
                {
                    N.SelectObject(memDC, old);
                    N.DeleteObject(hbmp);
                }
            }
            catch (Exception ex)
            {
                Log.Write("胶囊渲染失败: " + ex.Message);
            }
            finally
            {
                N.DeleteDC(memDC);
                N.ReleaseDC(IntPtr.Zero, screenDC);
            }
        }

        private static void SetupCapGraphics(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode = PixelOffsetMode.None;
        }

        private bool IsFullScreenApp()
        {
            try
            {
                IntPtr fg = N.GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == _h) return false;
                StringBuilder sb = new StringBuilder(64);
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
                        ReleaseBuffer();
                        if (!_layered) ApplyRegion(_collapsed ? Math.Min(_w, _hgt) / 2 : Ui.Px(18));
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
                        if (!_layered)
                        {
                            Layout();
                            PlaceEdit();
                            DoPaint(dc);
                        }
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
                    {
                        int k = w.ToInt32();
                        if (N.GetKeyState(0x11) < 0 && k == 77) { ToggleCapsule(); return IntPtr.Zero; }
                        if (N.GetKeyState(0x11) < 0 && k == 72) { HideToTray(); return IntPtr.Zero; }
                        if (N.GetKeyState(0x11) < 0 && k == 78) { FocusEdit(); return IntPtr.Zero; }
                        return IntPtr.Zero;
                    }

                case W.WM_NCLBUTTONDBLCLK:
                    return IntPtr.Zero;

                case W.WM_EXITSIZEMOVE:
                    if (_collapsed) SnapCapsule();
                    else SaveGeometry();
                    return IntPtr.Zero;

                case W.WM_TIMER:
                    {
                        long tid = w.ToInt64();
                        if (tid == TIMER_CHECK) CheckReminders();
                        else if (tid == TIMER_CAP) CapsuleTick();
                        else if (tid == TIMER_DROP)
                        {
                            N.KillTimer(_h, new IntPtr(TIMER_DROP));
                            if (_collapsed && _drop == null && N.GetForegroundWindow() == _h) ToggleDropList();
                        }
                        return IntPtr.Zero;
                    }

                case W.WM_TRAYICON:
                    {
                        int msg = (int)(l.ToInt64() & 0xFFFF);
                        if (msg == 0x0205) ShowTrayMenu();
                        else if (msg == 0x0202 || msg == 0x0203) ShowFromTray();
                        return IntPtr.Zero;
                    }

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
                _rMin.Contains(pt) || _rClose.Contains(pt) || _rCapsule.Contains(pt) ||
                _rInput.Contains(pt))
                return new IntPtr(W.HTCLIENT);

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

            if (_capPressed)
            {
                POINT cur;
                N.GetCursorPos(out cur);
                int dx = cur.x - _capDown.x;
                int dy = cur.y - _capDown.y;
                if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)
                {
                    _capMoved = true;
                    _capPressed = false;
                    _capDragging = true;
                    N.ReleaseCapture();
                    IntPtr lp = new IntPtr((cur.y << 16) | (cur.x & 0xFFFF));
                    N.SendMessage(_h, 0x00A1, new IntPtr(W.HTCAPTION), lp);
                }
                return;
            }

            if (_collapsed) return;

            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Point pt = new Point(x, y);
            Layout();

            int hot = HOT_NONE;
            if (_rPlus.Contains(pt)) hot = HOT_PLUS;
            else if (_rPin.Contains(pt)) hot = HOT_PIN;
            else if (_rMenu.Contains(pt)) hot = HOT_MENU;
            else if (_rMin.Contains(pt)) hot = HOT_MIN;
            else if (_rClose.Contains(pt)) hot = HOT_CLOSE;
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
            int e = Ui.Px(6);
            bool left = p.X < e, right = p.X >= _w - e, top = p.Y < e, bottom = p.Y >= _hgt - e;
            if (top && left) return 5;
            if (top && right) return 6;
            if (bottom && left) return 7;
            if (bottom && right) return 8;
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
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Point p = new Point(x, y);

            if (_collapsed)
            {
                if (_capInset != 0) { _capAnimating = false; _capInset = 0; ApplyCapsulePos(); }
                _hadDrop = _drop != null;
                if (_drop != null) _drop.CloseNow();
                N.GetCursorPos(out _capDown);
                _capPressed = true;
                _capMoved = false;
                N.SetCapture(_h);
                return;
            }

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
            if (_rClose.Contains(p)) { RequestClose(); return; }
            if (_rCapsule.Contains(p)) { ShowListMenu(p); return; }

            int idx = RowAt(p);
            if (idx >= 0 && idx < _items.Count)
            {
                Rectangle rr = _rows[idx];
                if (CheckRect(rr).Contains(p))
                {
                    _s.Toggle(_items[idx].Id);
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
            if (!_capPressed) return;
            _capPressed = false;
            N.ReleaseCapture();
            if (_capMoved) return;
            if (_hadDrop) { _hadDrop = false; return; }
            N.SetTimer(_h, new IntPtr(TIMER_DROP), 240, IntPtr.Zero);
        }

        private void OnDoubleClick(IntPtr l)
        {
            if (_collapsed)
            {
                N.KillTimer(_h, new IntPtr(TIMER_DROP));
                if (_drop != null) _drop.CloseNow();
                ExpandFromCapsule();
                return;
            }
            int x = (short)(l.ToInt64() & 0xFFFF);
            int y = (short)((l.ToInt64() >> 16) & 0xFFFF);
            Point p = new Point(x, y);
            int idx = RowAt(p);
            if (idx < 0 || idx >= _items.Count) return;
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
            _scroll -= (delta / 120) * Ui.Px(38) * 3;
            ClampScroll();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ClampScroll()
        {
            int content = 0;
            foreach (Rectangle r in _rows) content += r.Height;
            if (content == 0) content = _items.Count * Ui.Px(38);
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
        public void ApplyVisualSettings()
        {
            if (_h == IntPtr.Zero) return;
            if (_collapsed)
            {
                _capAnimating = false;
                _capInset = (_capInset > 0) ? HalfInset() : 0;
                ApplyCapsulePos();
                if (_layered) RenderCapsuleLayered();
                _capIdleAt = Environment.TickCount;
            }
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        public bool IsCollapsed { get { return _collapsed; } }

        public void OpenSettings()
        {
            if (_settings == null) _settings = new SettingsWindow();
            _settings.Open(this, _s);
        }

        private void ToggleCapsule()
        {
            if (_collapsed) ExpandFromCapsule();
            else EnterCapsule(false);
        }

        private void EnterCapsule(bool restore)
        {
            RECT rc;
            N.GetWindowRect(_h, out rc);

            if (!_collapsed)
            {
                _s.S.WinWidth = _w / Ui.Scale;
                _s.S.WinHeight = _hgt / Ui.Scale;
                _s.S.WinLeft = rc.left / Ui.Scale;
                _s.S.WinTop = rc.top / Ui.Scale;
            }

            if (_drop != null) _drop.CloseNow();
            _collapsed = true;
            _capAlpha = 255;
            _capAlphaTarget = 255;
            _capIdleAt = Environment.TickCount;

            Rectangle wa = ScreenRect();
            string side = _s.S.CapsuleSide;
            if (side != "left" && side != "right" && side != "top" && side != "bottom") side = "right";

            int ex = _s.S.CapsuleLeft >= 0 ? (int)(_s.S.CapsuleLeft * Ui.Scale) : -1;
            int ey = _s.S.CapsuleTop >= 0 ? (int)(_s.S.CapsuleTop * Ui.Scale) : -1;
            if (ex < 0 || ey < 0)
            {
                int dL = rc.left - wa.Left;
                int dR = wa.Right - rc.right;
                int dT = rc.top - wa.Top;
                int dB = wa.Bottom - rc.bottom;
                int m = Math.Min(Math.Min(dL, dR), Math.Min(dT, dB));
                if (m == dL) side = "left";
                else if (m == dR) side = "right";
                else if (m == dT) side = "top";
                else side = "bottom";
                _capEdgePos = (side == "top" || side == "bottom") ? rc.left + (rc.right - rc.left) / 2 - Ui.Pxf(34 * CapScale) / 2 : rc.top;
            }
            else
            {
                _capEdgePos = (side == "left" || side == "right") ? ey : ex;
            }

            _capSide = side;
            _capInset = 0;
            _capHiddenByFs = false;

            Rectangle cr = CapsuleRect(0);
            N.SetWindowPos(_h, IntPtr.Zero, cr.X, cr.Y, cr.Width, cr.Height,
                W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            EnterLayeredMode();
            RenderCapsuleLayered();
            N.SetWindowPos(_h, W.HWND_TOPMOST, 0, 0, 0, 0,
                W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);

            _s.S.Collapsed = true;
            SaveCapsuleGeometry();
            if (_edit != IntPtr.Zero) N.ShowWindow(_edit, W.SW_HIDE);
            _s.Save();
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ExpandFromCapsule()
        {
            if (!_collapsed) return;
            _collapsed = false;
            _s.S.Collapsed = false;
            ExitLayeredMode();

            int w = Ui.Px((int)(_s.S.WinWidth <= 0 ? 396 : _s.S.WinWidth));
            int h = Ui.Px((int)(_s.S.WinHeight <= 0 ? 576 : _s.S.WinHeight));
            if (w < Ui.Px(320)) w = Ui.Px(320);
            if (h < Ui.Px(400)) h = Ui.Px(400);
            Rectangle wa = ScreenRect();
            RECT rc;
            N.GetWindowRect(_h, out rc);
            int left = _s.S.WinLeft >= 0 ? (int)(_s.S.WinLeft * Ui.Scale) : (wa.Right - w - Ui.Px(40));
            int top = _s.S.WinTop >= 0 ? (int)(_s.S.WinTop * Ui.Scale) : (wa.Top + Ui.Px(60));
            if (left + w > wa.Right) left = wa.Right - w;
            if (left < wa.Left) left = wa.Left;
            if (top + h > wa.Bottom) top = wa.Bottom - h;
            if (top < wa.Top) top = wa.Top;

            N.SetWindowPos(_h, IntPtr.Zero, left, top, w, h, W.SWP_NOZORDER | W.SWP_NOACTIVATE);
            N.SetWindowPos(_h, _s.S.AlwaysOnTop ? W.HWND_TOPMOST : W.HWND_NOTOPMOST,
                0, 0, 0, 0, W.SWP_NOMOVE | W.SWP_NOSIZE | W.SWP_NOACTIVATE);
            if (_edit != IntPtr.Zero) N.ShowWindow(_edit, W.SW_SHOW);
            _s.Save();
            N.InvalidateRect(_h, IntPtr.Zero, false);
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
        }

        private void ShowFromTray()
        {
            N.RemoveWindowBorder(_h);
            N.ShowWindow(_h, W.SW_SHOW);
            if (_collapsed && _layered) RenderCapsuleLayered();
            N.SetForegroundWindow(_h);
            if (!_collapsed && _edit != IntPtr.Zero) N.ShowWindow(_edit, W.SW_SHOW);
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

            IntPtr menu = N.CreatePopupMenu();
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_EDIT), "编辑…");

            IntPtr subRem = N.CreatePopupMenu();
            DateTime nowRem = DateTime.Now;
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_5M), "5 分钟后");
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_10M), "10 分钟后");
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_15M), "15 分钟后");
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_30M), "30 分钟后");
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_1H), "1 小时后");
            N.AppendMenu(subRem, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_TOMORROW), "明天同一时间 " + nowRem.ToString("HH:mm"));
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_WEEKLY), "每周同一时间 " + WeekName(nowRem) + " " + nowRem.ToString("HH:mm"));
            N.AppendMenu(subRem, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_REM_CUSTOM), "自定义时间…");
            if (!string.IsNullOrEmpty(t.RemindAt))
                N.AppendMenu(subRem, W.MF_STRING, new UIntPtr(CMD_CLEAR_REMIND), "清除提醒");
            N.AppendMenu(menu, W.MF_POPUP, new UIntPtr((ulong)subRem.ToInt64()), "提醒");
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_PIN), t.Pinned ? "取消置顶" : "置顶");

            List<TodoList> others = new List<TodoList>();
            foreach (TodoList l in _s.Lists) if (l.Id != t.ListId) others.Add(l);
            IntPtr sub = N.CreatePopupMenu();
            if (others.Count == 0)
            {
                N.AppendMenu(sub, W.MF_STRING | W.MF_GRAYED, new UIntPtr(0), "没有其他清单");
            }
            else
            {
                for (int i = 0; i < others.Count && i < 20; i++)
                    N.AppendMenu(sub, W.MF_STRING, new UIntPtr((uint)(CMD_MOVE_BASE + i)), others[i].Name);
            }
            N.AppendMenu(menu, 0x0010, new UIntPtr((ulong)sub.ToInt64()), "移动到"); // MF_POPUP
            N.AppendMenu(menu, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_DELETE), "删除");

            POINT scr = new POINT(clientPt.X, clientPt.Y);
            N.ClientToScreen(_h, ref scr);
            N.SetForegroundWindow(_h);
            uint cmd = N.TrackPopupMenu(menu, W.TPM_RETURNCMD | W.TPM_RIGHTBUTTON, scr.x, scr.y, 0, _h, IntPtr.Zero);
            N.DestroyMenu(menu);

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
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ShowListMenu(Point clientPt)
        {
            IntPtr menu = N.CreatePopupMenu();
            for (int i = 0; i < _s.Lists.Count && i < 30; i++)
            {
                uint flags = W.MF_STRING;
                if (_s.Lists[i].Id == _s.CurrentList) flags |= W.MF_CHECKED;
                N.AppendMenu(menu, flags, new UIntPtr((uint)(CMD_LIST_BASE + i)), _s.Lists[i].Name);
            }
            N.AppendMenu(menu, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_NEW_LIST), "新建清单…");
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_RENAME_LIST), "重命名当前清单…");
            uint df = W.MF_STRING;
            if (_s.Lists.Count <= 1) df |= W.MF_GRAYED;
            N.AppendMenu(menu, df, new UIntPtr(CMD_DEL_LIST), "删除当前清单…");

            POINT scr = new POINT(_rCapsule.X, _rCapsule.Bottom);
            N.ClientToScreen(_h, ref scr);
            N.SetForegroundWindow(_h);
            uint cmd = N.TrackPopupMenu(menu, W.TPM_RETURNCMD | W.TPM_RIGHTBUTTON, scr.x, scr.y, 0, _h, IntPtr.Zero);
            N.DestroyMenu(menu);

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
                    int r = N.MessageBox(_h, "删除当前清单？里面的待办也会一起删掉。", "EsayTodo", 0x34);
                    if (r == 6) _s.DeleteList();
                }
            }
            N.InvalidateRect(_h, IntPtr.Zero, false);
        }

        private void ShowMainMenu(Point clientPt)
        {
            IntPtr menu = N.CreatePopupMenu();
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_NEW_TODO), "新建待办");
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_NEW_LIST), "新建清单…");
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_CLEAR_DONE), "清除已完成");
            N.AppendMenu(menu, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_CAPSULE), "收起成胶囊");
            N.AppendMenu(menu, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_SETTINGS), "设置…");
            N.AppendMenu(menu, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_ABOUT), "关于 esayTodo");
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_QUIT), "退出");

            POINT scr = new POINT(clientPt.X, clientPt.Y);
            N.ClientToScreen(_h, ref scr);
            N.SetForegroundWindow(_h);
            uint cmd = N.TrackPopupMenu(menu, W.TPM_RETURNCMD | W.TPM_RIGHTBUTTON, scr.x, scr.y, 0, _h, IntPtr.Zero);
            N.DestroyMenu(menu);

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
            else if (c == CMD_CAPSULE) EnterCapsule(false);
            else if (c == CMD_SETTINGS) OpenSettings();
            else if (c == CMD_ABOUT)
                N.MessageBox(_h, "esayTodo 1.0（纯 Win32 版）\n\n数据：" + _s.FilePath +
                    "\n\nCtrl+N 新建  Ctrl+M 胶囊  Ctrl+H 隐藏", "关于 esayTodo", 0x40);
            else if (c == CMD_QUIT) QuitApp();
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
            IntPtr menu = N.CreatePopupMenu();
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_TRAY_SHOW), "显示 EsayTodo");
            uint tf = W.MF_STRING;
            if (_s.S.AlwaysOnTop) tf |= W.MF_CHECKED;
            N.AppendMenu(menu, tf, new UIntPtr(CMD_TRAY_TOP), "窗口置顶");
            uint af = W.MF_STRING;
            if (AutoStartOn()) af |= W.MF_CHECKED;
            N.AppendMenu(menu, af, new UIntPtr(CMD_TRAY_AUTO), "开机自启");
            N.AppendMenu(menu, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_TRAY_CAPSULE), _collapsed ? "展开纸片" : "收起成胶囊");
            N.AppendMenu(menu, W.MF_SEPARATOR, UIntPtr.Zero, null);
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_TRAY_SETTINGS), "设置…");
            N.AppendMenu(menu, W.MF_STRING, new UIntPtr(CMD_TRAY_QUIT), "退出");

            POINT p;
            N.GetCursorPos(out p);
            N.SetForegroundWindow(_h);
            uint cmd = N.TrackPopupMenu(menu, W.TPM_RETURNCMD | W.TPM_RIGHTBUTTON, p.x, p.y, 0, _h, IntPtr.Zero);
            N.DestroyMenu(menu);

            int c = (int)cmd;
            if (c == 0) return;
            if (c == CMD_TRAY_SHOW) ShowFromTray();
            else if (c == CMD_TRAY_TOP) ToggleTop();
            else if (c == CMD_TRAY_AUTO) SetAutoStart(!AutoStartOn());
            else if (c == CMD_TRAY_CAPSULE) { ShowFromTray(); ToggleCapsule(); }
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
                        T.Check(g, inner, Color.White, 3.2f);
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
