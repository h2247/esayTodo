using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace EsayTodo
{
    internal delegate IntPtr WndProcDel(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    // 注意：lpszName / lpszClass 必须是 IntPtr。
    // 用 string 的话，结构体没声明 CharSet 时会按 ANSI 解析 —— 窗口标题是中文时，
    // Marshal.PtrToStructure 会偶发抛"多字节代码页无法映射"异常，导致窗口没注册进 Map，
    // 结果就是窗口出来了却不绘制、点它只有系统提示音。
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct CREATESTRUCT
    {
        public IntPtr lpCreateParams;
        public IntPtr hInstance;
        public IntPtr hMenu;
        public IntPtr hwndParent;
        public int cy;
        public int cx;
        public int y;
        public int x;
        public int style;
        public IntPtr lpszName;
        public IntPtr lpszClass;
        public int dwExStyle;
    }

    internal static class Ui
    {
        public static float Scale = 1f;
        public static int Px(int v) { return (int)Math.Round(v * Scale); }
        public static int Pxf(float v) { return (int)Math.Round(v * Scale); }
    }

    internal class WinBase
    {
        protected IntPtr _h = IntPtr.Zero;
        protected int _w = 0;
        protected int _hgt = 0;
        protected IntPtr _memDC = IntPtr.Zero;
        protected IntPtr _memBmp = IntPtr.Zero;
        protected IntPtr _oldBmp = IntPtr.Zero;
        protected int _bufW = 0, _bufH = 0;

        protected static Dictionary<IntPtr, WinBase> Map = new Dictionary<IntPtr, WinBase>();
        protected static HashSet<string> Classes = new HashSet<string>();
        protected static WndProcDel Proc = new WndProcDel(StaticProc);

        public IntPtr Handle { get { return _h; } }
        public int ClientWidth { get { return _w; } }
        public int ClientHeight { get { return _hgt; } }

        public static IntPtr StaticProc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            WinBase inst;
            if (!Map.TryGetValue(h, out inst))
            {
                if (m == 0x0081) // WM_NCCREATE
                {
                    try
                    {
                        CREATESTRUCT cs = (CREATESTRUCT)Marshal.PtrToStructure(l, typeof(CREATESTRUCT));
                        if (cs.lpCreateParams != IntPtr.Zero)
                        {
                            GCHandle gh = GCHandle.FromIntPtr(cs.lpCreateParams);
                            inst = gh.Target as WinBase;
                            gh.Free();
                            if (inst != null)
                            {
                                inst._h = h;
                                Map[h] = inst;
                                return inst.WndProc(h, m, w, l);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Write("WM_NCCREATE 异常: " + ex.Message);
                    }
                }
                return N.DefWindowProc(h, m, w, l);
            }
            return inst.WndProc(h, m, w, l);
        }

        // 子类可覆写为 true，给窗口加一层系统的柔和投影
        protected virtual bool DropShadow { get { return false; } }

        protected bool EnsureClass(string cls)
        {
            if (Classes.Contains(cls)) return true;
            WNDCLASSEX wc = new WNDCLASSEX();
            wc.cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX));
            wc.style = (uint)(W.CS_DBLCLKS | (DropShadow ? W.CS_DROPSHADOW : 0));
            wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc);
            wc.hInstance = N.GetModuleHandle(null);
            wc.hCursor = N.LoadCursor(IntPtr.Zero, new IntPtr(32512));
            wc.hbrBackground = IntPtr.Zero;
            wc.lpszClassName = cls;
            ushort a = N.RegisterClassEx(ref wc);
            if (a == 0)
            {
                Log.Write("注册窗口类失败: " + cls + " err=" + Marshal.GetLastWin32Error());
            }
            Classes.Add(cls);
            return true;
        }

        public bool Create(string cls, string title, int x, int y, int w, int h, int style, int exStyle)
        {
            EnsureClass(cls);
            GCHandle gh = GCHandle.Alloc(this);
            _h = N.CreateWindowEx(exStyle, cls, title, style, x, y, w, h, IntPtr.Zero, IntPtr.Zero,
                N.GetModuleHandle(null), GCHandle.ToIntPtr(gh));
            if (_h == IntPtr.Zero)
            {
                gh.Free();
                Log.Write("创建窗口失败 err=" + Marshal.GetLastWin32Error());
                return false;
            }
            _w = w;
            _hgt = h;
            N.RemoveWindowBorder(_h);
            return true;
        }

        protected virtual IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (m == W.WM_NCDESTROY)
            {
                Map.Remove(h);
                return N.DefWindowProc(h, m, w, l);
            }
            return N.DefWindowProc(h, m, w, l);
        }

        protected void ApplyRegion(int radius)
        {
            ApplyRegion(radius, true);
        }

        protected void ApplyRegion(int radius, bool redraw)
        {
            if (_h == IntPtr.Zero) return;
            int d = radius * 2;
            IntPtr rgn = N.CreateRoundRectRgn(0, 0, _w + 1, _hgt + 1, d, d);
            N.SetWindowRgn(_h, rgn, redraw);
        }

        protected void EnsureBuffer()
        {
            if (_w <= 0 || _hgt <= 0) return;
            // 尺寸变了必须重建，否则 BitBlt 出去的是上一尺寸的内容，拖动时会闪
            if (_memDC != IntPtr.Zero && _memBmp != IntPtr.Zero && _bufW == _w && _bufH == _hgt) return;
            ReleaseBuffer();

            IntPtr screen = N.GetDC(IntPtr.Zero);
            try
            {
                if (_memDC == IntPtr.Zero) _memDC = N.CreateCompatibleDC(screen);
                _memBmp = N.CreateCompatibleBitmap(screen, _w, _hgt);
                _oldBmp = N.SelectObject(_memDC, _memBmp);
                _bufW = _w; _bufH = _hgt;
            }
            finally
            {
                N.ReleaseDC(IntPtr.Zero, screen);
            }
        }

        protected void ReleaseBuffer()
        {
            if (_memBmp != IntPtr.Zero)
            {
                N.SelectObject(_memDC, _oldBmp);
                N.DeleteObject(_memBmp);
                _memBmp = IntPtr.Zero;
            }
            _bufW = 0; _bufH = 0;
        }

        protected virtual void Paint(Graphics g, int w, int h) { }

        protected void DoPaint(IntPtr hdc)
        {
            EnsureBuffer();
            if (_memDC == IntPtr.Zero) return;
            using (Graphics g = Graphics.FromHdc(_memDC))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.PixelOffsetMode = PixelOffsetMode.None;
                Paint(g, _w, _hgt);
            }
            N.BitBlt(hdc, 0, 0, _w, _hgt, _memDC, 0, 0, W.SRCCOPY);
        }
    }
}
