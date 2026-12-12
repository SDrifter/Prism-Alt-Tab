using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Threading;

namespace Prism
{
    // The native hook runs on its own message pump. It never waits for rendering,
    // enumerates apps, or sends synthetic key presses to the foreground window.
    internal sealed class SwitchKeys : IDisposable
    {
        const int Tab = 9, Enter = 13, Shift = 16, Ctrl = 17, Alt = 18, Escape = 27;
        const int LWin = 91, RWin = 92, LShift = 160, RShift = 161;
        const int LCtrl = 162, RCtrl = 163, LAlt = 164, RAlt = 165;
        const int HookKeyboard = 13, AltDown = 0x20, Released = 0x80;
        const int MaxDelay = 750;
        static readonly IntPtr Handled = new IntPtr(1);

        readonly Dispatcher ui;
        readonly Action<string> input;
        readonly Thread thread;
        readonly HookProc callback;
        readonly DispatcherTimer heartbeat;
        readonly Gesture keys = new Gesture();
        readonly StringBuilder windowClass = new StringBuilder(256);
        Dispatcher pump;
        volatile bool enabled = true, disposed, privacy;
        volatile int lastBeat;

        internal SwitchKeys(Dispatcher dispatcher, Action<string> input)
        {
            ui = dispatcher;
            this.input = input;
            ui.VerifyAccess();
            heartbeat = new DispatcherTimer(DispatcherPriority.Input, ui);
            heartbeat.Interval = TimeSpan.FromMilliseconds(200);
            heartbeat.Tick += CheckSession;
            CheckSession(null, EventArgs.Empty);
            callback = HandleKey;
            using (var ready = new ManualResetEventSlim())
            {
                int error = 0;
                thread = new Thread(delegate()
                {
                    pump = Dispatcher.CurrentDispatcher;
                    var hook = SetWindowsHookEx(HookKeyboard, callback, GetModuleHandle(null), 0);
                    if (hook == IntPtr.Zero) error = Math.Max(1, Marshal.GetLastWin32Error());
                    ready.Set();
                    if (hook == IntPtr.Zero) return;
                    try { Dispatcher.Run(); }
                    finally { UnhookWindowsHookEx(hook); }
                }) { IsBackground = true, Name = "Prism Alt+Tab shortcuts" };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                ready.Wait();
                if (error != 0) throw new Win32Exception(error);
            }
            heartbeat.Start();
        }

        internal bool Enabled
        {
            get { return enabled && !disposed; }
            set { enabled = value; if (!value) Reset(); }
        }

        // Reset from a commit handler must not invalidate a second rapid Alt+Tab
        // already queued by the input thread.
        Ticket delivering;
        internal void Reset()
        {
            var ticket = delivering ?? keys.Latest;
            if (ticket != null) ticket.Cancelled = true;
        }

        static bool Down(int vk) { return GetAsyncKeyState(vk) < 0; }
        static bool AltKey(int vk) { return vk == LAlt || vk == RAlt || vk == Alt; }
        static bool OtherShortcut(int vk)
        {
            return vk == Ctrl || vk == LCtrl || vk == RCtrl || vk == LWin || vk == RWin ||
                Down(Ctrl) || Down(LWin) || Down(RWin);
        }

        void CheckSession(object sender, EventArgs args)
        {
            // The privacy screen runs on the regular desktop and may not have focus.
            // FindWindow can send WM_GETTEXT, so keep it out of the hook.
            privacy = IsWindowVisible(FindWindow(null, "Sakura privacy screen"));
            var ticket = keys.Latest;
            if (ticket != null && ticket.Held && !ticket.Cancelled &&
                (privacy || unchecked(Environment.TickCount - lastBeat) > MaxDelay ||
                (!Down(Alt) && unchecked(Environment.TickCount - ticket.Start) > 300)))
            {
                // A secure desktop change or a lost Alt-up must never switch an app later.
                ticket.Cancelled = true;
                input("cancel");
            }
            lastBeat = Environment.TickCount;
        }

