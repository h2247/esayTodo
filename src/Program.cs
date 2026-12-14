using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;

namespace EsayTodo
{
    internal static class Log
    {
        private static string _path = "";
        private static bool _ready;

        public static string FilePath { get { return _path; } }

        public static void Init()
        {
            try
            {
                string dir = Store.DataDir;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                _path = Path.Combine(dir, "esayTodo.log");
                File.WriteAllText(_path, "", new UTF8Encoding(false));
                _ready = true;
            }
            catch { _ready = false; }
        }

        public static void Write(string msg)
        {
            if (!_ready) return;
            try
            {
                File.AppendAllText(_path,
                    "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + "\r\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }
    }

    internal static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        private static void Main()
        {
            Log.Init();
            Log.Write("===== esayTodo 1.0 (纯 Win32) 启动 =====");
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(OnUnhandled);
            MigrateOldData();

            try
            {
                try { N.SetProcessDPIAware(); }
                catch (Exception ex) { Log.Write("DPI 感知失败: " + ex.Message); }

                float scale = 1f;
                try
                {
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    {
                        scale = g.DpiX / 96f;
                    }
                }
                catch { scale = 1f; }
                if (scale < 0.8f || scale > 4f) scale = 1f;
                Ui.Scale = scale;
                T.Init(scale);
                Log.Write("DPI scale = " + scale.ToString("0.00"));

                SelfTestText();

                bool isNew;
                _mutex = new Mutex(true, "Local\\EsayTodoWin32_Single_v1", out isNew);
                if (!isNew)
                {
                    Log.Write("已有实例在运行，激活旧窗口");
                    IntPtr old = N.FindWindow("EsayTodoMain", null);
                    if (old != IntPtr.Zero)
                    {
                        // 让已有实例自己把面板显示出来（直接 ShowWindow 会让它的内部状态对不上）
                        N.SendMessage(old, 0x0400 + 11, IntPtr.Zero, IntPtr.Zero);
                        N.SetForegroundWindow(old);
                    }
                    return;
                }

                string dataPath = Path.Combine(Store.DataDir, "data.json");
                Log.Write("数据文件: " + dataPath);
                Store store = new Store(dataPath);
                T.ApplyTheme(store.S.Theme);
                T.CharSpace = store.S.CharSpace * (float)Ui.Scale;
                if (store.S.FontScale > 0.01 && Math.Abs(store.S.FontScale - 1.0) > 0.01)
                    T.Init(scale * (float)store.S.FontScale);
                Log.Write("读取完成：清单 " + store.Lists.Count + " 个，待办 " + store.Todos.Count + " 条");

                MainWindow win = new MainWindow(store);
                if (!win.CreateMain())
                {
                    Log.Write("主窗口创建失败，退出");
                    return;
                }

                // 常驻贴边的小胶囊，和面板是两个独立窗口
                CapsuleWindow cap = new CapsuleWindow();
                win.AttachCapsule(cap);
                if (!cap.Create(store, win)) Log.Write("胶囊窗口创建失败");

                MSG msg;
                int r;
                while ((r = N.GetMessage(out msg, IntPtr.Zero, 0, 0)) > 0)
                {
                    N.TranslateMessage(ref msg);
                    N.DispatchMessage(ref msg);
                }
                Log.Write("消息循环结束 code=" + r);
            }
            catch (Exception ex)
            {
                Log.Write("致命异常: " + ex.ToString());
                try
                {
                    N.MessageBox(IntPtr.Zero,
                        "esayTodo 启动失败：\n" + ex.Message + "\n\n详细日志：" + Log.FilePath,
                        "EsayTodo", 0x10);
                }
                catch { }
            }
            finally
            {
                if (_mutex != null)
                {
                    try { _mutex.ReleaseMutex(); }
                    catch { }
                }
            }
            GC.KeepAlive(_mutex);
        }

        // 老版本叫 PaperTo，第一次跑新名字时把数据搬过来
        private static void MigrateOldData()
        {
            try
            {
                string nd = Path.Combine(Store.DataDir, "data.json");
                if (File.Exists(nd)) return;
                string od = Path.Combine(Store.LegacyDir, "data.json");
                if (!File.Exists(od)) return;
                if (!Directory.Exists(Store.DataDir)) Directory.CreateDirectory(Store.DataDir);
                File.Copy(od, nd, false);
                Log.Write("已从旧目录迁移数据: " + od);
            }
            catch (Exception ex)
            {
                Log.Write("旧数据迁移失败: " + ex.Message);
            }
        }

        // 自检：确认编辑框能正确存取中文（结果写日志）
        private static void SelfTestText()
        {
            try
            {
                IntPtr h = N.CreateWindowEx(0, "EDIT", "", W.WS_POPUP, 0, 0, 10, 10,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                if (h == IntPtr.Zero)
                {
                    Log.Write("自检: 创建 EDIT 失败 err=" + Marshal.GetLastWin32Error());
                    return;
                }
                N.SetWindowText(h, "中文测试");
                StringBuilder sb = new StringBuilder(64);
                N.GetWindowText(h, sb, 64);
                string back = sb.ToString();
                Log.Write("自检 EDIT: unicode=" + N.IsWindowUnicode(h) + " 写[中文测试] 读[" + back + "] 长度=" + back.Length);
                N.DestroyWindow(h);
            }
            catch (Exception ex)
            {
                Log.Write("自检失败: " + ex.Message);
            }
        }

        private static void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
        {
            Exception ex = e.ExceptionObject as Exception;
            Log.Write("未处理异常: " + (ex == null ? "unknown" : ex.ToString()));
        }
    }
}
