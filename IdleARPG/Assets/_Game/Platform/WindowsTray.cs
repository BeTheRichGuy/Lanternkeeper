using System;
#if UNITY_STANDALONE_WIN
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using AOT;
using UnityEngine;
#endif

namespace Lanternkeeper.Platform
{
    public enum TrayAction { None, Hide, Show }

    /// <summary>The tray rule on its own (tested): minimizing with the setting on hides the window; turning it off brings it back.</summary>
    public static class TrayPolicy
    {
        public static TrayAction Decide(bool enabled, bool minimized, bool inTray)
        {
            if (inTray) return enabled ? TrayAction.None : TrayAction.Show;
            return enabled && minimized ? TrayAction.Hide : TrayAction.None;
        }
    }

    public enum TrayCommand { None, Quit }

#if UNITY_STANDALONE_WIN
    /// <summary>
    /// "최소화하면 트레이로": with the setting on, minimizing (the button or the boss key) hides the window and puts one icon in
    /// the notification area; a click on it shows the window again, a right click offers 열기 and 종료. The icon belongs to a
    /// hidden message-only window on its own thread (the shell needs a window procedure to call); the game's thread only
    /// polls a queue. Nothing is created until the first minimize with the setting on, and never in the editor.
    /// </summary>
    public sealed class WindowsTray : IDisposable
    {
        public static bool Supported => !Application.isEditor;

        enum Cmd { Open = 1, Quit = 2 }

        readonly ConcurrentQueue<Cmd> _queue = new ConcurrentQueue<Cmd>();
        IntPtr _game, _msgWindow;
        Thread _thread;
        bool _inTray, _failed, _startMinimized;
        IntPtr _icon;

        public bool InTray => _inTray;

        public WindowsTray(bool startMinimized) { _startMinimized = startMinimized; }

        /// <summary>Call every frame. Hides or shows the window as the setting and the window say; returns Quit when 종료 was picked.</summary>
        public TrayCommand Poll(bool enabled)
        {
            if (!Supported || _failed) return TrayCommand.None;
            try
            {
                if (_game == IntPtr.Zero || !IsWindow(_game)) _game = FindGameWindow();
                if (_game == IntPtr.Zero) return TrayCommand.None;
                if (_startMinimized) { _startMinimized = false; ShowWindow(_game, SW_MINIMIZE); }
                var action = TrayPolicy.Decide(enabled, IsIconic(_game), _inTray);
                if (action == TrayAction.Hide) Hide();
                else if (action == TrayAction.Show) Show();
                while (_queue.TryDequeue(out var c))
                {
                    if (c == Cmd.Open) Show();
                    else if (c == Cmd.Quit) return TrayCommand.Quit;
                }
            }
            catch (Exception e)
            {
                _failed = true; // never retry a broken tray every frame
                UnityEngine.Debug.LogWarning("[Lanternkeeper] tray unavailable: " + e.Message);
                try { if (_inTray) Show(); } catch { }
            }
            return TrayCommand.None;
        }

        IntPtr FindGameWindow()
        {
            using (var p = Process.GetCurrentProcess())
            {
                p.Refresh();
                var h = p.MainWindowHandle;
                return h != IntPtr.Zero ? h : GetActiveWindow();
            }
        }

        void Hide()
        {
            EnsureThread();
            if (_msgWindow == IntPtr.Zero) throw new InvalidOperationException("tray window not created");
            var d = Data();
            d.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
            d.uCallbackMessage = WM_TRAY;
            d.hIcon = _icon;
            d.szTip = "Emberlast";
            if (!Shell_NotifyIconW(NIM_ADD, ref d)) throw new InvalidOperationException("Shell_NotifyIcon add failed");
            ShowWindow(_game, SW_HIDE);
            _inTray = true;
        }

        void Show()
        {
            ShowWindow(_game, SW_RESTORE);
            SetForegroundWindow(_game);
            RemoveIcon();
            _inTray = false;
        }

        void RemoveIcon()
        {
            if (_msgWindow == IntPtr.Zero) return;
            var d = Data();
            Shell_NotifyIconW(NIM_DELETE, ref d);
        }

