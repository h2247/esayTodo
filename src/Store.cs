using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace EsayTodo
{
    internal class TodoList
    {
        public string Id = "";
        public string Name = "";
    }

    internal class TodoItem
    {
        public string Id = "";
        public string ListId = "";
        public string Text = "";
        public bool Done = false;
        public bool Pinned = false;
        public string RemindAt = "";
        public bool Reminded = false;
        public bool Weekly = false;
        public string CreatedAt = "";
    }

    internal class Settings
    {
        public bool AlwaysOnTop = true;
        public bool AutoStart = false;
        public bool CloseToTray = true;
        public bool Collapsed = false;
        public string CapsuleSide = "left";
        public double CapsuleTop = 120;
        public double CapsuleLeft = -1;
        public double WinWidth = 396;
        public double WinHeight = 576;
        public double WinLeft = -1;
        public double WinTop = -1;
        // 视觉
        public double CapsuleScale = 1.0;      // 胶囊大小 0.75 ~ 1.60
        public int CapsuleIdleAlpha = 55;      // 缩回后的不透明度 25 ~ 100
        public int CapsuleSmooth = 2;          // 边缘平滑 1 标准 / 2 平滑 / 3 极致
        // 行为
        public bool CapsuleHideFullScreen = true; // 全屏程序时隐藏胶囊
        public bool StartWithPanel = true;        // 启动时展开面板
        public bool HideDone = false;             // 完成项自动隐藏
        public bool TrayClickShowsPanel = true;   // 托盘左键单击显示面板
        public double FontScale = 1.0;            // 字体大小 0.85 ~ 1.20
        public double RowScale = 1.0;             // 行距 0.9 紧凑 / 1.0 标准 / 1.15 宽松
        public int RingSeconds = 3;               // 提醒响铃间隔秒
        public bool MuteAlarm = false;            // 提醒静音
        public string Theme = "lin";              // lin 林 / paper 暖纸 / mo 墨
        public int CharSpace = 0;                 // 字间距 0 标准 / 1 适中 / 2 宽松
    }

    internal class Store
    {
        public const string Fmt = "yyyy-MM-dd HH:mm";

        public List<TodoList> Lists = new List<TodoList>();
        public List<TodoItem> Todos = new List<TodoItem>();
        public Settings S = new Settings();
        public string CurrentList = "";
        public string FilePath = "";

        public static string DataDir
        {
            get
            {
                string b = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(b, "EsayTodo");
            }
        }

        // 旧版本（PaperTo）的目录，仅用于首次启动时迁移数据
        public static string LegacyDir
        {
            get
            {
                string b = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(b, "PaperTo");
            }
        }

        public static string NewId()
        {
            return Guid.NewGuid().ToString("N").Substring(0, 12);
        }

        public static string NowStr()
        {
            return DateTime.Now.ToString(Fmt, CultureInfo.InvariantCulture);
        }

        public static bool ParseTime(string s, out DateTime dt)
        {
            return DateTime.TryParseExact(s, Fmt, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
        }

        public Store(string path)
        {
            FilePath = path;
            Load();
        }

        public void Load()
        {
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (dir != null && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            }
            catch { }

            if (!File.Exists(FilePath))
            {
                Seed();
                Save();
                return;
            }

            try
            {
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                object obj = Json.Parse(json);
                Dictionary<string, object> root = obj as Dictionary<string, object>;
                if (root == null)
                {
                    Seed();
                    Save();
                    return;
                }
                FromJson(root);
            }
            catch (Exception ex)
            {
                Log.Write("读取数据失败: " + ex.Message);
                try { File.Copy(FilePath, FilePath + ".corrupt", true); } catch { }
                Seed();
                Save();
            }
        }

        private void FromJson(Dictionary<string, object> root)
        {
            Lists.Clear();
            Todos.Clear();
            S = new Settings();

            object listsObj;
            if (root.TryGetValue("lists", out listsObj) && listsObj != null)
            {
                object[] arr = listsObj as object[];
                if (arr != null)
                {
                    foreach (object o in arr)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        string name = Str(d, "name");
                        if (name.Trim().Length == 0) continue;
                        TodoList l = new TodoList();
                        l.Id = Str(d, "id");
                        if (l.Id.Length == 0) l.Id = NewId();
                        l.Name = name;
                        Lists.Add(l);
                    }
                }
            }
            if (Lists.Count == 0)
            {
                TodoList l = new TodoList();
                l.Id = NewId();
                l.Name = "今天";
                Lists.Add(l);
            }

            object todosObj;
            if (root.TryGetValue("todos", out todosObj) && todosObj != null)
            {
                object[] arr = todosObj as object[];
                if (arr != null)
                {
                    foreach (object o in arr)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        string text = Str(d, "text");
                        if (text.Trim().Length == 0) continue;
                        TodoItem t = new TodoItem();
                        t.Id = Str(d, "id");
                        if (t.Id.Length == 0) t.Id = NewId();
                        t.ListId = Str(d, "listId");
                        if (FindList(t.ListId) == null) t.ListId = Lists[0].Id;
                        t.Text = text;
                        t.Done = Bl(d, "done");
                        t.Pinned = Bl(d, "pinned");
                        t.RemindAt = Str(d, "remindAt");
                        t.Reminded = Bl(d, "reminded");
                        t.Weekly = Bl(d, "weekly");
                        t.CreatedAt = Str(d, "createdAt");
                        Todos.Add(t);
                    }
                }
            }

            string cur = Str(root, "currentList");
            if (FindList(cur) == null) cur = Lists[0].Id;
            CurrentList = cur;

            object so;
            if (root.TryGetValue("settings", out so) && so != null)
            {
                Dictionary<string, object> d = so as Dictionary<string, object>;
                if (d != null)
                {
                    S.AlwaysOnTop = Bl(d, "alwaysOnTop", true);
                    S.AutoStart = Bl(d, "autostart", false);
                    S.CloseToTray = Bl(d, "closeToTray", true);
                    S.Collapsed = Bl(d, "collapsed", false);
                    string side = Str(d, "capsuleSide");
                    if (side == "left" || side == "right") S.CapsuleSide = side;
                    S.CapsuleTop = Dbl(d, "capsuleTop", 120);
                    S.CapsuleLeft = Dbl(d, "capsuleLeft", -1);
                    S.WinWidth = Dbl(d, "winWidth", 396);
                    S.WinHeight = Dbl(d, "winHeight", 576);
                    S.WinLeft = Dbl(d, "winLeft", -1);
                    S.WinTop = Dbl(d, "winTop", -1);
                    S.CapsuleScale = Clamp(Dbl(d, "capsuleScale", 1.0), 0.75, 1.60);
                    S.CapsuleIdleAlpha = ClampI((int)Dbl(d, "capsuleIdleAlpha", 55), 25, 100);
                    S.CapsuleSmooth = ClampI((int)Dbl(d, "capsuleSmooth", 2), 1, 3);
                    S.StartWithPanel = Bl(d, "startWithPanel", true);
                    S.HideDone = Bl(d, "hideDone", false);
                    S.TrayClickShowsPanel = Bl(d, "trayClickShowsPanel", true);
                    S.FontScale = Clamp(Dbl(d, "fontScale", 1.0), 0.85, 1.20);
                    S.RowScale = Clamp(Dbl(d, "rowScale", 1.0), 0.9, 1.15);
                    S.RingSeconds = ClampI((int)Dbl(d, "ringSeconds", 3), 1, 10);
                    S.MuteAlarm = Bl(d, "muteAlarm", false);
                    S.CharSpace = ClampI((int)Dbl(d, "charSpace", 0), 0, 2);
                    S.Theme = Str(d, "theme");
                    if (S.Theme != "lin" && S.Theme != "paper" && S.Theme != "mo") S.Theme = "lin";
                    S.CapsuleHideFullScreen = Bl(d, "capsuleHideFullScreen", true);
                }
            }
        }

        public void Save()
        {
            try
            {
                Dictionary<string, object> root = new Dictionary<string, object>();
                root["version"] = 1;
                root["currentList"] = CurrentList;

                List<object> lists = new List<object>();
                foreach (TodoList l in Lists)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["id"] = l.Id;
                    d["name"] = l.Name;
                    lists.Add(d);
                }
                root["lists"] = lists;

                List<object> todos = new List<object>();
                foreach (TodoItem t in Todos)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["id"] = t.Id;
                    d["listId"] = t.ListId;
                    d["text"] = t.Text;
                    d["done"] = t.Done;
                    d["pinned"] = t.Pinned;
                    d["remindAt"] = t.RemindAt == null ? "" : t.RemindAt;
                    d["reminded"] = t.Reminded;
                    d["weekly"] = t.Weekly;
                    d["createdAt"] = t.CreatedAt;
                    todos.Add(d);
                }
                root["todos"] = todos;

                Dictionary<string, object> s = new Dictionary<string, object>();
                s["alwaysOnTop"] = S.AlwaysOnTop;
                s["autostart"] = S.AutoStart;
                s["closeToTray"] = S.CloseToTray;
                s["collapsed"] = S.Collapsed;
                s["capsuleSide"] = S.CapsuleSide;
                s["capsuleTop"] = S.CapsuleTop;
                s["capsuleLeft"] = S.CapsuleLeft;
                s["winWidth"] = S.WinWidth;
                s["winHeight"] = S.WinHeight;
                s["winLeft"] = S.WinLeft;
                s["winTop"] = S.WinTop;
                s["capsuleScale"] = S.CapsuleScale;
                s["capsuleIdleAlpha"] = S.CapsuleIdleAlpha;
                s["capsuleSmooth"] = S.CapsuleSmooth;
                s["startWithPanel"] = S.StartWithPanel;
                s["hideDone"] = S.HideDone;
                s["trayClickShowsPanel"] = S.TrayClickShowsPanel;
                s["fontScale"] = S.FontScale;
                s["rowScale"] = S.RowScale;
                s["ringSeconds"] = S.RingSeconds;
                s["muteAlarm"] = S.MuteAlarm;
                s["theme"] = S.Theme;
                s["charSpace"] = S.CharSpace;
                s["capsuleHideFullScreen"] = S.CapsuleHideFullScreen;
                root["settings"] = s;

                string dir = Path.GetDirectoryName(FilePath);
                if (dir != null && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, Json.Write(root), new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    try { File.Delete(FilePath); } catch { }
                }
                File.Move(tmp, FilePath);
            }
            catch (Exception ex)
            {
                Log.Write("保存失败: " + ex.Message);
            }
        }

        private void Seed()
        {
            Lists.Clear();
            Todos.Clear();
            TodoList a = new TodoList(); a.Id = NewId(); a.Name = "今天";
            TodoList b = new TodoList(); b.Id = NewId(); b.Name = "工作";
            TodoList c = new TodoList(); c.Id = NewId(); c.Name = "生活";
            Lists.Add(a); Lists.Add(b); Lists.Add(c);
            CurrentList = a.Id;

            Todos.Add(MakeTodo(a.Id, "每周日派仙友", true));
            Todos.Add(MakeTodo(a.Id, "把 EsayTodo 跑起来，试试勾掉一条", false));
            Todos.Add(MakeTodo(a.Id, "整理桌面上的便签文件", false));
            Todos.Add(MakeTodo(b.Id, "写本周的周报", false));
            Todos.Add(MakeTodo(b.Id, "回复客户的邮件", false));
            Todos.Add(MakeTodo(c.Id, "买猫粮", false));
        }

        private TodoItem MakeTodo(string listId, string text, bool done)
        {
            TodoItem t = new TodoItem();
            t.Id = NewId();
            t.ListId = listId;
            t.Text = text;
            t.Done = done;
            t.CreatedAt = NowStr();
            return t;
        }

        public TodoList FindList(string id)
        {
            foreach (TodoList l in Lists) if (l.Id == id) return l;
            return null;
        }

        public TodoList CurList
        {
            get
            {
                TodoList l = FindList(CurrentList);
                if (l == null && Lists.Count > 0) l = Lists[0];
                return l;
            }
        }

        public TodoItem FindTodo(string id)
        {
            foreach (TodoItem t in Todos) if (t.Id == id) return t;
            return null;
        }

        public List<TodoItem> Visible()
        {
            List<TodoItem> r = new List<TodoItem>();
            foreach (TodoItem t in Todos)
            {
                if (t.ListId != CurrentList) continue;
                if (S.HideDone && t.Done) continue;
                r.Add(t);
            }
            r.Sort(delegate(TodoItem x, TodoItem y)
            {
                int px = x.Pinned ? 0 : 1;
                int py = y.Pinned ? 0 : 1;
                if (px != py) return px - py;
                int dx = x.Done ? 1 : 0;
                int dy = y.Done ? 1 : 0;
                if (dx != dy) return dx - dy;
                return Todos.IndexOf(x) - Todos.IndexOf(y);
            });
            return r;
        }

        public int DoneCount()
        {
            int n = 0;
            foreach (TodoItem t in Todos) if (t.ListId == CurrentList && t.Done) n++;
            return n;
        }

        public int TotalCount()
        {
            int n = 0;
            foreach (TodoItem t in Todos) if (t.ListId == CurrentList) n++;
            return n;
        }

        public int UndoneCount()
        {
            int n = 0;
            foreach (TodoItem t in Todos) if (t.ListId == CurrentList && !t.Done) n++;
            return n;
        }

        public void Add(string text)
        {
            if (text == null) return;
            text = text.Trim();
            if (text.Length == 0) return;
            Todos.Add(MakeTodo(CurrentList, text, false));
            Save();
        }

        public void Toggle(string id)
        {
            TodoItem t = FindTodo(id);
            if (t == null) return;
            t.Done = !t.Done;
            Save();
        }

        public void Remove(string id)
        {
            for (int i = Todos.Count - 1; i >= 0; i--)
            {
                if (Todos[i].Id == id) { Todos.RemoveAt(i); break; }
            }
            Save();
        }

        public void ClearDone()
        {
            for (int i = Todos.Count - 1; i >= 0; i--)
            {
                if (Todos[i].ListId == CurrentList && Todos[i].Done) Todos.RemoveAt(i);
            }
            Save();
        }

        public void Move(string id, string listId)
        {
            TodoItem t = FindTodo(id);
            if (t == null) return;
            t.ListId = listId;
            Save();
        }

        public void SetRemind(string id, string when)
        {
            SetRemind(id, when, false);
        }

        public void SetRemind(string id, string when, bool weekly)
        {
            TodoItem t = FindTodo(id);
            if (t == null) return;
            t.RemindAt = when == null ? "" : when;
            t.Weekly = weekly && !string.IsNullOrEmpty(t.RemindAt);
            t.Reminded = false;
            Save();
        }

        // 每周提醒响过之后，把时间推到下一个周期（跳过已过去的周）
        public void AdvanceWeekly(TodoItem t, DateTime now)
        {
            if (t == null) return;
            DateTime when;
            if (!ParseTime(t.RemindAt, out when)) return;
            DateTime next = when.AddDays(7);
            int guard = 0;
            while (next <= now && guard++ < 600) next = next.AddDays(7);
            t.RemindAt = next.ToString(Fmt, CultureInfo.InvariantCulture);
            t.Reminded = false;
        }

        public void AddList(string name)
        {
            if (name == null) return;
            name = name.Trim();
            if (name.Length == 0) return;
            TodoList l = new TodoList();
            l.Id = NewId();
            l.Name = name;
            Lists.Add(l);
            CurrentList = l.Id;
            Save();
        }

        public void RenameList(string name)
        {
            TodoList l = CurList;
            if (l == null || name == null) return;
            name = name.Trim();
            if (name.Length == 0) return;
            l.Name = name;
            Save();
        }

        public void DeleteList()
        {
            if (Lists.Count <= 1) return;
            string id = CurrentList;
            for (int i = Todos.Count - 1; i >= 0; i--) if (Todos[i].ListId == id) Todos.RemoveAt(i);
            for (int i = Lists.Count - 1; i >= 0; i--) if (Lists[i].Id == id) Lists.RemoveAt(i);
            CurrentList = Lists[0].Id;
            Save();
        }

        public void Switch(string id)
        {
            if (FindList(id) == null) return;
            CurrentList = id;
            Save();
        }

        public List<TodoItem> Due(DateTime now)
        {
            List<TodoItem> r = new List<TodoItem>();
            foreach (TodoItem t in Todos)
            {
                if (t.Done && !t.Weekly) continue;
                if (t.Reminded) continue;
                if (string.IsNullOrEmpty(t.RemindAt)) continue;
                DateTime when;
                if (ParseTime(t.RemindAt, out when) && when <= now) r.Add(t);
            }
            return r;
        }

        private static string Str(Dictionary<string, object> d, string key)
        {
            object o;
            if (!d.TryGetValue(key, out o) || o == null) return "";
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }

        private static double Clamp(double v, double lo, double hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private static int ClampI(int v, int lo, int hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private static bool Bl(Dictionary<string, object> d, string key)
        {
            return Bl(d, key, false);
        }

        private static bool Bl(Dictionary<string, object> d, string key, bool def)
        {
            object o;
            if (!d.TryGetValue(key, out o) || o == null) return def;
            if (o is bool) return (bool)o;
            try { return Convert.ToBoolean(o, CultureInfo.InvariantCulture); }
            catch { return def; }
        }

        private static double Dbl(Dictionary<string, object> d, string key, double def)
        {
            object o;
            if (!d.TryGetValue(key, out o) || o == null) return def;
            try { return Convert.ToDouble(o, CultureInfo.InvariantCulture); }
            catch { return def; }
        }
    }
}
