using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Prism
{
    internal sealed class AppWindow
    {
        public IntPtr Handle;
        public string Title, AppName, ProcessName;
        public bool Minimized;
        public int ProcessId;
        public IntPtr Monitor;
        internal string ImagePath;
    }

    internal static class WindowSource
    {
        const int GwlStyle = -16, GwlExStyle = -20;
        const int Child = 0x40000000, Tool = 0x80, NoActivate = 0x08000000, App = 0x40000;
        const uint GwOwner = 4, DwmCloaked = 14, MonitorNearest = 2;
        static readonly int OwnPid = GetCurrentProcessId();
        static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
            "MultitaskingViewFrame", "TaskSwitcherWnd", "XamlExplorerHostIslandWindow", "SysShadow",
            "Windows.UI.Composition.DesktopWindowContentBridge", "Windows.UI.Core.CoreWindow.InputSite.WindowClass",
            "tooltips_class32", "#32768", "IME", "MSCTFIME UI", "Tao Thread Event Target", "LucentSentinelWindow"
        };
        static readonly Dictionary<string,string> Labels = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            {"explorer","File Explorer"}, {"chrome","Google Chrome"}, {"msedge","Microsoft Edge"},
            {"firefox","Firefox"}, {"Taskmgr","Task Manager"}, {"Code","Visual Studio Code"},
            {"WindowsTerminal","Terminal"}, {"powershell","Windows PowerShell"}, {"pwsh","PowerShell"},
            {"cmd","Command Prompt"}, {"SystemSettings","Settings"}, {"steamwebhelper","Steam"},
            {"RobloxStudioBeta","Roblox Studio"}, {"RobloxPlayerBeta","Roblox"}, {"blender","Blender"},
            {"T3 Code (Beta)","T3 Code"}, {"notepad","Notepad"}, {"msedgewebview2","WebView"},
            {"oneclient_app","OneClient"}, {"javaw","Java"}, {"devenv","Visual Studio"}, {"obs64","OBS Studio"}
        };

        static bool IsOverlay(string process, string title)
        {
            if (process.Equals("SakuraLock",StringComparison.OrdinalIgnoreCase)) return true;
            if (!process.Equals("lucent",StringComparison.OrdinalIgnoreCase) &&
                !process.Equals("FluxIsland",StringComparison.OrdinalIgnoreCase) &&
                !process.Equals("Flux-Island",StringComparison.OrdinalIgnoreCase) &&
                !process.Equals("Flux Island",StringComparison.OrdinalIgnoreCase)) return false;

            // Some dock popups temporarily lose WS_EX_TOOLWINDOW during expansion.
            return title.IndexOf("Settings",StringComparison.OrdinalIgnoreCase) < 0 &&
                   title.IndexOf("Preferences",StringComparison.OrdinalIgnoreCase) < 0;
        }

        static int Pid(IntPtr h)
        {
            int pid;
            GetWindowThreadProcessId(h, out pid);
            return pid;
        }

        static bool Visible(IntPtr h)
        {
            int cloaked;
            return IsWindowVisible(h) &&
                (DwmGetWindowAttribute(h, DwmCloaked, out cloaked, 4) != 0 || cloaked == 0);
        }

        static string ImagePath(int pid, Dictionary<int,string> paths)
        {
            string path;
            if (paths.TryGetValue(pid, out path)) return path;
            path = "";
            IntPtr process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (process != IntPtr.Zero)
            {
                try
                {
                    int count = 1024;
                    var buffer = new StringBuilder(count);
                    if (QueryFullProcessImageName(process, 0, buffer, ref count)) path = buffer.ToString();
                }
                finally { CloseHandle(process); }
            }
            paths[pid] = path;
            return path;
        }

        // EnumWindows returns desktop z-order. Read cached captions only: synchronous
        // WM_GETTEXT, icon queries and filesystem metadata do not belong on this path.
        internal static List<AppWindow> Snapshot()
        {
            var windows = new List<AppWindow>(24);
            var paths = new Dictionary<int,string>();
            var caption = new StringBuilder(1024);
            var name = new StringBuilder(256);
            IntPtr shell = GetShellWindow();
            EnumWindows(delegate(IntPtr h, IntPtr data)
            {
                if (h == shell || !IsWindowVisible(h)) return true;
                int ex = GetWindowLong(h, GwlExStyle);
                if ((ex & (NoActivate | Tool)) != 0 || (GetWindowLong(h,GwlStyle) & Child) != 0) return true;
                int pid = Pid(h);
                if (pid == 0 || pid == OwnPid || !Visible(h)) return true;
                if ((ex & App) == 0)
                {
                    IntPtr owner = GetWindow(h, GwOwner);
                    if (owner != IntPtr.Zero && Visible(owner) &&
                        (GetWindowLong(owner,GwlExStyle) & (NoActivate | Tool)) == 0) return true;
                }
                if (GetClassName(h,name,name.Capacity) == 0) return true;
                string cls = name.ToString();
                if (ShellClasses.Contains(cls)) return true;
                bool minimized = IsIconic(h);
                Rect rect;
                if (!minimized && (!GetWindowRect(h,out rect) || rect.Right <= rect.Left || rect.Bottom <= rect.Top)) return true;
                int length = GetWindowText(h,caption,caption.Capacity);
                string title = length > 0 ? caption.ToString().Trim() : "";
                if (title.Length == 0 && (ex & App) == 0) return true;

                // The ApplicationFrameWindow owns activation. Its CoreWindow child
                // often belongs to the actual packaged app and identifies its icon.
                int appPid = pid;
                if (cls == "ApplicationFrameWindow")
                {
                    IntPtr child = FindWindowEx(h,IntPtr.Zero,"Windows.UI.Core.CoreWindow",null);
                    int childPid = child == IntPtr.Zero ? 0 : Pid(child);
                    if (childPid != 0) appPid = childPid;
                }
                string path = ImagePath(appPid, paths);
                string process = Path.GetFileNameWithoutExtension(path);
                if (IsOverlay(process,title)) return true;
                string label;
                if (process.Equals("chrome",StringComparison.OrdinalIgnoreCase) &&
                    path.IndexOf(@"\Helium\",StringComparison.OrdinalIgnoreCase)>=0)
                    label="Helium";
                else if (!Labels.TryGetValue(process,out label))
                {
                    if (process.Length == 0 || process.Equals("ApplicationFrameHost",StringComparison.OrdinalIgnoreCase))
                        label = title.Length == 0 ? "Windows" : title;
                    else label = char.ToUpperInvariant(process[0]) + process.Substring(1);
                }
                windows.Add(new AppWindow
                {
                    Handle=h, Title=title.Length == 0 ? label : title, AppName=label, ProcessName=process,
                    ProcessId=pid, Monitor=MonitorFromWindow(h,MonitorNearest), Minimized=minimized, ImagePath=path
                });
                return true;
            },IntPtr.Zero);
            return windows;
        }

        internal static bool Activate(AppWindow window)
        {
            if (window == null || window.Handle == IntPtr.Zero ||
                Pid(window.Handle) != window.ProcessId || !Visible(window.Handle)) return false;
            IntPtr target = window.Handle;
            if (IsIconic(target)) ShowWindowAsync(target,9); // SW_RESTORE
            // An owned modal can be the only enabled member of the group.
            for (int i=0; i<8 && !IsWindowEnabled(target); ++i)
            {
                IntPtr popup = GetLastActivePopup(target);
                if (popup == IntPtr.Zero || popup == target || !Visible(popup)) break;
                target = popup;
            }
            if (target != window.Handle && IsIconic(target)) ShowWindowAsync(target,9);
            return SetForegroundWindow(target) || GetForegroundWindow() == target;
        }

        sealed class IconEntry
        {
            internal int Pid, Loaded;
            internal string Path;
            internal ImageSource Image;
        }

        static readonly Dictionary<IntPtr,IconEntry> Icons = new Dictionary<IntPtr,IconEntry>();

        // Call from a worker. Never hold a lock while messaging another process.
        internal static ImageSource Icon(AppWindow window)
        {
            if (window == null) return null;
            lock (Icons)
            {
                IconEntry hit;
                if (Icons.TryGetValue(window.Handle,out hit) && hit.Pid == window.ProcessId && hit.Path == window.ImagePath &&
                    unchecked((uint)(Environment.TickCount-hit.Loaded)) < (hit.Image == null ? 5000u : 60000u))
                    return hit.Image;
            }
            if (Pid(window.Handle) != window.ProcessId) return null;
            ImageSource image = LoadIcon(window);
            lock (Icons)
            {
                if (Icons.Count >= 192) Icons.Clear();
                Icons[window.Handle] = new IconEntry { Pid=window.ProcessId, Path=window.ImagePath,
                    Loaded=Environment.TickCount, Image=image };
            }
            return image;
        }

        static ImageSource FromHandle(IntPtr icon)
        {
            if (icon == IntPtr.Zero) return null;
            try
            {
                BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (ExternalException) { return null; }
        }

        static ImageSource LoadIcon(AppWindow window)
        {
            IntPtr h=window.Handle, icon;
            // WM_GETICON and class icons are borrowed. A timeout bounds hung applications.
            bool responsive = SendMessageTimeout(h,0x7F,new IntPtr(1),new IntPtr(192),0x23,20,out icon) != IntPtr.Zero;
            ImageSource image = responsive ? FromHandle(icon) : null;
            if (image == null) image = FromHandle(GetClassLongPtr(h,-14));
            if (image != null) return image;
            if (!String.IsNullOrEmpty(window.ImagePath) && !window.ImagePath.StartsWith(@"\\",StringComparison.Ordinal))
            {
                ShellInfo info;
                if (SHGetFileInfo(window.ImagePath,0,out info,(uint)Marshal.SizeOf(typeof(ShellInfo)),0x100) != IntPtr.Zero &&
                    info.Icon != IntPtr.Zero)
                {
                    try { image = FromHandle(info.Icon); }
                    finally { DestroyIcon(info.Icon); }
                }
            }
            if (image == null && responsive && SendMessageTimeout(h,0x7F,new IntPtr(2),new IntPtr(192),0x23,20,out icon) != IntPtr.Zero)
                image = FromHandle(icon);
            return image ?? FromHandle(GetClassLongPtr(h,-34));
        }

        delegate bool EnumProc(IntPtr h, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct ShellInfo
        {
            internal IntPtr Icon;
            internal int Index;
            internal uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] internal string TypeName;
        }

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc,IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect rect);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
        [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetClassLongPtr(IntPtr h,int index);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int count);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr h,IntPtr after,string cls,string name);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wParam,IntPtr lParam,uint flags,uint timeout,out IntPtr result);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,uint attr,out int value,int size);
        [DllImport("kernel32.dll")] static extern int GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr handle,uint flags,StringBuilder path,ref int size);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path,uint attributes,out ShellInfo info,uint size,uint flags);
    }
}