        NOTIFYICONDATA Data() => new NOTIFYICONDATA { cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA)), hWnd = _msgWindow, uID = 1 };

        void EnsureThread()
        {
            if (_thread != null) return;
            _icon = ExtractIconW(IntPtr.Zero, ExePath(), 0);
            if ((long)_icon <= 1) _icon = LoadIconW(IntPtr.Zero, (IntPtr)32512); // IDI_APPLICATION
            using (var ready = new ManualResetEvent(false))
            {
                _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = "Lanternkeeper tray" };
                _thread.Start();
                ready.WaitOne(2000);
            }
        }

        static string ExePath() { using (var p = Process.GetCurrentProcess()) return p.MainModule.FileName; }

        static WindowsTray _active; // the window procedure is a static callback: it finds its queue here
        static readonly WndProc _proc = Proc;

        void Run(ManualResetEvent ready)
        {
            _active = this;
            string cls = "LanternkeeperTray";
            var wc = new WNDCLASSEX
            {
                cbSize = Marshal.SizeOf(typeof(WNDCLASSEX)),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc),
                hInstance = GetModuleHandleW(null),
                lpszClassName = cls,
            };
            RegisterClassExW(ref wc);
            _msgWindow = CreateWindowExW(0, cls, "Lanternkeeper tray", 0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
            ready.Set();
            if (_msgWindow == IntPtr.Zero) return;
            while (GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
            }
        }

        [MonoPInvokeCallback(typeof(WndProc))]
        static IntPtr Proc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_TRAY)
            {
                uint ev = (uint)((long)lParam & 0xFFFF);
                if (ev == WM_LBUTTONUP || ev == WM_LBUTTONDBLCLK) _active?._queue.Enqueue(Cmd.Open);
                else if (ev == WM_RBUTTONUP) Menu(hwnd);
                return IntPtr.Zero;
            }
            if (msg == WM_DESTROY) { PostQuitMessage(0); return IntPtr.Zero; }
            return DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        static void Menu(IntPtr hwnd)
        {
            var menu = CreatePopupMenu();
            AppendMenuW(menu, 0, (UIntPtr)(uint)Cmd.Open, "열기");
            AppendMenuW(menu, 0, (UIntPtr)(uint)Cmd.Quit, "종료");
            GetCursorPos(out var pt);
            SetForegroundWindow(hwnd); // without it the menu stays open after a click elsewhere
            int picked = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON, pt.x, pt.y, 0, hwnd, IntPtr.Zero);
            PostMessageW(hwnd, 0, IntPtr.Zero, IntPtr.Zero);
            DestroyMenu(menu);
            if (picked == (int)Cmd.Open || picked == (int)Cmd.Quit) _active?._queue.Enqueue((Cmd)picked);
        }

        public void Dispose()
        {
            try
            {
                if (_inTray) { RemoveIcon(); _inTray = false; }
                if (_msgWindow != IntPtr.Zero) PostMessageW(_msgWindow, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }

        // ---------- Win32 ----------
        const uint WM_TRAY = 0x0400 + 1, WM_LBUTTONUP = 0x0202, WM_LBUTTONDBLCLK = 0x0203, WM_RBUTTONUP = 0x0205, WM_DESTROY = 0x0002, WM_CLOSE = 0x0010;
        const uint NIM_ADD = 0, NIM_DELETE = 2, NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4;
        const int SW_HIDE = 0, SW_MINIMIZE = 6, SW_RESTORE = 9;
        const uint TPM_RIGHTBUTTON = 0x0002, TPM_RETURNCMD = 0x0100;
        static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WNDCLASSEX
        {
            public int cbSize; public uint style; public IntPtr lpfnWndProc; public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }

        [StructLayout(LayoutKind.Sequential)]
        struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public int cbSize; public IntPtr hWnd; public uint uID, uFlags, uCallbackMessage; public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public uint dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public uint dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
        }

        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassExW(ref WNDCLASSEX wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWindowExW(uint exStyle, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessageW(out MSG msg, IntPtr h, uint min, uint max);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG msg);
        [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
        [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenuW(IntPtr menu, uint flags, UIntPtr id, string text);
        [DllImport("user32.dll")] static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr h, IntPtr rect);
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadIconW(IntPtr inst, IntPtr name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ExtractIconW(IntPtr inst, string file, uint index);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATA data);
    }
#endif
}
