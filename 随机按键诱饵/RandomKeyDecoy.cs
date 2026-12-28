using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RandomKeyDecoy
{
    internal static class NativeMethods
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const uint WM_APP_STOP = 0x8000 + 81;
        public const uint WM_TIMER = 0x0113;
        public const uint LLKHF_INJECTED = 0x10;
        public const uint VK_PACKET = 0xE7;
        public const uint VK_SHIFT = 0x10;
        public const uint VK_CONTROL = 0x11;
        public const uint VK_MENU = 0x12;
        public const uint VK_CAPITAL = 0x14;
        public const uint VK_LWIN = 0x5B;
        public const uint VK_RWIN = 0x5C;
        public const uint VK_NUMLOCK = 0x90;
        public const uint VK_LSHIFT = 0xA0;
        public const uint VK_RSHIFT = 0xA1;
        public const uint INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint KEYEVENTF_UNICODE = 0x0004;

        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public UIntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit, Size = 40)]
        public struct INPUT
        {
            [FieldOffset(0)]
            public uint type;
            [FieldOffset(8)]
            public KEYBDINPUT ki;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern short GetKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out] StringBuilder pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        public static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll")]
        public static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostThreadMessage(uint idThread, uint msg, UIntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern UIntPtr SetTimer(IntPtr hWnd, UIntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool KillTimer(IntPtr hWnd, UIntPtr uIDEvent);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint uMilliseconds);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint uMilliseconds);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
    }

    internal sealed class Rng64
    {
        private ulong state;

        public Rng64()
        {
            byte[] seed = new byte[8];
            using (RNGCryptoServiceProvider provider = new RNGCryptoServiceProvider())
            {
                provider.GetBytes(seed);
            }
            state = BitConverter.ToUInt64(seed, 0);
            if (state == 0)
            {
                state = 0x9E3779B97F4A7C15UL;
            }
        }

        public ulong NextUInt64()
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public int Next(int max)
        {
            if (max <= 1)
            {
                return 0;
            }
            return (int)(NextUInt64() % (ulong)max);
        }

        public double NextDouble()
        {
            return (double)(NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
        }
    }

    internal sealed class CapturedEvent
    {
        public long Seq;
        public DateTime Time;
        public bool IsReal;
        public bool IsDown;
        public char RawChar;
        public ulong Token;
        public string FgProcess;
        public string FgTitle;
    }

    internal static class UiFactory
    {
        public static GraphicsPath CreateRoundRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (diameter <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            if (diameter > bounds.Width)
            {
                diameter = bounds.Width;
            }
            if (diameter > bounds.Height)
            {
                diameter = bounds.Height;
            }
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class RoundedPanel : Panel
    {
        private Color borderColor = Color.FromArgb(38, 52, 79);
        private int cornerRadius = 14;

        public Color BorderColor
        {
            get { return borderColor; }
            set { borderColor = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return cornerRadius; }
            set { cornerRadius = value; Invalidate(); }
        }

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentColor = Parent != null ? Parent.BackColor : BackColor;
            e.Graphics.Clear(parentColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UiFactory.CreateRoundRect(rect, cornerRadius))
            using (SolidBrush brush = new SolidBrush(BackColor))
            using (Pen pen = new Pen(borderColor, 1f))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal sealed class RoundedButton : Button
    {
        private readonly Color normalColor;
        private readonly Color hoverColor;
        private readonly Color pressedColor;
        private readonly Color disabledColor;
        private readonly int cornerRadius;
        private bool hovering;
        private bool pressing;

        public RoundedButton(string text, Color normal, Color hover, Color pressed, Color disabled, Color canvasColor, int radius)
        {
            Text = text;
            normalColor = normal;
            hoverColor = hover;
            pressedColor = pressed;
            disabledColor = disabled;
            cornerRadius = radius;
            BackColor = canvasColor;
            ForeColor = Color.White;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            pevent.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = !Enabled ? disabledColor : (pressing ? pressedColor : (hovering ? hoverColor : normalColor));
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UiFactory.CreateRoundRect(rect, cornerRadius))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                e.Graphics.FillPath(brush, path);
            }
            Color textColor = Enabled ? ForeColor : Color.FromArgb(120, 138, 164);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height), textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovering = false;
            pressing = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            pressing = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            pressing = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            hovering = false;
            pressing = false;
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }

    internal sealed class BufferedDataGridView : DataGridView
    {
        public BufferedDataGridView()
        {
            DoubleBuffered = true;
        }
    }

    internal sealed class DecoyForm : Form
    {
        private const int MaxStoredEvents = 2000;
        private static readonly string DecoyPool = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789!@#$%^&*()-_=+[]{}|;:'\",.<>/?\\`~";

        private static readonly Color BgColor = Color.FromArgb(10, 15, 28);
        private static readonly Color SurfaceColor = Color.FromArgb(17, 25, 43);
        private static readonly Color SurfaceAltColor = Color.FromArgb(22, 33, 54);
        private static readonly Color GridBackColor = Color.FromArgb(11, 19, 36);
        private static readonly Color GridAltColor = Color.FromArgb(13, 22, 40);
        private static readonly Color GridRealColor = Color.FromArgb(12, 38, 39);
        private static readonly Color GridRealAltColor = Color.FromArgb(14, 44, 44);
        private static readonly Color BorderColor = Color.FromArgb(38, 52, 79);
        private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        private static readonly Color AccentColor = Color.FromArgb(45, 212, 191);
        private static readonly Color RealColor = Color.FromArgb(94, 234, 212);
        private static readonly Color DecoyColor = Color.FromArgb(253, 230, 138);

        private readonly ConcurrentDictionary<ulong, bool> plan = new ConcurrentDictionary<ulong, bool>();
        private readonly ConcurrentQueue<char> realQueue = new ConcurrentQueue<char>();
        private readonly ConcurrentQueue<CapturedEvent> uiQueue = new ConcurrentQueue<CapturedEvent>();
        private readonly Dictionary<uint, string> processNameCache = new Dictionary<uint, string>();

        private readonly CapturedEvent[] eventRing = new CapturedEvent[MaxStoredEvents];
        private int ringStart;
        private int ringCount;
        private CapturedEvent lastEvent;

        private readonly ManualResetEvent hookReadyEvent = new ManualResetEvent(false);
        private readonly Stopwatch rateWatch = Stopwatch.StartNew();

        private volatile bool active;
        private volatile int decoyMinMs = 5;
        private volatile int decoyMaxMs = 8;
        private volatile int maxDelaySlots = 4;
        private volatile bool rehookEnabled;
        private volatile int rehookIntervalMs = 100;
        private bool maskRealChars = true;
        private ulong labPhysicalTag;

        private Thread hookThread;
        private Thread senderThread;
        private uint hookThreadId;
        private IntPtr hookHandle = IntPtr.Zero;
        private HookSession currentHook;
        private readonly List<HookSession> staleHooks = new List<HookSession>();
        private int hookInstallError;
        private double hookInstallMs;
        private long rehookCount;
        private long rehookFailures;
        private long lastRehookTicks;
        private int lastRehookError;

        private long nextSequence;
        private long decoyChars;
        private long decoyEvents;
        private long realChars;
        private long realEvents;
        private long blockedEvents;
        private long passedEvents;
        private long untranslatedKeys;
        private long sendFailures;

        private uint ownPid;
        private bool initialCapsOn;
        private bool initialNumLockOn;

        private IntPtr lastFgHwnd = IntPtr.Zero;
        private uint lastFgPid;
        private string lastFgProc = "—";
        private string lastFgTitle = "";
        private int lastFgRefreshTick;

        private bool leftShiftDown;
        private bool rightShiftDown;
        private bool leftShiftTargetHas;
        private bool rightShiftTargetHas;
        private bool capsOn;
        private bool numLockOn;
        private readonly bool[] swallowedKeys = new bool[256];

        private bool everStarted;
        private bool installFailed;
        private int lastInstallError;
        private double lastInstallMs;
        private DateTime startedAt;
        private DateTime stoppedAt;
        private double smoothedRate;
        private double lastRateTime;
        private long lastRateDecoyChars;
        private Color statusDotColor = Color.FromArgb(100, 116, 139);

        private System.Windows.Forms.Timer uiTimer;
        private Panel statusDotPanel;
        private Label lblStatus;
        private Label lblStatusDetail;
        private Label lblStats;
        private Label lblBigKey;
        private Label lblEventLine;
        private Label lblProcessLine;
        private Label lblWindowLine;
        private Label lblFooter;
        private Label lblLimit;
        private Label lblRateHint;
        private RoundedButton btnStart;
        private RoundedButton btnStop;
        private RoundedButton btnClear;
        private NumericUpDown numMin;
        private NumericUpDown numMax;
        private NumericUpDown numDelay;
        private CheckBox chkMask;
        private CheckBox chkRehook;
        private NumericUpDown numRehookMs;
        private RoundedPanel gridCard;
        private BufferedDataGridView grid;
        private readonly Font bigFont = new Font("Microsoft YaHei UI", 28f, FontStyle.Bold);
        private readonly Font bigFontSmall = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold);
        private readonly Font bigFontPlaceholder = new Font("Microsoft YaHei UI", 21f, FontStyle.Bold);
        private bool updatingSettings;

        public DecoyForm()
        {
            Text = "随机按键诱饵 · 密码输入防护";
            BackColor = BgColor;
            ForeColor = TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1260, 840);
            MinimumSize = new Size(1180, 760);
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;

            ownPid = (uint)Process.GetCurrentProcess().Id;
            string envTag = Environment.GetEnvironmentVariable("RKD_LAB_PHYSICAL_TAG");
            ulong parsedTag;
            if (!string.IsNullOrEmpty(envTag) && ulong.TryParse(envTag, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsedTag))
            {
                labPhysicalTag = parsedTag;
            }
            BuildUi();
            InitializeGrid();
            updatingSettings = true;
            numMin.Value = 5;
            numMax.Value = 8;
            numDelay.Value = 4;
            chkMask.Checked = true;
            chkRehook.Checked = false;
            numRehookMs.Value = 100;
            updatingSettings = false;
            UpdateRateHint();

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 80;
            uiTimer.Tick += UiTimer_Tick;
            uiTimer.Start();

            ResetRecentCard();
            UpdateUiState();
            UpdateStatsLabel();
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = BgColor;
            root.Padding = new Padding(20, 14, 20, 10);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 94f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 126f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildActionBar(), 0, 1);
            root.Controls.Add(BuildRecentCard(), 0, 2);
            root.Controls.Add(BuildGridCard(), 0, 3);
            root.Controls.Add(BuildFooter(), 0, 4);
        }

        private Control BuildHeader()
        {
            TableLayoutPanel header = new TableLayoutPanel();
            header.Dock = DockStyle.Fill;
            header.Margin = new Padding(0, 0, 0, 4);
            header.BackColor = BgColor;
            header.ColumnCount = 2;
            header.RowCount = 1;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 440f));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Panel titlePanel = new Panel();
            titlePanel.Dock = DockStyle.Fill;
            titlePanel.BackColor = BgColor;
            titlePanel.Margin = new Padding(0);

            Label lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.Text = "随机按键诱饵 · 密码输入防护";
            lblTitle.Font = new Font("Microsoft YaHei UI", 19f, FontStyle.Bold);
            lblTitle.ForeColor = TextPrimary;
            lblTitle.BackColor = BgColor;
            lblTitle.Location = new Point(2, 0);
            titlePanel.Controls.Add(lblTitle);

            Label lblSubtitle = new Label();
            lblSubtitle.AutoSize = true;
            lblSubtitle.Text = "截获真实字符 → 同构重放 + 持续诱饵流 · 诱饵全部拦截 · 仅浏览器/标准输入框";
            lblSubtitle.Font = new Font("Microsoft YaHei UI", 9.2f);
            lblSubtitle.ForeColor = TextSecondary;
            lblSubtitle.BackColor = BgColor;
            lblSubtitle.Location = new Point(4, 40);
            titlePanel.Controls.Add(lblSubtitle);

            RoundedPanel statusCard = new RoundedPanel();
            statusCard.Dock = DockStyle.Fill;
            statusCard.Margin = new Padding(8, 4, 0, 4);
            statusCard.BackColor = SurfaceColor;
            statusCard.BorderColor = BorderColor;
            statusCard.CornerRadius = 14;

            statusDotPanel = new Panel();
            statusDotPanel.Size = new Size(12, 12);
            statusDotPanel.Location = new Point(20, 21);
            statusDotPanel.BackColor = SurfaceColor;
            statusDotPanel.Paint += StatusDotPanel_Paint;
            statusCard.Controls.Add(statusDotPanel);

            lblStatus = new Label();
            lblStatus.AutoSize = true;
            lblStatus.Text = "防护未开启";
            lblStatus.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);
            lblStatus.ForeColor = TextPrimary;
            lblStatus.BackColor = SurfaceColor;
            lblStatus.Location = new Point(42, 8);
            statusCard.Controls.Add(lblStatus);

            lblStatusDetail = new Label();
            lblStatusDetail.AutoEllipsis = true;
            lblStatusDetail.Text = "先开启敌方钩子，再点击“开启防护”";
            lblStatusDetail.Font = new Font("Microsoft YaHei UI", 8.5f);
            lblStatusDetail.ForeColor = TextSecondary;
            lblStatusDetail.BackColor = SurfaceColor;
            lblStatusDetail.Location = new Point(42, 35);
            lblStatusDetail.Size = new Size(386, 20);
            statusCard.Controls.Add(lblStatusDetail);

            header.Controls.Add(titlePanel, 0, 0);
            header.Controls.Add(statusCard, 1, 0);
            return header;
        }

        private Control BuildActionBar()
        {
            TableLayoutPanel bar = new TableLayoutPanel();
            bar.Dock = DockStyle.Fill;
            bar.Margin = new Padding(0, 0, 0, 8);
            bar.BackColor = BgColor;
            bar.ColumnCount = 1;
            bar.RowCount = 2;
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bar.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
            bar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));

            TableLayoutPanel top = new TableLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.BackColor = BgColor;
            top.Margin = new Padding(0);
            top.ColumnCount = 2;
            top.RowCount = 1;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            top.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.AutoSize = true;
            flow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flow.WrapContents = false;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.BackColor = BgColor;
            flow.Margin = new Padding(0);
            flow.Dock = DockStyle.Fill;

            btnStart = new RoundedButton("开启防护", Color.FromArgb(16, 185, 129), Color.FromArgb(52, 211, 153), Color.FromArgb(5, 150, 105), Color.FromArgb(28, 58, 55), BgColor, 9);
            btnStart.Size = new Size(126, 40);
            btnStart.Margin = new Padding(0, 2, 10, 0);
            btnStart.Click += BtnStart_Click;
            flow.Controls.Add(btnStart);

            btnStop = new RoundedButton("停止防护", Color.FromArgb(244, 63, 94), Color.FromArgb(251, 113, 133), Color.FromArgb(225, 29, 72), Color.FromArgb(62, 34, 45), BgColor, 9);
            btnStop.Size = new Size(126, 40);
            btnStop.Margin = new Padding(0, 2, 10, 0);
            btnStop.Click += BtnStop_Click;
            flow.Controls.Add(btnStop);

            btnClear = new RoundedButton("清空记录", Color.FromArgb(51, 65, 85), Color.FromArgb(71, 85, 105), Color.FromArgb(30, 41, 59), Color.FromArgb(30, 41, 59), BgColor, 9);
            btnClear.Size = new Size(112, 40);
            btnClear.Margin = new Padding(0, 2, 0, 0);
            btnClear.Click += BtnClear_Click;
            flow.Controls.Add(btnClear);

            lblStats = new Label();
            lblStats.Dock = DockStyle.Fill;
            lblStats.TextAlign = ContentAlignment.MiddleRight;
            lblStats.Font = new Font("Microsoft YaHei UI", 9.2f);
            lblStats.ForeColor = TextSecondary;
            lblStats.BackColor = BgColor;
            lblStats.AutoEllipsis = true;
            lblStats.Text = "诱饵 0 字 / 拦截 0 事件 · 真实 0 字 / 放行 0 事件 · 实测 0 字/秒";

            top.Controls.Add(flow, 0, 0);
            top.Controls.Add(lblStats, 1, 0);

            FlowLayoutPanel settings = new FlowLayoutPanel();
            settings.Dock = DockStyle.Fill;
            settings.BackColor = BgColor;
            settings.Margin = new Padding(0);
            settings.Padding = new Padding(0);
            settings.WrapContents = false;
            settings.FlowDirection = FlowDirection.LeftToRight;

            Label lblSettings = new Label();
            lblSettings.AutoSize = true;
            lblSettings.Text = "参数";
            lblSettings.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            lblSettings.ForeColor = AccentColor;
            lblSettings.BackColor = BgColor;
            lblSettings.Margin = new Padding(0, 10, 12, 0);
            settings.Controls.Add(lblSettings);

            settings.Controls.Add(MakeSettingLabel("诱饵间隔", new Padding(0, 10, 6, 0)));
            numMin = MakeNumeric(2, 200, 5, 58);
            settings.Controls.Add(numMin);
            settings.Controls.Add(MakeSettingLabel("~", new Padding(2, 10, 2, 0)));
            numMax = MakeNumeric(2, 300, 8, 58);
            settings.Controls.Add(numMax);
            settings.Controls.Add(MakeSettingLabel("ms", new Padding(4, 10, 16, 0)));
            settings.Controls.Add(MakeSettingLabel("真实字符延迟", new Padding(0, 10, 6, 0)));
            numDelay = MakeNumeric(0, 12, 4, 52);
            settings.Controls.Add(numDelay);
            settings.Controls.Add(MakeSettingLabel("个槽位", new Padding(4, 10, 16, 0)));

            chkMask = new CheckBox();
            chkMask.AutoSize = true;
            chkMask.Text = "遮罩真实字符";
            chkMask.Font = new Font("Microsoft YaHei UI", 9.3f);
            chkMask.ForeColor = TextSecondary;
            chkMask.BackColor = BgColor;
            chkMask.FlatStyle = FlatStyle.Flat;
            chkMask.UseVisualStyleBackColor = false;
            chkMask.Margin = new Padding(0, 9, 0, 0);
            chkMask.CheckedChanged += ChkMask_CheckedChanged;
            settings.Controls.Add(chkMask);

            chkRehook = new CheckBox();
            chkRehook.AutoSize = true;
            chkRehook.Text = "周期重装钩子";
            chkRehook.Font = new Font("Microsoft YaHei UI", 9.3f);
            chkRehook.ForeColor = TextSecondary;
            chkRehook.BackColor = BgColor;
            chkRehook.FlatStyle = FlatStyle.Flat;
            chkRehook.UseVisualStyleBackColor = false;
            chkRehook.Margin = new Padding(16, 9, 0, 0);
            chkRehook.CheckedChanged += ChkRehook_CheckedChanged;
            settings.Controls.Add(chkRehook);

            numRehookMs = MakeNumeric(20, 2000, 100, 58);
            numRehookMs.Margin = new Padding(6, 6, 0, 0);
            settings.Controls.Add(numRehookMs);
            settings.Controls.Add(MakeSettingLabel("ms", new Padding(4, 10, 16, 0)));

            lblRateHint = new Label();
            lblRateHint.AutoSize = true;
            lblRateHint.Text = "";
            lblRateHint.Font = new Font("Microsoft YaHei UI", 8.7f);
            lblRateHint.ForeColor = TextMuted;
            lblRateHint.BackColor = BgColor;
            lblRateHint.Margin = new Padding(18, 10, 0, 0);
            settings.Controls.Add(lblRateHint);

            numMin.ValueChanged += Settings_ValueChanged;
            numMax.ValueChanged += Settings_ValueChanged;
            numDelay.ValueChanged += Settings_ValueChanged;

            bar.Controls.Add(top, 0, 0);
            bar.Controls.Add(settings, 0, 1);
            return bar;
        }

        private Label MakeSettingLabel(string text, Padding margin)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Text = text;
            label.Font = new Font("Microsoft YaHei UI", 9.3f);
            label.ForeColor = TextSecondary;
            label.BackColor = BgColor;
            label.Margin = margin;
            return label;
        }

        private NumericUpDown MakeNumeric(int minimum, int maximum, int value, int width)
        {
            NumericUpDown numeric = new NumericUpDown();
            numeric.Minimum = minimum;
            numeric.Maximum = maximum;
            numeric.Value = value;
            numeric.Width = width;
            numeric.Font = new Font("Consolas", 10f, FontStyle.Bold);
            numeric.BackColor = SurfaceColor;
            numeric.ForeColor = TextPrimary;
            numeric.BorderStyle = BorderStyle.FixedSingle;
            numeric.TextAlign = HorizontalAlignment.Center;
            numeric.Margin = new Padding(0, 6, 0, 0);
            return numeric;
        }

        private Control BuildRecentCard()
        {
            RoundedPanel card = new RoundedPanel();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 0, 10);
            card.BackColor = SurfaceColor;
            card.BorderColor = BorderColor;
            card.CornerRadius = 14;

            TableLayoutPanel outer = new TableLayoutPanel();
            outer.Dock = DockStyle.Fill;
            outer.BackColor = SurfaceColor;
            outer.ColumnCount = 2;
            outer.RowCount = 1;
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 6f));
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Panel accent = new Panel();
            accent.Dock = DockStyle.Fill;
            accent.BackColor = AccentColor;
            accent.Margin = new Padding(0);

            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.BackColor = SurfaceColor;
            content.Padding = new Padding(20, 8, 20, 8);
            content.ColumnCount = 2;
            content.RowCount = 1;
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72f));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            TableLayoutPanel left = new TableLayoutPanel();
            left.Dock = DockStyle.Fill;
            left.BackColor = SurfaceColor;
            left.Margin = new Padding(0, 0, 14, 0);
            left.ColumnCount = 1;
            left.RowCount = 2;
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 20f));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label caption = new Label();
            caption.Dock = DockStyle.Fill;
            caption.Text = "最近事件";
            caption.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            caption.ForeColor = AccentColor;
            caption.BackColor = SurfaceColor;
            caption.TextAlign = ContentAlignment.MiddleLeft;

            lblBigKey = new Label();
            lblBigKey.Dock = DockStyle.Fill;
            lblBigKey.Text = "等待事件…";
            lblBigKey.Font = bigFontPlaceholder;
            lblBigKey.ForeColor = TextPrimary;
            lblBigKey.BackColor = SurfaceColor;
            lblBigKey.TextAlign = ContentAlignment.MiddleLeft;
            lblBigKey.AutoEllipsis = true;

            left.Controls.Add(caption, 0, 0);
            left.Controls.Add(lblBigKey, 0, 1);

            TableLayoutPanel right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.BackColor = SurfaceColor;
            right.Margin = new Padding(0);
            right.ColumnCount = 1;
            right.RowCount = 3;
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 34f));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 33f));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 33f));

            lblEventLine = new Label();
            lblEventLine.Dock = DockStyle.Fill;
            lblEventLine.Font = new Font("Microsoft YaHei UI", 9.4f, FontStyle.Bold);
            lblEventLine.ForeColor = TextPrimary;
            lblEventLine.BackColor = SurfaceColor;
            lblEventLine.TextAlign = ContentAlignment.MiddleLeft;
            lblEventLine.AutoEllipsis = true;

            lblProcessLine = new Label();
            lblProcessLine.Dock = DockStyle.Fill;
            lblProcessLine.Font = new Font("Microsoft YaHei UI", 9f);
            lblProcessLine.ForeColor = TextSecondary;
            lblProcessLine.BackColor = SurfaceColor;
            lblProcessLine.TextAlign = ContentAlignment.MiddleLeft;
            lblProcessLine.AutoEllipsis = true;

            lblWindowLine = new Label();
            lblWindowLine.Dock = DockStyle.Fill;
            lblWindowLine.Font = new Font("Microsoft YaHei UI", 9f);
            lblWindowLine.ForeColor = TextSecondary;
            lblWindowLine.BackColor = SurfaceColor;
            lblWindowLine.TextAlign = ContentAlignment.MiddleLeft;
            lblWindowLine.AutoEllipsis = true;

            right.Controls.Add(lblEventLine, 0, 0);
            right.Controls.Add(lblProcessLine, 0, 1);
            right.Controls.Add(lblWindowLine, 0, 2);

            content.Controls.Add(left, 0, 0);
            content.Controls.Add(right, 1, 0);

            outer.Controls.Add(accent, 0, 0);
            outer.Controls.Add(content, 1, 0);
            card.Controls.Add(outer);
            return card;
        }

        private Control BuildGridCard()
        {
            RoundedPanel card = new RoundedPanel();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 0, 10);
            card.BackColor = SurfaceColor;
            card.BorderColor = BorderColor;
            card.CornerRadius = 14;
            card.Padding = new Padding(9);
            gridCard = card;
            return card;
        }

        private Control BuildFooter()
        {
            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.Margin = new Padding(0);
            footer.BackColor = BgColor;

            lblFooter = new Label();
            lblFooter.AutoSize = true;
            lblFooter.Text = "就绪";
            lblFooter.Font = new Font("Microsoft YaHei UI", 8.5f);
            lblFooter.ForeColor = TextSecondary;
            lblFooter.BackColor = BgColor;
            lblFooter.Location = new Point(2, 3);
            footer.Controls.Add(lblFooter);

            lblLimit = new Label();
            lblLimit.AutoSize = true;
            lblLimit.Text = "仅内存显示，不写文件 · 最多保留最近 2000 条事件";
            lblLimit.Font = new Font("Microsoft YaHei UI", 8.5f);
            lblLimit.ForeColor = TextMuted;
            lblLimit.BackColor = BgColor;
            lblLimit.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblLimit.Location = new Point(800, 3);
            footer.Controls.Add(lblLimit);
            footer.Resize += delegate
            {
                lblLimit.Location = new Point(Math.Max(0, footer.Width - lblLimit.Width - 2), 3);
            };
            return footer;
        }

        private void InitializeGrid()
        {
            grid = new BufferedDataGridView();
            grid.Dock = DockStyle.Fill;
            grid.VirtualMode = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.ReadOnly = true;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.BackgroundColor = GridBackColor;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Color.FromArgb(27, 40, 63);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersHeight = 38;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.RowTemplate.Height = 32;
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle();
            grid.ColumnHeadersDefaultCellStyle.BackColor = SurfaceAltColor;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(203, 213, 225);
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceAltColor;
            grid.DefaultCellStyle = new DataGridViewCellStyle();
            grid.DefaultCellStyle.BackColor = GridBackColor;
            grid.DefaultCellStyle.ForeColor = TextPrimary;
            grid.DefaultCellStyle.Font = new Font("Microsoft YaHei UI", 9f);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(31, 60, 91);
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            grid.DefaultCellStyle.NullValue = "—";
            grid.CellValueNeeded += Grid_CellValueNeeded;
            grid.CellFormatting += Grid_CellFormatting;

            AddColumn("Index", "序号", 56, DataGridViewContentAlignment.MiddleCenter, false, true);
            AddColumn("Time", "时间", 108, DataGridViewContentAlignment.MiddleCenter, false, true);
            AddColumn("Kind", "类型", 94, DataGridViewContentAlignment.MiddleLeft, true, false);
            AddColumn("Event", "事件", 60, DataGridViewContentAlignment.MiddleCenter, false, false);
            AddColumn("Char", "字符", 62, DataGridViewContentAlignment.MiddleCenter, true, false, 11f);
            AddColumn("Action", "处理", 62, DataGridViewContentAlignment.MiddleCenter, true, false);
            AddColumn("Injected", "注入", 48, DataGridViewContentAlignment.MiddleCenter, false, false);
            AddColumn("Process", "前台进程", 148, DataGridViewContentAlignment.MiddleLeft, false, false);
            AddColumn("Window", "前台窗口标题", 260, DataGridViewContentAlignment.MiddleLeft, false, false);

            grid.Columns["Window"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["Window"].MinimumWidth = 230;
            grid.Columns["Window"].Resizable = DataGridViewTriState.True;
            gridCard.Controls.Add(grid);
        }

        private void AddColumn(string name, string headerText, int width, DataGridViewContentAlignment alignment, bool bold, bool mono, float fontSize)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.Name = name;
            column.HeaderText = headerText;
            column.Width = width;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.Resizable = DataGridViewTriState.False;
            column.DefaultCellStyle.Alignment = alignment;
            if (bold)
            {
                column.DefaultCellStyle.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            }
            if (mono)
            {
                column.DefaultCellStyle.Font = new Font("Consolas", 9f);
            }
            if (fontSize > 0f)
            {
                column.DefaultCellStyle.Font = new Font("Microsoft YaHei UI", fontSize, FontStyle.Bold);
            }
            grid.Columns.Add(column);
        }

        private void AddColumn(string name, string headerText, int width, DataGridViewContentAlignment alignment, bool bold, bool mono)
        {
            AddColumn(name, headerText, width, alignment, bold, mono, 0f);
        }

        private void StatusDotPanel_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush brush = new SolidBrush(statusDotColor))
            {
                e.Graphics.FillEllipse(brush, 1, 1, statusDotPanel.Width - 2, statusDotPanel.Height - 2);
            }
        }

        private void Settings_ValueChanged(object sender, EventArgs e)
        {
            if (updatingSettings)
            {
                return;
            }
            updatingSettings = true;
            if (numMin.Value > numMax.Value)
            {
                if (sender == numMin)
                {
                    numMax.Value = numMin.Value;
                }
                else
                {
                    numMin.Value = numMax.Value;
                }
            }
            updatingSettings = false;
            UpdateRateHint();
        }

        private void UpdateRateHint()
        {
            if (lblRateHint == null)
            {
                return;
            }
            double avg = ((double)numMin.Value + (double)numMax.Value) / 2.0;
            double rate = avg > 0 ? 1000.0 / avg : 0.0;
            lblRateHint.Text = string.Format(CultureInfo.InvariantCulture, "目标约 {0:0} 字/秒 · 池：大小写字母 / 数字 / 符号（不含空格）", rate);
        }

        private void ChkMask_CheckedChanged(object sender, EventArgs e)
        {
            maskRealChars = chkMask.Checked;
            if (lastEvent != null)
            {
                ShowRecent(lastEvent);
            }
            if (grid != null)
            {
                grid.Invalidate();
            }
        }

        private void ChkRehook_CheckedChanged(object sender, EventArgs e)
        {
            if (numRehookMs != null)
            {
                numRehookMs.Enabled = chkRehook.Enabled && chkRehook.Checked;
            }
        }

        private void ApplySettingsFromUi()
        {
            decoyMinMs = (int)numMin.Value;
            decoyMaxMs = (int)numMax.Value;
            if (decoyMaxMs < decoyMinMs)
            {
                decoyMaxMs = decoyMinMs;
            }
            maxDelaySlots = (int)numDelay.Value;
            maskRealChars = chkMask.Checked;
            rehookEnabled = chkRehook.Checked;
            rehookIntervalMs = (int)numRehookMs.Value;
        }

        private void SetSettingsEnabled(bool enabled)
        {
            if (numMin != null)
            {
                numMin.Enabled = enabled;
                numMax.Enabled = enabled;
                numDelay.Enabled = enabled;
            }
            if (chkRehook != null)
            {
                chkRehook.Enabled = enabled;
            }
            if (numRehookMs != null)
            {
                numRehookMs.Enabled = enabled && chkRehook != null && chkRehook.Checked;
            }
        }

        private void BtnStart_Click(object sender, EventArgs e)
        {
            if (active || hookThread != null)
            {
                return;
            }
            ApplySettingsFromUi();
            installFailed = false;
            lastInstallError = 0;
            char staleChar;
            while (realQueue.TryDequeue(out staleChar))
            {
            }
            plan.Clear();
            currentHook = null;
            staleHooks.Clear();
            Interlocked.Exchange(ref rehookCount, 0);
            Interlocked.Exchange(ref rehookFailures, 0);
            Interlocked.Exchange(ref lastRehookTicks, 0);
            lastRehookError = 0;
            initialCapsOn = (NativeMethods.GetKeyState((int)NativeMethods.VK_CAPITAL) & 1) != 0;
            initialNumLockOn = (NativeMethods.GetKeyState((int)NativeMethods.VK_NUMLOCK) & 1) != 0;
            hookReadyEvent.Reset();
            hookHandle = IntPtr.Zero;
            hookThreadId = 0;
            hookInstallError = 0;
            hookInstallMs = 0.0;
            hookThread = new Thread(HookThreadProc);
            hookThread.IsBackground = true;
            hookThread.Name = "RandomKeyDecoyHook";
            hookThread.Start();
            bool ready = hookReadyEvent.WaitOne(4000);
            if (!ready || hookHandle == IntPtr.Zero)
            {
                lastInstallError = hookInstallError;
                installFailed = true;
                Thread failedThread = hookThread;
                hookThread = null;
                if (failedThread != null)
                {
                    if (hookThreadId != 0)
                    {
                        NativeMethods.PostThreadMessage(hookThreadId, NativeMethods.WM_APP_STOP, UIntPtr.Zero, IntPtr.Zero);
                    }
                    if (!failedThread.Join(600))
                    {
                        IntPtr h = hookHandle;
                        if (h != IntPtr.Zero)
                        {
                            NativeMethods.UnhookWindowsHookEx(h);
                        }
                    }
                }
                hookHandle = IntPtr.Zero;
                active = false;
                UpdateUiState();
                return;
            }
            lastInstallMs = hookInstallMs;
            everStarted = true;
            startedAt = DateTime.Now;
            active = true;
            smoothedRate = 0.0;
            lastRateTime = rateWatch.Elapsed.TotalSeconds;
            lastRateDecoyChars = Interlocked.Read(ref decoyChars);
            senderThread = new Thread(SenderLoop);
            senderThread.IsBackground = true;
            senderThread.Name = "RandomKeyDecoySender";
            senderThread.Start();
            UpdateUiState();
            UpdateStatsLabel();
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            StopProtection(true);
        }

        private void StopProtection(bool updateUi)
        {
            if (!active && hookThread == null)
            {
                if (updateUi)
                {
                    UpdateUiState();
                }
                return;
            }
            active = false;
            Thread st = senderThread;
            senderThread = null;
            if (st != null)
            {
                st.Join(3000);
            }
            Stopwatch drainWatch = Stopwatch.StartNew();
            while (!plan.IsEmpty && drainWatch.ElapsedMilliseconds < 1500)
            {
                Thread.Sleep(5);
            }
            Thread ht = hookThread;
            hookThread = null;
            if (ht != null)
            {
                uint tid = hookThreadId;
                if (tid != 0)
                {
                    NativeMethods.PostThreadMessage(tid, NativeMethods.WM_APP_STOP, UIntPtr.Zero, IntPtr.Zero);
                }
                if (!ht.Join(2500))
                {
                    IntPtr h = hookHandle;
                    if (h != IntPtr.Zero)
                    {
                        NativeMethods.UnhookWindowsHookEx(h);
                    }
                }
            }
            hookHandle = IntPtr.Zero;
            currentHook = null;
            staleHooks.Clear();
            plan.Clear();
            char staleChar;
            while (realQueue.TryDequeue(out staleChar))
            {
            }
            stoppedAt = DateTime.Now;
            smoothedRate = 0.0;
            if (updateUi)
            {
                UpdateUiState();
                UpdateStatsLabel();
            }
        }

        private void BtnClear_Click(object sender, EventArgs e)
        {
            CapturedEvent stale;
            while (uiQueue.TryDequeue(out stale))
            {
            }
            Array.Clear(eventRing, 0, eventRing.Length);
            ringStart = 0;
            ringCount = 0;
            lastEvent = null;
            Interlocked.Exchange(ref nextSequence, 0);
            Interlocked.Exchange(ref decoyChars, 0);
            Interlocked.Exchange(ref decoyEvents, 0);
            Interlocked.Exchange(ref realChars, 0);
            Interlocked.Exchange(ref realEvents, 0);
            Interlocked.Exchange(ref blockedEvents, 0);
            Interlocked.Exchange(ref passedEvents, 0);
            Interlocked.Exchange(ref untranslatedKeys, 0);
            Interlocked.Exchange(ref sendFailures, 0);
            Interlocked.Exchange(ref rehookCount, 0);
            Interlocked.Exchange(ref rehookFailures, 0);
            Interlocked.Exchange(ref lastRehookTicks, 0);
            lastRehookError = 0;
            smoothedRate = 0.0;
            lastRateTime = rateWatch.Elapsed.TotalSeconds;
            lastRateDecoyChars = 0;
            if (grid != null && grid.IsHandleCreated)
            {
                grid.RowCount = 0;
                grid.Invalidate();
            }
            ResetRecentCard();
            UpdateStatsLabel();
            if (lblFooter != null)
            {
                lblFooter.Text = active ? "记录已清空 · 防护仍在运行" : "记录已清空";
            }
        }

        private sealed class HookSession
        {
            private readonly DecoyForm owner;
            public IntPtr Handle;
            public volatile bool Retired;
            public readonly NativeMethods.LowLevelKeyboardProc Proc;

            public HookSession(DecoyForm owner)
            {
                this.owner = owner;
                Proc = Callback;
            }

            private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
            {
                return owner.HookCallback(this, nCode, wParam, lParam);
            }
        }

        private void HookThreadProc()
        {
            UIntPtr timerId = UIntPtr.Zero;
            try
            {
                hookThreadId = NativeMethods.GetCurrentThreadId();
                NativeMethods.MSG msg;
                NativeMethods.PeekMessage(out msg, IntPtr.Zero, 0, 0, 0);
                ResetHookState();
                staleHooks.Clear();
                Stopwatch installWatch = Stopwatch.StartNew();
                HookSession first = new HookSession(this);
                IntPtr firstHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, first.Proc, NativeMethods.GetModuleHandle(null), 0);
                installWatch.Stop();
                hookInstallMs = installWatch.Elapsed.TotalMilliseconds;
                if (firstHandle == IntPtr.Zero)
                {
                    hookInstallError = Marshal.GetLastWin32Error();
                    hookReadyEvent.Set();
                    return;
                }
                first.Handle = firstHandle;
                currentHook = first;
                hookHandle = firstHandle;
                hookInstallError = 0;
                if (rehookEnabled)
                {
                    timerId = NativeMethods.SetTimer(IntPtr.Zero, UIntPtr.Zero, (uint)rehookIntervalMs, IntPtr.Zero);
                    if (timerId == UIntPtr.Zero)
                    {
                        lastRehookError = Marshal.GetLastWin32Error();
                        Interlocked.Increment(ref rehookFailures);
                    }
                }
                hookReadyEvent.Set();
                while (NativeMethods.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                {
                    if (msg.message == NativeMethods.WM_APP_STOP)
                    {
                        break;
                    }
                    if (msg.message == NativeMethods.WM_TIMER && msg.hwnd == IntPtr.Zero && timerId != UIntPtr.Zero && msg.wParam == timerId)
                    {
                        if (active)
                        {
                            RehookNow();
                        }
                        continue;
                    }
                    NativeMethods.TranslateMessage(ref msg);
                    NativeMethods.DispatchMessage(ref msg);
                }
            }
            catch
            {
                if (hookHandle == IntPtr.Zero)
                {
                    if (hookInstallError == 0)
                    {
                        hookInstallError = Marshal.GetLastWin32Error();
                    }
                    try
                    {
                        hookReadyEvent.Set();
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                if (timerId != UIntPtr.Zero)
                {
                    NativeMethods.KillTimer(IntPtr.Zero, timerId);
                }
                HookSession cur = currentHook;
                currentHook = null;
                IntPtr h = cur != null ? cur.Handle : hookHandle;
                if (h != IntPtr.Zero)
                {
                    NativeMethods.UnhookWindowsHookEx(h);
                }
                for (int i = 0; i < staleHooks.Count; i++)
                {
                    HookSession stale = staleHooks[i];
                    if (stale != null && stale.Handle != IntPtr.Zero)
                    {
                        NativeMethods.UnhookWindowsHookEx(stale.Handle);
                    }
                }
                staleHooks.Clear();
                hookHandle = IntPtr.Zero;
            }
        }

        private void RehookNow()
        {
            Stopwatch sw = Stopwatch.StartNew();
            HookSession next = new HookSession(this);
            IntPtr nextHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, next.Proc, NativeMethods.GetModuleHandle(null), 0);
            if (nextHandle == IntPtr.Zero)
            {
                lastRehookError = Marshal.GetLastWin32Error();
                Interlocked.Increment(ref rehookFailures);
                return;
            }
            next.Handle = nextHandle;
            HookSession old = currentHook;
            currentHook = next;
            hookHandle = nextHandle;
            if (old != null)
            {
                old.Retired = true;
                if (!NativeMethods.UnhookWindowsHookEx(old.Handle))
                {
                    staleHooks.Add(old);
                }
            }
            sw.Stop();
            lastRehookError = 0;
            Interlocked.Exchange(ref lastRehookTicks, sw.ElapsedTicks);
            Interlocked.Increment(ref rehookCount);
        }

        private void ResetHookState()
        {
            lastFgHwnd = IntPtr.Zero;
            lastFgPid = 0;
            lastFgProc = "—";
            lastFgTitle = "";
            lastFgRefreshTick = 0;
            processNameCache.Clear();
            leftShiftDown = IsPhysKeyDown(NativeMethods.VK_LSHIFT);
            rightShiftDown = IsPhysKeyDown(NativeMethods.VK_RSHIFT);
            leftShiftTargetHas = leftShiftDown;
            rightShiftTargetHas = rightShiftDown;
            capsOn = initialCapsOn;
            numLockOn = initialNumLockOn;
            Array.Clear(swallowedKeys, 0, swallowedKeys.Length);
        }

        private static bool IsPhysKeyDown(uint vk)
        {
            return (NativeMethods.GetAsyncKeyState((int)vk) & 0x8000) != 0;
        }

        private void GetForegroundInfo(out IntPtr hwnd, out uint pid, out string proc, out string title)
        {
            IntPtr current = NativeMethods.GetForegroundWindow();
            int tick = Environment.TickCount;
            bool refresh = current != lastFgHwnd || unchecked((uint)(tick - lastFgRefreshTick)) > 500u;
            if (refresh)
            {
                lastFgHwnd = current;
                lastFgRefreshTick = tick;
                lastFgPid = 0;
                if (current != IntPtr.Zero)
                {
                    uint currentPid;
                    NativeMethods.GetWindowThreadProcessId(current, out currentPid);
                    lastFgPid = currentPid;
                    StringBuilder titleBuilder = new StringBuilder(512);
                    NativeMethods.GetWindowText(current, titleBuilder, titleBuilder.Capacity);
                    string rawTitle = titleBuilder.ToString().Replace("\r", " ").Replace("\n", " ");
                    lastFgTitle = string.IsNullOrEmpty(rawTitle) ? "(无标题)" : rawTitle;
                    if (!processNameCache.TryGetValue(currentPid, out lastFgProc))
                    {
                        string name;
                        try
                        {
                            using (Process process = Process.GetProcessById((int)currentPid))
                            {
                                name = process.ProcessName;
                                if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    name += ".exe";
                                }
                            }
                        }
                        catch
                        {
                            name = "未知进程";
                        }
                        lastFgProc = name;
                        processNameCache[currentPid] = name;
                    }
                }
                else
                {
                    lastFgProc = "—";
                    lastFgTitle = "";
                }
            }
            hwnd = lastFgHwnd;
            pid = lastFgPid;
            proc = lastFgProc;
            title = lastFgTitle;
        }

        private bool ShouldPassPhysical()
        {
            IntPtr hwnd;
            uint pid;
            string proc;
            string title;
            GetForegroundInfo(out hwnd, out pid, out proc, out title);
            if (hwnd == IntPtr.Zero || pid == ownPid)
            {
                return true;
            }
            if (IsPhysKeyDown(NativeMethods.VK_CONTROL) || IsPhysKeyDown(NativeMethods.VK_MENU) || IsPhysKeyDown(NativeMethods.VK_LWIN) || IsPhysKeyDown(NativeMethods.VK_RWIN))
            {
                return true;
            }
            return false;
        }

        private static bool IsCharacterVk(uint vk)
        {
            if (vk >= 0x30 && vk <= 0x39)
            {
                return true;
            }
            if (vk >= 0x41 && vk <= 0x5A)
            {
                return true;
            }
            if (vk >= 0x60 && vk <= 0x6F)
            {
                return true;
            }
            if (vk >= 0xBA && vk <= 0xC0)
            {
                return true;
            }
            if (vk >= 0xDB && vk <= 0xDF)
            {
                return true;
            }
            return vk == 0xE2;
        }

        private char TranslateKey(uint vk, uint scanCode)
        {
            IntPtr hwnd;
            uint pid;
            string proc;
            string title;
            GetForegroundInfo(out hwnd, out pid, out proc, out title);
            uint fgPid;
            uint threadId = NativeMethods.GetWindowThreadProcessId(hwnd, out fgPid);
            IntPtr layout = NativeMethods.GetKeyboardLayout(threadId);
            byte[] state = new byte[256];
            if (leftShiftDown)
            {
                state[0x10] = 0x80;
                state[0xA0] = 0x80;
            }
            if (rightShiftDown)
            {
                state[0x10] = 0x80;
                state[0xA1] = 0x80;
            }
            if (capsOn)
            {
                state[0x14] = 0x01;
            }
            if (numLockOn)
            {
                state[0x90] = 0x01;
            }
            StringBuilder buffer = new StringBuilder(8);
            int count = NativeMethods.ToUnicodeEx(vk, scanCode, state, buffer, buffer.Capacity, 0, layout);
            if (count > 0 && buffer.Length > 0)
            {
                char c = buffer[0];
                if (c >= (char)0x21 && c <= (char)0x7E)
                {
                    return c;
                }
            }
            return '\0';
        }

        private bool ProcessPhysicalEvent(NativeMethods.KBDLLHOOKSTRUCT data, bool isDown)
        {
            uint vk = data.vkCode;
            if (vk == NativeMethods.VK_LSHIFT || vk == NativeMethods.VK_RSHIFT || vk == NativeMethods.VK_SHIFT)
            {
                bool isLeft = vk != NativeMethods.VK_RSHIFT;
                if (isDown)
                {
                    if (isLeft)
                    {
                        leftShiftDown = true;
                    }
                    else
                    {
                        rightShiftDown = true;
                    }
                    bool pass = ShouldPassPhysical();
                    if (isLeft)
                    {
                        leftShiftTargetHas = pass;
                    }
                    else
                    {
                        rightShiftTargetHas = pass;
                    }
                    return !pass;
                }
                if (isLeft)
                {
                    leftShiftDown = false;
                }
                else
                {
                    rightShiftDown = false;
                }
                bool had = isLeft ? leftShiftTargetHas : rightShiftTargetHas;
                if (isLeft)
                {
                    leftShiftTargetHas = false;
                }
                else
                {
                    rightShiftTargetHas = false;
                }
                return !had;
            }
            if (vk >= 256)
            {
                return false;
            }
            if (swallowedKeys[vk])
            {
                if (isDown)
                {
                    char repeated = TranslateKey(vk, data.scanCode);
                    if (repeated != '\0')
                    {
                        realQueue.Enqueue(repeated);
                    }
                    else
                    {
                        Interlocked.Increment(ref untranslatedKeys);
                    }
                }
                else
                {
                    swallowedKeys[vk] = false;
                }
                return true;
            }
            if (vk == NativeMethods.VK_CAPITAL)
            {
                if (isDown)
                {
                    capsOn = !capsOn;
                }
                return false;
            }
            if (vk == NativeMethods.VK_NUMLOCK)
            {
                if (isDown)
                {
                    numLockOn = !numLockOn;
                }
                return false;
            }
            if (ShouldPassPhysical())
            {
                return false;
            }
            if (!isDown)
            {
                return false;
            }
            if (!IsCharacterVk(vk))
            {
                return false;
            }
            bool isNumpad = vk >= 0x60 && vk <= 0x6F;
            if (isNumpad && !numLockOn)
            {
                return false;
            }
            swallowedKeys[vk] = true;
            char translated = TranslateKey(vk, data.scanCode);
            if (translated != '\0')
            {
                realQueue.Enqueue(translated);
            }
            else
            {
                Interlocked.Increment(ref untranslatedKeys);
            }
            return true;
        }

        private void HandleOwnEvent(NativeMethods.KBDLLHOOKSTRUCT data, bool isDown, bool allow, ulong token)
        {
            long seq = Interlocked.Increment(ref nextSequence);
            if (allow)
            {
                if (isDown)
                {
                    Interlocked.Increment(ref realChars);
                }
                Interlocked.Increment(ref realEvents);
                Interlocked.Increment(ref passedEvents);
            }
            else
            {
                if (isDown)
                {
                    Interlocked.Increment(ref decoyChars);
                }
                Interlocked.Increment(ref decoyEvents);
                Interlocked.Increment(ref blockedEvents);
            }
            IntPtr hwnd;
            uint pid;
            string proc;
            string title;
            GetForegroundInfo(out hwnd, out pid, out proc, out title);
            CapturedEvent item = new CapturedEvent();
            item.Seq = seq;
            item.Time = DateTime.Now;
            item.IsReal = allow;
            item.IsDown = isDown;
            item.RawChar = (char)(data.scanCode & 0xFFFF);
            item.Token = token;
            item.FgProcess = proc;
            item.FgTitle = title;
            uiQueue.Enqueue(item);
        }

        private IntPtr HookCallback(HookSession session, int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (session.Retired)
            {
                return NativeMethods.CallNextHookEx(session.Handle, nCode, wParam, lParam);
            }
            if (nCode >= 0)
            {
                try
                {
                    NativeMethods.KBDLLHOOKSTRUCT data = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                    int msg = wParam.ToInt32();
                    bool isDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                    ulong token = data.dwExtraInfo.ToUInt64();
                    bool allow;
                    if (plan.TryRemove(token, out allow))
                    {
                        HandleOwnEvent(data, isDown, allow, token);
                        IntPtr nextOwn = NativeMethods.CallNextHookEx(session.Handle, nCode, wParam, lParam);
                        if (allow)
                        {
                            return nextOwn;
                        }
                        return (IntPtr)1;
                    }
                    if (!active)
                    {
                        return NativeMethods.CallNextHookEx(session.Handle, nCode, wParam, lParam);
                    }
                    bool injected = (data.flags & NativeMethods.LLKHF_INJECTED) != 0;
                    bool labPhysical = injected && labPhysicalTag != 0 && token == labPhysicalTag;
                    if (injected && !labPhysical)
                    {
                        return NativeMethods.CallNextHookEx(session.Handle, nCode, wParam, lParam);
                    }
                    bool swallow = ProcessPhysicalEvent(data, isDown);
                    if (swallow)
                    {
                        return (IntPtr)1;
                    }
                    return NativeMethods.CallNextHookEx(session.Handle, nCode, wParam, lParam);
                }
                catch
                {
                }
            }
            return NativeMethods.CallNextHookEx(session.Handle, nCode, wParam, lParam);
        }

        private void SenderLoop()
        {
            NativeMethods.timeBeginPeriod(1);
            try
            {
                Rng64 rng = new Rng64();
                Stopwatch sw = Stopwatch.StartNew();
                double nextSlot = 0.0;
                char? pending = null;
                int pendingSlotsLeft = 0;
                while (active)
                {
                    int minMs = decoyMinMs;
                    int maxMs = decoyMaxMs;
                    int maxDelay = maxDelaySlots;
                    if (maxMs < minMs)
                    {
                        maxMs = minMs;
                    }
                    double interval = (double)minMs + rng.NextDouble() * (double)(maxMs - minMs);
                    nextSlot += interval;
                    WaitUntil(sw, nextSlot);
                    if (!active)
                    {
                        break;
                    }
                    if (!pending.HasValue)
                    {
                        char queuedChar;
                        if (realQueue.TryDequeue(out queuedChar))
                        {
                            pending = queuedChar;
                            pendingSlotsLeft = maxDelay > 0 ? rng.Next(maxDelay + 1) : 0;
                        }
                    }
                    if (pending.HasValue && pendingSlotsLeft <= 0)
                    {
                        char realChar = pending.Value;
                        pending = null;
                        SendOwnChar(rng, realChar, true);
                    }
                    else
                    {
                        if (pending.HasValue)
                        {
                            pendingSlotsLeft--;
                        }
                        int index = rng.Next(DecoyPool.Length);
                        SendOwnChar(rng, DecoyPool[index], false);
                    }
                    double now = sw.Elapsed.TotalMilliseconds;
                    if (now - nextSlot > 40.0)
                    {
                        nextSlot = now;
                    }
                }
            }
            catch
            {
            }
            finally
            {
                NativeMethods.timeEndPeriod(1);
            }
        }

        private void WaitUntil(Stopwatch sw, double targetMs)
        {
            while (active)
            {
                double remaining = targetMs - sw.Elapsed.TotalMilliseconds;
                if (remaining <= 0.0)
                {
                    return;
                }
                if (remaining > 2.0)
                {
                    Thread.Sleep(1);
                }
                else if (remaining > 0.25)
                {
                    Thread.Sleep(0);
                }
                else
                {
                    Thread.SpinWait(30);
                }
            }
        }

        private ulong RegisterToken(Rng64 rng, bool allow)
        {
            while (true)
            {
                ulong token = rng.NextUInt64();
                if (token == 0)
                {
                    continue;
                }
                if (labPhysicalTag != 0 && token == labPhysicalTag)
                {
                    continue;
                }
                if (plan.TryAdd(token, allow))
                {
                    return token;
                }
            }
        }

        private void SendOwnChar(Rng64 rng, char value, bool allow)
        {
            ulong tokenDown = RegisterToken(rng, allow);
            ulong tokenUp = RegisterToken(rng, allow);
            NativeMethods.INPUT[] inputs = new NativeMethods.INPUT[2];
            inputs[0].type = NativeMethods.INPUT_KEYBOARD;
            inputs[0].ki.wVk = 0;
            inputs[0].ki.wScan = (ushort)value;
            inputs[0].ki.dwFlags = NativeMethods.KEYEVENTF_UNICODE;
            inputs[0].ki.time = 0;
            inputs[0].ki.dwExtraInfo = (UIntPtr)tokenDown;
            inputs[1].type = NativeMethods.INPUT_KEYBOARD;
            inputs[1].ki.wVk = 0;
            inputs[1].ki.wScan = (ushort)value;
            inputs[1].ki.dwFlags = NativeMethods.KEYEVENTF_UNICODE | NativeMethods.KEYEVENTF_KEYUP;
            inputs[1].ki.time = 0;
            inputs[1].ki.dwExtraInfo = (UIntPtr)tokenUp;
            uint sent = NativeMethods.SendInput(2, inputs, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
            if (sent != 2)
            {
                bool removed;
                plan.TryRemove(tokenDown, out removed);
                plan.TryRemove(tokenUp, out removed);
                Interlocked.Increment(ref sendFailures);
            }
        }

        private void UiTimer_Tick(object sender, EventArgs e)
        {
            CapturedEvent item;
            bool anyNew = false;
            while (uiQueue.TryDequeue(out item))
            {
                AppendCaptured(item);
                lastEvent = item;
                anyNew = true;
            }
            if (anyNew && grid != null && grid.IsHandleCreated)
            {
                grid.RowCount = ringCount;
                grid.Invalidate();
                ScrollToLatest();
                if (lastEvent != null)
                {
                    ShowRecent(lastEvent);
                }
            }
            UpdateRate();
            UpdateStatsLabel();
            if (active)
            {
                UpdateActiveDetail();
                UpdateActiveFooter();
            }
        }

        private void AppendCaptured(CapturedEvent item)
        {
            if (ringCount < MaxStoredEvents)
            {
                eventRing[(ringStart + ringCount) % MaxStoredEvents] = item;
                ringCount++;
            }
            else
            {
                eventRing[ringStart] = item;
                ringStart = (ringStart + 1) % MaxStoredEvents;
            }
        }

        private CapturedEvent GetEventAt(int index)
        {
            return eventRing[(ringStart + index) % MaxStoredEvents];
        }

        private void UpdateRate()
        {
            long currentDecoyChars = Interlocked.Read(ref decoyChars);
            double now = rateWatch.Elapsed.TotalSeconds;
            if (lastRateTime <= 0.0)
            {
                lastRateTime = now;
                lastRateDecoyChars = currentDecoyChars;
            }
            double elapsed = now - lastRateTime;
            if (elapsed >= 0.25)
            {
                double instant = (double)(currentDecoyChars - lastRateDecoyChars) / elapsed;
                if (instant < 0.0)
                {
                    instant = 0.0;
                }
                if (smoothedRate <= 0.01)
                {
                    smoothedRate = instant;
                }
                else
                {
                    smoothedRate = smoothedRate * 0.55 + instant * 0.45;
                }
                lastRateTime = now;
                lastRateDecoyChars = currentDecoyChars;
            }
            if (!active)
            {
                smoothedRate = 0.0;
            }
        }

        private void UpdateStatsLabel()
        {
            if (lblStats == null)
            {
                return;
            }
            long dc = Interlocked.Read(ref decoyChars);
            long bl = Interlocked.Read(ref blockedEvents);
            long rc = Interlocked.Read(ref realChars);
            long ps = Interlocked.Read(ref passedEvents);
            lblStats.Text = string.Format(CultureInfo.InvariantCulture, "诱饵 {0} 字 / 拦截 {1} 事件 · 真实 {2} 字 / 放行 {3} 事件 · 实测 {4:0} 字/秒", dc, bl, rc, ps, smoothedRate);
        }

        private void UpdateActiveDetail()
        {
            TimeSpan elapsed = DateTime.Now - startedAt;
            lblStatusDetail.Text = string.Format(CultureInfo.InvariantCulture, "安装耗时 {0:0.00} ms · 已运行 {1:00}:{2:00} · 实测 {3:0} 字/秒", lastInstallMs, (int)elapsed.TotalMinutes, elapsed.Seconds, smoothedRate);
        }

        private void UpdateActiveFooter()
        {
            string text = "防护中 · 请切回浏览器密码框输入（Ctrl/Alt/Win、退格、回车、Tab、空格保留物理放行）";
            long untranslated = Interlocked.Read(ref untranslatedKeys);
            long failed = Interlocked.Read(ref sendFailures);
            if (rehookEnabled)
            {
                long rc = Interlocked.Read(ref rehookCount);
                long rf = Interlocked.Read(ref rehookFailures);
                if (rc > 0)
                {
                    double ms = (double)Interlocked.Read(ref lastRehookTicks) * 1000.0 / Stopwatch.Frequency;
                    text += string.Format(CultureInfo.InvariantCulture, " · 重装 {0} 次（最近 {1:0.00} ms）", rc, ms);
                }
                else
                {
                    text += " · 周期重装已启用";
                }
                if (rf > 0)
                {
                    text += " · 重装失败 " + rf + (lastRehookError != 0 ? "（" + lastRehookError + "）" : "");
                }
            }
            if (untranslated > 0)
            {
                text += " · 未识别按键 " + untranslated + "（请用英文键盘布局）";
            }
            if (failed > 0)
            {
                text += " · 发送失败 " + failed;
            }
            lblFooter.Text = text;
        }

        private void ShowRecent(CapturedEvent record)
        {
            bool masked = record.IsReal && maskRealChars;
            string displayChar = masked ? "●" : record.RawChar.ToString();
            lblBigKey.Text = displayChar;
            lblBigKey.Font = displayChar.Length > 8 ? bigFontSmall : bigFont;
            lblBigKey.ForeColor = record.IsReal ? RealColor : DecoyColor;
            string kind = record.IsReal ? "真实重放" : "诱饵注入";
            string action = record.IsReal ? "已放行" : "已拦截";
            string downUp = record.IsDown ? "按下" : "抬起";
            lblEventLine.Text = string.Format("事件 #{0} · {1} · {2} · {3} · injected=True · VK 0xE7", record.Seq, kind, downUp, action);
            lblProcessLine.Text = "前台进程：" + record.FgProcess;
            lblWindowLine.Text = "前台窗口：" + (string.IsNullOrEmpty(record.FgTitle) ? "(无标题)" : record.FgTitle);
        }

        private void ResetRecentCard()
        {
            lblBigKey.Text = "等待事件…";
            lblBigKey.Font = bigFontPlaceholder;
            lblBigKey.ForeColor = TextPrimary;
            lblEventLine.Text = "事件：—　类型：—　处理：—　注入：—";
            lblProcessLine.Text = "前台进程：—";
            lblWindowLine.Text = "前台窗口：—";
        }

        private void Grid_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= ringCount)
            {
                return;
            }
            CapturedEvent rec = GetEventAt(e.RowIndex);
            string columnName = grid.Columns[e.ColumnIndex].Name;
            if (columnName == "Index")
            {
                e.Value = rec.Seq.ToString(CultureInfo.InvariantCulture);
            }
            else if (columnName == "Time")
            {
                e.Value = rec.Time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
            }
            else if (columnName == "Kind")
            {
                e.Value = rec.IsReal ? "真实重放" : "诱饵注入";
            }
            else if (columnName == "Event")
            {
                e.Value = rec.IsDown ? "按下" : "抬起";
            }
            else if (columnName == "Char")
            {
                e.Value = (rec.IsReal && maskRealChars) ? "●" : rec.RawChar.ToString();
            }
            else if (columnName == "Action")
            {
                e.Value = rec.IsReal ? "放行" : "拦截";
            }
            else if (columnName == "Injected")
            {
                e.Value = "是";
            }
            else if (columnName == "Process")
            {
                e.Value = string.IsNullOrEmpty(rec.FgProcess) ? "—" : rec.FgProcess;
            }
            else if (columnName == "Window")
            {
                e.Value = string.IsNullOrEmpty(rec.FgTitle) ? "(无标题)" : rec.FgTitle;
            }
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= ringCount)
            {
                return;
            }
            CapturedEvent rec = GetEventAt(e.RowIndex);
            bool alternate = (e.RowIndex % 2) == 1;
            if (rec.IsReal)
            {
                e.CellStyle.BackColor = alternate ? GridRealAltColor : GridRealColor;
            }
            else
            {
                e.CellStyle.BackColor = alternate ? GridAltColor : GridBackColor;
            }
            e.CellStyle.ForeColor = TextPrimary;
            e.CellStyle.SelectionBackColor = Color.FromArgb(31, 60, 91);
            e.CellStyle.SelectionForeColor = Color.White;
            string columnName = grid.Columns[e.ColumnIndex].Name;
            if (columnName == "Kind" || columnName == "Char" || columnName == "Action")
            {
                e.CellStyle.ForeColor = rec.IsReal ? RealColor : DecoyColor;
            }
            if (columnName == "Injected" || columnName == "Event" || columnName == "Process")
            {
                e.CellStyle.ForeColor = TextSecondary;
            }
        }

        private void ScrollToLatest()
        {
            if (grid == null || !grid.IsHandleCreated || grid.RowCount == 0)
            {
                return;
            }
            try
            {
                int visible = grid.DisplayedRowCount(false);
                if (visible <= 0)
                {
                    visible = 1;
                }
                int first = Math.Max(0, grid.RowCount - visible);
                if (grid.FirstDisplayedScrollingRowIndex != first)
                {
                    grid.FirstDisplayedScrollingRowIndex = first;
                }
                grid.Invalidate();
            }
            catch
            {
            }
        }

        private void UpdateUiState()
        {
            if (active)
            {
                statusDotColor = Color.FromArgb(34, 197, 94);
                lblStatus.Text = "防护中";
                lblStatus.ForeColor = Color.FromArgb(134, 239, 172);
                lblStatusDetail.ForeColor = TextSecondary;
                btnStart.Enabled = false;
                btnStop.Enabled = true;
                SetSettingsEnabled(false);
                lblFooter.Text = "防护中 · 请切回浏览器密码框输入（Ctrl/Alt/Win、退格、回车、Tab、空格保留物理放行）";
                UpdateActiveDetail();
            }
            else if (installFailed)
            {
                statusDotColor = Color.FromArgb(239, 68, 68);
                lblStatus.Text = "安装失败";
                lblStatus.ForeColor = Color.FromArgb(252, 165, 165);
                lblStatusDetail.Text = "Win32 错误码 " + lastInstallError;
                lblStatusDetail.ForeColor = Color.FromArgb(252, 165, 165);
                btnStart.Enabled = true;
                btnStop.Enabled = false;
                SetSettingsEnabled(true);
                lblFooter.Text = "钩子安装失败，请重试或重启程序";
            }
            else if (everStarted)
            {
                statusDotColor = Color.FromArgb(251, 191, 36);
                lblStatus.Text = "已停止";
                lblStatus.ForeColor = Color.FromArgb(253, 230, 138);
                lblStatusDetail.ForeColor = TextSecondary;
                TimeSpan elapsed = stoppedAt >= startedAt ? stoppedAt - startedAt : TimeSpan.Zero;
                if (rehookEnabled)
                {
                    long rc = Interlocked.Read(ref rehookCount);
                    lblStatusDetail.Text = string.Format(CultureInfo.InvariantCulture, "运行 {0:00}:{1:00} · 安装 {2:0.00} ms · 重装 {3} 次", (int)elapsed.TotalMinutes, elapsed.Seconds, lastInstallMs, rc);
                }
                else
                {
                    lblStatusDetail.Text = string.Format(CultureInfo.InvariantCulture, "运行时长 {0:00}:{1:00} · 安装耗时 {2:0.00} ms", (int)elapsed.TotalMinutes, elapsed.Seconds, lastInstallMs);
                }
                btnStart.Enabled = true;
                btnStop.Enabled = false;
                SetSettingsEnabled(true);
                lblFooter.Text = "已停止 · 已恢复直接输入";
            }
            else
            {
                statusDotColor = Color.FromArgb(100, 116, 139);
                lblStatus.Text = "防护未开启";
                lblStatus.ForeColor = TextPrimary;
                lblStatusDetail.Text = "先开启敌方钩子，再点击“开启防护”";
                lblStatusDetail.ForeColor = TextSecondary;
                btnStart.Enabled = true;
                btnStop.Enabled = false;
                SetSettingsEnabled(true);
                lblFooter.Text = "就绪 · 开启防护后，真实字符被截获并与诱饵同构重放，诱饵全部拦截";
            }
            if (statusDotPanel != null)
            {
                statusDotPanel.Invalidate();
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                int dark = 1;
                NativeMethods.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
                NativeMethods.DwmSetWindowAttribute(Handle, 19, ref dark, 4);
            }
            catch
            {
            }
            try
            {
                if (grid != null)
                {
                    NativeMethods.SetWindowTheme(grid.Handle, "DarkMode_Explorer", null);
                }
                if (numMin != null)
                {
                    NativeMethods.SetWindowTheme(numMin.Handle, "DarkMode_Explorer", null);
                    NativeMethods.SetWindowTheme(numMax.Handle, "DarkMode_Explorer", null);
                    NativeMethods.SetWindowTheme(numDelay.Handle, "DarkMode_Explorer", null);
                    NativeMethods.SetWindowTheme(numRehookMs.Handle, "DarkMode_Explorer", null);
                }
            }
            catch
            {
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (uiTimer != null)
            {
                uiTimer.Stop();
                uiTimer.Dispose();
                uiTimer = null;
            }
            StopProtection(false);
            hookReadyEvent.Close();
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new DecoyForm());
        }
    }
}