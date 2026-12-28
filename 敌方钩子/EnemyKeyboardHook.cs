using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public static class EnemyKeyboardHook
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint WM_QUIT = 0x0012;
    private const uint LLKHF_EXTENDED = 0x01;
    private const uint LLKHF_LOWER_IL_INJECTED = 0x02;
    private const uint LLKHF_INJECTED = 0x10;
    private const uint LLKHF_ALTDOWN = 0x20;
    private const uint VK_F10 = 0x79;
    private const uint VK_PACKET = 0xE7;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, UIntPtr wParam, IntPtr lParam);

    private static LowLevelKeyboardProc _hookProc;
    private static IntPtr _hookId = IntPtr.Zero;
    private static uint _mainThreadId;
    private static int _stopRequested;
    private static Stopwatch _uptime;
    private static StreamWriter _logWriter;
    private static readonly object _logLock = new object();
    private static string _logPath;
    private static IntPtr _cachedForegroundHwnd = IntPtr.Zero;
    private static string _cachedForegroundSummary = "";

    [STAThread]
    public static int Main(string[] args)
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "enemy_hook_events.log");
        string readyEventName = null;
        string stopEventName = null;

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--log" && i + 1 < args.Length)
            {
                logPath = args[++i];
            }
            else if (args[i] == "--ready-event" && i + 1 < args.Length)
            {
                readyEventName = args[++i];
            }
            else if (args[i] == "--stop-event" && i + 1 < args.Length)
            {
                stopEventName = args[++i];
            }
        }

        _uptime = Stopwatch.StartNew();
        _mainThreadId = GetCurrentThreadId();

        EventWaitHandle readyEvent = null;
        EventWaitHandle stopEvent = null;

        try
        {
            OpenLog(logPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("LOG_OPEN_FAILED: " + ex.Message);
            return 2;
        }

        try
        {
            LogLine("=== ENEMY WH_KEYBOARD_LL session started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " ===");
            LogLine("LOG_PATH " + _logPath);
            LogLine("PROCESS_START pid=" + Process.GetCurrentProcess().Id + " mainThreadId=" + _mainThreadId);

            try
            {
                if (!string.IsNullOrEmpty(readyEventName))
                {
                    readyEvent = EventWaitHandle.OpenExisting(readyEventName);
                }
                if (!string.IsNullOrEmpty(stopEventName))
                {
                    stopEvent = EventWaitHandle.OpenExisting(stopEventName);
                }
            }
            catch (Exception ex)
            {
                LogLine("CONTROL_EVENT_OPEN_FAILED message=" + ex.Message);
                Console.Error.WriteLine("CONTROL_EVENT_OPEN_FAILED: " + ex.Message);
                return 3;
            }

            Process currentProcess = Process.GetCurrentProcess();
            ProcessModule currentModule = currentProcess.MainModule;
            _hookProc = HookCallback;
            Stopwatch installWatch = Stopwatch.StartNew();
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(currentModule.ModuleName), 0);
            installWatch.Stop();

            if (_hookId == IntPtr.Zero)
            {
                int errorCode = Marshal.GetLastWin32Error();
                LogLine("HOOK_INSTALL_FAILED win32Error=" + errorCode);
                Console.Error.WriteLine("HOOK_INSTALL_FAILED win32Error=" + errorCode);
                return 4;
            }

            LogLine(string.Format(
                CultureInfo.InvariantCulture,
                "HOOK_INSTALLED installMs={0:0.000} module={1}",
                installWatch.Elapsed.TotalMilliseconds,
                currentModule.ModuleName));

            Console.WriteLine("Enemy WH_KEYBOARD_LL hook active");
            Console.WriteLine("Log: " + _logPath);
            Console.WriteLine("Press F10 in any window to stop (F10 is swallowed by the hook).");

            if (stopEvent != null)
            {
                Thread stopThread = new Thread(WaitForStopEvent);
                stopThread.IsBackground = true;
                stopThread.Name = "EnemyHookStopWaiter";
                stopThread.Start(stopEvent);
            }

            LogLine("HOOK_READY");
            if (readyEvent != null)
            {
                readyEvent.Set();
                LogLine("READY_SIGNAL_SENT");
            }

            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            UninstallHook();
            LogLine("SESSION_END");
            return 0;
        }
        finally
        {
            if (stopEvent != null)
            {
                stopEvent.Dispose();
            }
            if (readyEvent != null)
            {
                readyEvent.Dispose();
            }
            CloseLog();
        }
    }

    private static void WaitForStopEvent(object state)
    {
        EventWaitHandle stopEvent = (EventWaitHandle)state;
        try
        {
            stopEvent.WaitOne();
        }
        catch (ObjectDisposedException)
        {
            return;
        }
        if (Interlocked.Exchange(ref _stopRequested, 1) == 0)
        {
            LogLine("STOP_EVENT_RECEIVED");
            PostThreadMessage(_mainThreadId, WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
        }
    }

    private static void UninstallHook()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
            LogLine("HOOK_REMOVED");
        }
    }

    private static void OpenLog(string path)
    {
        _logPath = path;
        string directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }
        FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        _logWriter = new StreamWriter(stream, new UTF8Encoding(false));
        _logWriter.AutoFlush = true;
    }

    private static void CloseLog()
    {
        lock (_logLock)
        {
            if (_logWriter != null)
            {
                _logWriter.Flush();
                _logWriter.Dispose();
                _logWriter = null;
            }
        }
    }

    private static void LogLine(string line)
    {
        string stamped = string.Format(
            CultureInfo.InvariantCulture,
            "{0:HH:mm:ss.fff} (+{1}ms) {2}",
            DateTime.Now,
            _uptime.ElapsedMilliseconds,
            line);
        lock (_logLock)
        {
            if (_logWriter != null)
            {
                _logWriter.WriteLine(stamped);
            }
        }
    }

    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            KBDLLHOOKSTRUCT data = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            int message = wParam.ToInt32();
            bool injected = (data.flags & LLKHF_INJECTED) != 0;
            bool lowerIlInjected = (data.flags & LLKHF_LOWER_IL_INJECTED) != 0;
            bool altDown = (data.flags & LLKHF_ALTDOWN) != 0;
            bool extended = (data.flags & LLKHF_EXTENDED) != 0;

            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{0,-11} vk=0x{1:X2} key={2,-6} scan=0x{3:X2} flags=0x{4:X2} injected={5} lowerIl={6} alt={7} extended={8} extra=0x{9:X} char={10} {11}",
                MessageName(message),
                data.vkCode,
                KeyName(data.vkCode),
                data.scanCode,
                data.flags,
                injected,
                lowerIlInjected,
                altDown,
                extended,
                data.dwExtraInfo.ToUInt64(),
                CharText(data),
                GetForegroundSummary());
            LogLine(line);

            bool isF10Down = data.vkCode == VK_F10 && (message == WM_KEYDOWN || message == WM_SYSKEYDOWN);
            if (isF10Down && Interlocked.Exchange(ref _stopRequested, 1) == 0)
            {
                LogLine("STOP_HOTKEY key=F10");
                PostThreadMessage(_mainThreadId, WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
                return (IntPtr)1;
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private static string MessageName(int message)
    {
        switch (message)
        {
            case WM_KEYDOWN:
                return "KEYDOWN";
            case WM_KEYUP:
                return "KEYUP";
            case WM_SYSKEYDOWN:
                return "SYSKEYDOWN";
            case WM_SYSKEYUP:
                return "SYSKEYUP";
            default:
                return "0x" + message.ToString("X4");
        }
    }

    private static string KeyName(uint virtualKey)
    {
        switch (virtualKey)
        {
            case 0x11:
            case 0xA2:
            case 0xA3:
                return "CTRL";
            case 0x12:
            case 0xA4:
            case 0xA5:
                return "ALT";
            case 0x10:
            case 0xA0:
            case 0xA1:
                return "SHIFT";
            case 0x5B:
            case 0x5C:
                return "WIN";
            case 0x0D:
                return "ENTER";
            case 0x1B:
                return "ESC";
            case 0x20:
                return "SPACE";
            case 0x46:
                return "F";
            case 0x58:
                return "X";
            case 0x73:
                return "F4";
            case 0x79:
                return "F10";
            case 0xE7:
                return "PACKET";
            default:
                return "VK";
        }
    }

    private static string CharText(KBDLLHOOKSTRUCT data)
    {
        if (data.vkCode != VK_PACKET)
        {
            return "-";
        }
        char value = (char)(data.scanCode & 0xFFFF);
        if (char.IsControl(value) || value == ' ')
        {
            return "U+" + ((int)value).ToString("X4");
        }
        return value.ToString();
    }

    private static string GetForegroundSummary()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd != IntPtr.Zero && hwnd == _cachedForegroundHwnd)
        {
            return _cachedForegroundSummary;
        }

        uint foregroundPid = 0;
        if (hwnd != IntPtr.Zero)
        {
            GetWindowThreadProcessId(hwnd, out foregroundPid);
        }

        string processName = "unknown";
        if (foregroundPid != 0)
        {
            try
            {
                processName = Process.GetProcessById((int)foregroundPid).ProcessName + ".exe";
            }
            catch
            {
            }
        }

        StringBuilder title = new StringBuilder(256);
        if (hwnd != IntPtr.Zero)
        {
            GetWindowText(hwnd, title, title.Capacity);
        }
        string safeTitle = title.ToString().Replace("\"", "'").Replace("\r", " ").Replace("\n", " ");
        string summary = string.Format(
            CultureInfo.InvariantCulture,
            "fgHwnd=0x{0:X} fgPid={1} fgProc={2} fgTitle=\"{3}\"",
            hwnd.ToInt64(),
            foregroundPid,
            processName,
            safeTitle);
        _cachedForegroundHwnd = hwnd;
        _cachedForegroundSummary = summary;
        return summary;
    }
}