        bool ForegroundAvailable()
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || GetClassName(foreground, windowClass, windowClass.Capacity) == 0)
                return false;
            return !windowClass.ToString().StartsWith("HwndWrapper[SakuraLock", StringComparison.OrdinalIgnoreCase);
        }

        IntPtr HandleKey(int code, IntPtr message, IntPtr data)
        {
            if (code == 0 && Enabled)
            {
                try
                {
                    int vk = Marshal.ReadInt32(data);
                    if (vk >= 0 && vk < 256)
                    {
                        int flags = Marshal.ReadInt32(data, 8);
                        bool up = (flags & Released) != 0;
                        bool paired = up && keys.Release(vk);
                        if (privacy || unchecked(Environment.TickCount - lastBeat) > MaxDelay)
                            return CallNextHookEx(IntPtr.Zero, code, message, data);
                        if (paired) return Handled;
                        bool alt = (flags & AltDown) != 0;
                        if (keys.Active || (vk == Tab && alt && !up))
                        {
                            if (!ForegroundAvailable())
                            {
                                if (keys.Active) Dispatch(keys.Latest, "cancel");
                            }
                            else
                            {
                                // During a low-level callback the key that caused the event
                                // has not updated GetAsyncKeyState yet. Check the other side.
                                if (up && AltKey(vk)) alt = vk == LAlt ? Down(RAlt) : vk == RAlt && Down(LAlt);
                                bool eat;
                                string action = keys.Step(vk, up, alt, Down(Shift), OtherShortcut(vk), out eat);
                                if (action != null) Dispatch(keys.Latest, action);
                                if (eat) return Handled;
                            }
                        }
                    }
                }
                catch (Exception) { enabled = false; }
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        void Dispatch(Ticket ticket, string action)
        {
            if (action == "cancel") ticket.Held = false;
            int stamp = Environment.TickCount;
            ui.BeginInvoke(DispatcherPriority.Input, new Action(delegate
            {
                if (!Enabled || ticket.Cancelled) return;
                delivering = ticket;
                try
                {
                    if (privacy || unchecked(Environment.TickCount - stamp) > MaxDelay)
                    {
                        ticket.Cancelled = true;
                        input("cancel");
                    }
                    else input(action);
                }
                finally { delivering = null; }
            }));
        }

        internal sealed class Ticket
        {
            internal volatile bool Held = true, Cancelled;
            internal readonly int Start = Environment.TickCount;
        }

        // Pure gesture state. Only the hook thread mutates key pairing. Ordinary
        // typing never enters Step unless an Alt+Tab session is already active.
        internal sealed class Gesture
        {
            readonly bool[] consumed = new bool[256];
            internal volatile Ticket Latest;
            internal bool Active { get { return Latest != null && Latest.Held && !Latest.Cancelled; } }
            internal bool Release(int key)
            {
                bool eat = consumed[key];
                consumed[key] = false;
                return eat;
            }

            internal string Step(int key, bool up, bool alt, bool shift, bool other, out bool eat)
            {
                eat = false;
                if (up)
                {
                    if (!Active || !AltKey(key) || alt) return null;
                    Latest.Held = false;
                    return "commit";
                }
                if (other || !alt)
                {
                    if (!Active) return null;
                    Latest.Held = false;
                    return "cancel";
                }
                string action;
                if (key == Tab)
                {
                    if (!Active) Latest = new Ticket();
                    action = shift ? "previous" : "next";
                }
                else
                {
                    if (!Active || AltKey(key) || key == Shift || key == LShift || key == RShift) return null;
                    switch (key)
                    {
                        case 8: action = "backspace"; break;
                        case Escape: Latest.Held = false; action = "cancel"; break;
                        case Enter: Latest.Held = false; action = "enter"; break;
                        case 37: action = "left"; break;
                        case 38: action = "up"; break;
                        case 39: action = "right"; break;
                        case 40: action = "down"; break;
                        default:
                            if ((key >= '0' && key <= '9') || (key >= 'A' && key <= 'Z') || key == 32)
                                action = "text:" + (char)key;
                            else { Latest.Held = false; return "cancel"; }
                            break;
                    }
                }
                consumed[key] = eat = true;
                return action;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            heartbeat.Stop();
            heartbeat.Tick -= CheckSession;
            Reset();
            if (!pump.HasShutdownStarted) pump.BeginInvokeShutdown(DispatcherPriority.Send);
            if (thread.IsAlive && Thread.CurrentThread != thread) thread.Join(250);
        }

        delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int type, HookProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    }
}
