using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace WorkHourglass
{
    internal static class Schedule
    {
        public static readonly TimeSpan ShowStart = new TimeSpan(9, 30, 0);
        public static readonly TimeSpan AutoClose = new TimeSpan(19, 30, 0);
        public static readonly TimeSpan WorkStart = new TimeSpan(10, 0, 0);
        public static readonly TimeSpan LunchStart = new TimeSpan(12, 0, 0);
        public static readonly TimeSpan LunchEnd = new TimeSpan(13, 0, 0);
        public static readonly TimeSpan WorkEnd = new TimeSpan(19, 0, 0);

        public static double TotalWorkSeconds
        {
            get
            {
                return ((LunchStart - WorkStart) + (WorkEnd - LunchEnd)).TotalSeconds;
            }
        }

        // Official Chinese public holiday schedules.
        // 2026: https://www.gov.cn/gongbao/2025/issue_12406/202511/content_7048922.html
        // 2027: https://www.gov.cn/zhengce/content/202611/content_7085101.htm
        // Update these tables when the State Council publishes the next year's schedule.
        private static readonly HashSet<DateTime> Holidays = BuildHolidays();
        private static readonly HashSet<DateTime> MakeupWorkdays = BuildMakeupWorkdays();

        public static bool IsWeekend(DateTime value)
        {
            return value.DayOfWeek == DayOfWeek.Saturday || value.DayOfWeek == DayOfWeek.Sunday;
        }

        public static bool IsHoliday(DateTime value)
        {
            return Holidays.Contains(value.Date);
        }

        public static bool IsMakeupWorkday(DateTime value)
        {
            return MakeupWorkdays.Contains(value.Date);
        }

        public static bool IsWorkday(DateTime value)
        {
            DateTime date = value.Date;
            if (MakeupWorkdays.Contains(date))
            {
                return true;
            }
            if (Holidays.Contains(date))
            {
                return false;
            }
            return !IsWeekend(date);
        }

        private static HashSet<DateTime> BuildHolidays()
        {
            HashSet<DateTime> set = new HashSet<DateTime>();
            // 2026
            AddDays(set, 2026, 1, 1, 3);
            AddDays(set, 2026, 2, 15, 23);
            AddDays(set, 2026, 4, 4, 6);
            AddDays(set, 2026, 5, 1, 5);
            AddDays(set, 2026, 6, 19, 21);
            AddDays(set, 2026, 9, 25, 27);
            AddDays(set, 2026, 10, 1, 7);
            // 2027
            AddDays(set, 2027, 1, 1, 3);
            AddDays(set, 2027, 2, 5, 13);
            AddDays(set, 2027, 4, 3, 5);
            AddDays(set, 2027, 5, 1, 5);
            AddDays(set, 2027, 6, 9, 9);
            AddDays(set, 2027, 9, 15, 15);
            AddDays(set, 2027, 10, 1, 7);
            return set;
        }

        private static HashSet<DateTime> BuildMakeupWorkdays()
        {
            HashSet<DateTime> set = new HashSet<DateTime>();
            // 2026
            AddDays(set, 2026, 1, 4, 4);
            AddDays(set, 2026, 2, 14, 14);
            AddDays(set, 2026, 2, 28, 28);
            AddDays(set, 2026, 5, 9, 9);
            AddDays(set, 2026, 9, 20, 20);
            AddDays(set, 2026, 10, 10, 10);
            // 2027
            AddDays(set, 2027, 1, 31, 31);
            AddDays(set, 2027, 2, 14, 14);
            AddDays(set, 2027, 5, 8, 8);
            AddDays(set, 2027, 9, 26, 26);
            AddDays(set, 2027, 10, 9, 9);
            return set;
        }

        private static void AddDays(HashSet<DateTime> set, int year, int month, int firstDay, int lastDay)
        {
            for (int day = firstDay; day <= lastDay; day++)
            {
                set.Add(new DateTime(year, month, day));
            }
        }
    }

    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            bool preview = false;
            DateTime previewBase = DateTime.MinValue;
            Stopwatch previewClock = null;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg == "--preview" || arg == "-p")
                {
                    preview = true;
                    string value = "16:00";
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                    {
                        value = args[++i];
                    }

                    DateTime parsed;
                    if (!DateTime.TryParseExact(
                        value,
                        new string[] { "H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss" },
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out parsed))
                    {
                        MessageBox.Show(
                            "预览时间格式示例：--preview 16:07",
                            "今日工时",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        return;
                    }

                    previewBase = DateTime.Today.Add(parsed.TimeOfDay);
                    previewClock = Stopwatch.StartNew();
                }
                else if (arg == "--help" || arg == "-h" || arg == "/?")
                {
                    MessageBox.Show(
                        "今日工时\n\n" +
                        "用法：\n" +
                        "  WorkHourglass.exe                  按每日计划显示\n" +
                        "  WorkHourglass.exe --preview 16:07  预览任意时刻的状态\n\n" +
                        "正式运行：工作日 9:30 显示，19:30 自动退出；周末和法定节假日隐藏，调休补班日正常显示。",
                        "今日工时",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }
            }

            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }

            Mutex mutex = null;
            if (!preview)
            {
                bool createdNew;
                mutex = new Mutex(true, "Local\\WorkHourglass.SingleInstance", out createdNew);
                if (!createdNew)
                {
                    mutex.Dispose();
                    return;
                }

                DateTime now = DateTime.Now;
                if (!Schedule.IsWorkday(now.Date) ||
                    now.TimeOfDay < Schedule.ShowStart ||
                    now.TimeOfDay >= Schedule.AutoClose)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    mutex.Dispose();
                    return;
                }
            }

            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                scale = g.DpiX / 96f;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                Application.Run(new HourglassForm(scale, preview, previewBase, previewClock));
            }
            finally
            {
                if (mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    mutex.Dispose();
                }
            }
        }
    }

    internal sealed class HourglassForm : Form
    {
        private const float CardW = 380f;
        private const float CardH = 232f;
        private const float TabW = 54f;
        private const float TabH = 54f;
        private const int HotkeyId = 0x4847;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;
        private const int HotkeyDisplaySeconds = 15;
        private const int HoverExpandDelayMs = 120;
        private const int AutoCollapseDelayMs = 700;
        private const int RippleFrameMs = 50;
        private const double RippleLifetimeSeconds = 1.0;
        private const int RippleMaxCount = 3;
        private const float RippleMinDistance = 38f;
        private const double RippleMinIntervalSeconds = 0.12;

        private static readonly Color Bg = Color.FromArgb(22, 37, 31);
        private static readonly Color BgTop = Color.FromArgb(27, 47, 39);
        private static readonly Color Border = Color.FromArgb(48, 72, 58);
        private static readonly Color TextPrimary = Color.FromArgb(247, 243, 233);
        private static readonly Color TextMuted = Color.FromArgb(170, 191, 179);
        private static readonly Color Accent = Color.FromArgb(231, 184, 102);
        private static readonly Color AccentLight = Color.FromArgb(243, 213, 146);
        private static readonly Color BreakAccent = Color.FromArgb(143, 196, 214);
        private static readonly Color BreakAccentLight = Color.FromArgb(181, 218, 231);
        private static readonly Color Track = Color.FromArgb(38, 58, 49);
        private static readonly Color IconBg = Color.FromArgb(31, 51, 41);
        private static readonly Color IconBorder = Color.FromArgb(48, 72, 58);
        private static readonly Color PillWorkBg = Color.FromArgb(59, 51, 32);
        private static readonly Color PillWorkFg = Color.FromArgb(231, 184, 102);
        private static readonly Color PillBreakBg = Color.FromArgb(31, 49, 58);
        private static readonly Color PillBreakFg = Color.FromArgb(166, 205, 224);
        private static readonly Color PillBreakDot = Color.FromArgb(126, 184, 210);
        private static readonly Color PillIdleBg = Color.FromArgb(33, 52, 43);
        private static readonly Color PillIdleFg = Color.FromArgb(184, 206, 193);
        private static readonly Color PillIdleDot = Color.FromArgb(143, 179, 160);

        private readonly float _scale;
        private readonly bool _preview;
        private readonly DateTime _previewBase;
        private readonly Stopwatch _previewClock;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly System.Windows.Forms.Timer _hoverTimer;
        private readonly System.Windows.Forms.Timer _rippleTimer;
        private readonly Stopwatch _rippleClock = Stopwatch.StartNew();
        private readonly List<Ripple> _ripples = new List<Ripple>();
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _toggleItem;
        private readonly ToolStripMenuItem _showForAWhileItem;
        private readonly ToolStripMenuItem _copyItem;
        private readonly ToolStripMenuItem _copyPeriodItem;
        private readonly ToolStripMenuItem _topMostItem;
        private readonly ToolStripMenuItem _reminderItem;
        private readonly ToolStripMenuItem _stretchItem;
        private readonly ToolTip _tip;
        private readonly Icon _appIcon;
        private readonly string _settingsFile;
        private readonly string _remindersFile;
        private readonly string _stretchFile;
        private readonly HashSet<string> _notifiedKeys = new HashSet<string>();
        private readonly Font _fontTitle;
        private readonly Font _fontSubtitle;
        private readonly Font _fontLabel;
        private readonly Font _fontBig;
        private readonly Font _fontPercent;
        private readonly Font _fontPercentLabel;
        private readonly Font _fontBottom;
        private readonly Font _fontWeekly;
        private readonly Font _fontPill;
        private readonly StringFormat _sfLeft;
        private readonly StringFormat _sfRight;
        private readonly StringFormat _sfCenter;
        private readonly StringFormat _sfMiddle;

        private bool _nativeRounded;
        private bool _dragging;
        private bool _expanded;
        private bool _hovered;
        private bool _menuOpen;
        private bool _remindersEnabled = true;
        private bool _stretchEnabled = false;
        private bool _hotkeyRegistered;
        private string _hotkeyText = string.Empty;
        private Point _dragMouseStart;
        private Point _dragWindowStart;
        private Point _anchor;
        private DateTime _collapseAt = DateTime.MaxValue;
        private DateTime _holdUntil = DateTime.MinValue;
        private string _lastTrayText;
        private DateTime _lastRenderedMinute = DateTime.MinValue;
        private double _lastRippleSpawn = -10.0;
        private PointF _lastRipplePoint;
        private bool _hasLastRipple;
        private Bitmap _contentCache;
        private DateTime _contentCacheMinute = DateTime.MinValue;
        private Size _contentCacheSize;
        private Bitmap _backgroundCache;
        private Size _backgroundCacheSize;

        private sealed class Ripple
        {
            public float X;
            public float Y;
            public double Start;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public HourglassForm(float scale, bool preview, DateTime previewBase, Stopwatch previewClock)
        {
            _scale = scale;
            _preview = preview;
            _previewBase = previewBase;
            _previewClock = previewClock;
            _settingsFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WorkHourglass",
                "window.txt");
            _remindersFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WorkHourglass",
                "reminders.txt");
            try
            {
                if (File.Exists(_remindersFile) && File.ReadAllText(_remindersFile).Trim() == "0")
                {
                    _remindersEnabled = false;
                }
            }
            catch
            {
            }

            _stretchFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WorkHourglass",
                "stretch.txt");
            try
            {
                if (File.Exists(_stretchFile) && File.ReadAllText(_stretchFile).Trim() == "1")
                {
                    _stretchEnabled = true;
                }
            }
            catch
            {
            }

            string fontFamily = PickFontFamily();
            string labelFamily = PickLabelFontFamily(fontFamily);
            _fontTitle = MakeFont(fontFamily, 15f, FontStyle.Bold);
            _fontSubtitle = MakeFont(labelFamily, 12.5f, FontStyle.Regular);
            _fontLabel = MakeFont(fontFamily, 13f, FontStyle.Bold);
            _fontBig = MakeFont(fontFamily, 38f, FontStyle.Bold);
            _fontPercent = MakeFont(fontFamily, 30f, FontStyle.Bold);
            _fontPercentLabel = MakeFont(fontFamily, 13f, FontStyle.Bold);
            _fontBottom = MakeFont(labelFamily, 12.5f, FontStyle.Regular);
            _fontWeekly = MakeFont(fontFamily, 13f, FontStyle.Bold);
            _fontPill = MakeFont(fontFamily, 12f, FontStyle.Bold);

            _sfLeft = new StringFormat(StringFormat.GenericTypographic);
            _sfLeft.Alignment = StringAlignment.Near;
            _sfLeft.LineAlignment = StringAlignment.Near;
            _sfLeft.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;

            _sfRight = new StringFormat(StringFormat.GenericTypographic);
            _sfRight.Alignment = StringAlignment.Far;
            _sfRight.LineAlignment = StringAlignment.Near;
            _sfRight.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;

            _sfCenter = new StringFormat(StringFormat.GenericTypographic);
            _sfCenter.Alignment = StringAlignment.Center;
            _sfCenter.LineAlignment = StringAlignment.Near;
            _sfCenter.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;

            _sfMiddle = new StringFormat(StringFormat.GenericTypographic);
            _sfMiddle.Alignment = StringAlignment.Center;
            _sfMiddle.LineAlignment = StringAlignment.Center;
            _sfMiddle.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            MinimumSize = new Size(1, 1);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "今日工时";
            BackColor = Bg;
            DoubleBuffered = true;
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            ClientSize = CollapsedSize;

            try
            {
                _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                _appIcon = null;
            }
            Icon = _appIcon ?? SystemIcons.Application;

            InitializeAnchor();
            ApplyModeBounds(false);

            _menu = new ContextMenuStrip();
            _toggleItem = new ToolStripMenuItem("隐藏到托盘");
            _showForAWhileItem = new ToolStripMenuItem("显示 15 秒");
            _copyItem = new ToolStripMenuItem("复制今日摘要");
            _copyPeriodItem = new ToolStripMenuItem("复制本周/本月摘要");
            _topMostItem = new ToolStripMenuItem("始终置顶");
            _topMostItem.CheckOnClick = true;
            _topMostItem.Checked = true;
            _reminderItem = new ToolStripMenuItem("关键节点提醒：开");
            _stretchItem = new ToolStripMenuItem("久坐提醒：关");
            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            _menu.Items.Add(_toggleItem);
            _menu.Items.Add(_showForAWhileItem);
            _menu.Items.Add(_copyItem);
            _menu.Items.Add(_copyPeriodItem);
            _menu.Items.Add(_topMostItem);
            _menu.Items.Add(_reminderItem);
            _menu.Items.Add(_stretchItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(exitItem);
            _menu.Opening += delegate
            {
                _menuOpen = true;
                _collapseAt = DateTime.MaxValue;
                _toggleItem.Text = Visible ? "隐藏到托盘" : "显示窗口";
                _showForAWhileItem.Text = string.IsNullOrEmpty(_hotkeyText)
                    ? "显示 15 秒"
                    : "显示 15 秒（" + _hotkeyText + "）";
                _topMostItem.Checked = TopMost;
                _reminderItem.Text = _remindersEnabled ? "关键节点提醒：开" : "关键节点提醒：关";
                _stretchItem.Text = _stretchEnabled ? "久坐提醒：开（每 60 分钟）" : "久坐提醒：关（每 60 分钟）";
            };
            _menu.Closed += delegate
            {
                _menuOpen = false;
                if (_expanded && !_hovered)
                {
                    ScheduleCollapse();
                }
            };
            _toggleItem.Click += delegate { ToggleVisible(); };
            _showForAWhileItem.Click += delegate { ShowForAWhile(); };
            _copyItem.Click += delegate { CopySummary(); };
            _copyPeriodItem.Click += delegate { CopyPeriodSummary(); };
            _topMostItem.Click += delegate
            {
                TopMost = _topMostItem.Checked;
                if (TopMost)
                {
                    BringToFront();
                }
            };
            _reminderItem.Click += delegate
            {
                _remindersEnabled = !_remindersEnabled;
                _reminderItem.Text = _remindersEnabled ? "关键节点提醒：开" : "关键节点提醒：关";
                SaveReminders();
            };
            _stretchItem.Click += delegate
            {
                _stretchEnabled = !_stretchEnabled;
                _stretchItem.Text = _stretchEnabled ? "久坐提醒：开（每 60 分钟）" : "久坐提醒：关（每 60 分钟）";
                SaveStretch();
            };
            exitItem.Click += delegate { ExitApplication(); };
            ContextMenuStrip = _menu;

            _tray = new NotifyIcon();
            _tray.Icon = Icon;
            _tray.Text = "今日工时";
            _tray.Visible = true;
            _tray.ContextMenuStrip = _menu;
            _tray.DoubleClick += delegate { ShowWindow(); };

            _tip = new ToolTip();
            _tip.InitialDelay = 1000;
            _tip.AutoPopDelay = 5000;
            _tip.ReshowDelay = 200;
            _tip.SetToolTip(this, "悬停展开 · 拖动移动 · Ctrl+Alt+H 显示 15 秒");

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 1000;
            _timer.Tick += OnTick;

            _hoverTimer = new System.Windows.Forms.Timer();
            _hoverTimer.Interval = HoverExpandDelayMs;
            _hoverTimer.Tick += delegate
            {
                _hoverTimer.Stop();
                if (_hovered && !_expanded)
                {
                    Expand();
                }
            };

            _rippleTimer = new System.Windows.Forms.Timer();
            _rippleTimer.Interval = RippleFrameMs;
            _rippleTimer.Tick += OnRippleTick;

            Shown += delegate
            {
                _timer.Start();
                DateTime now = Now;
                _lastRenderedMinute = TruncateToMinute(now);
                UpdateTrayText(now);
                Invalidate();
            };
            MouseDown += OnFormMouseDown;
            MouseMove += OnFormMouseMove;
            MouseUp += OnFormMouseUp;
            MouseEnter += OnFormMouseEnter;
            MouseLeave += OnFormMouseLeave;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    if (_expanded)
                    {
                        Collapse();
                    }
                    else
                    {
                        HideToTray();
                    }
                }
            };
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        private DateTime Now
        {
            get
            {
                if (_preview && _previewClock != null)
                {
                    return _previewBase + _previewClock.Elapsed;
                }
                return DateTime.Now;
            }
        }

        private static string PickFontFamily()
        {
            string[] candidates = new string[] { "Noto Sans SC", "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI", "Arial" };
            foreach (string name in candidates)
            {
                try
                {
                    using (Font f = new Font(name, 12f))
                    {
                        if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))
                        {
                            return name;
                        }
                    }
                }
                catch
                {
                }
            }
            return FontFamily.GenericSansSerif.Name;
        }

        private static string PickLabelFontFamily(string fallback)
        {
            string[] candidates = new string[] { "Noto Sans SC Medium", "Noto Sans SC", fallback };
            foreach (string name in candidates)
            {
                try
                {
                    using (Font f = new Font(name, 12f))
                    {
                        if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))
                        {
                            return name;
                        }
                    }
                }
                catch
                {
                }
            }
            return fallback;
        }

        private Font MakeFont(string family, float logicalPixels, FontStyle style)
        {
            return new Font(family, logicalPixels * _scale, style, GraphicsUnit.Pixel);
        }

        private float S(float value)
        {
            return value * _scale;
        }

        private RectangleF R(float x, float y, float width, float height)
        {
            return new RectangleF(x * _scale, y * _scale, width * _scale, height * _scale);
        }

        private static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            float diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            GraphicsPath path = new GraphicsPath();
            if (diameter <= 0.1f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180f, 90f);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270f, 90f);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private Size ExpandedSize
        {
            get { return new Size((int)Math.Round(S(CardW)), (int)Math.Round(S(CardH))); }
        }

        private Size CollapsedSize
        {
            get { return new Size((int)Math.Round(S(TabW)), (int)Math.Round(S(TabH))); }
        }

        private float CornerRadius
        {
            get
            {
                if (_nativeRounded)
                {
                    return 8f;
                }
                return _expanded ? 12f : 16f;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                if (Environment.OSVersion.Version.Build >= 22000)
                {
                    int preference = 2;
                    if (DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int)) == 0)
                    {
                        _nativeRounded = true;
                    }
                }
            }
            catch
            {
            }

            UpdateRegion();
            RegisterHotkeys();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_hotkeyRegistered)
            {
                try
                {
                    UnregisterHotKey(Handle, HotkeyId);
                }
                catch
                {
                }
                _hotkeyRegistered = false;
            }
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                long id = m.WParam.ToInt64();
                if (id == HotkeyId)
                {
                    ShowForAWhile();
                    return;
                }
            }
            base.WndProc(ref m);
        }

        private void RegisterHotkeys()
        {
            _hotkeyRegistered = false;
            _hotkeyText = string.Empty;
            uint modifiers = MOD_CONTROL | MOD_ALT | MOD_NOREPEAT;

            if (RegisterHotKey(Handle, HotkeyId, modifiers, (uint)Keys.H))
            {
                _hotkeyRegistered = true;
                _hotkeyText = "Ctrl+Alt+H";
            }
            else if (RegisterHotKey(Handle, HotkeyId, modifiers | MOD_SHIFT, (uint)Keys.H))
            {
                _hotkeyRegistered = true;
                _hotkeyText = "Ctrl+Alt+Shift+H";
            }

            if (_showForAWhileItem != null)
            {
                _showForAWhileItem.Text = string.IsNullOrEmpty(_hotkeyText)
                    ? "显示 15 秒"
                    : "显示 15 秒（" + _hotkeyText + "）";
            }
            if (_tip != null)
            {
                _tip.SetToolTip(
                    this,
                    string.IsNullOrEmpty(_hotkeyText)
                        ? "悬停展开 · 拖动移动 · 右键菜单"
                        : "悬停展开 · 拖动移动 · " + _hotkeyText + " 显示 15 秒");
            }
        }

        private void UpdateRegion()
        {
            if (!IsHandleCreated)
            {
                return;
            }
            if (_nativeRounded)
            {
                Region = null;
                return;
            }
            using (GraphicsPath path = RoundRect(new RectangleF(0f, 0f, Width, Height), S(CornerRadius)))
            {
                Region = new Region(path);
            }
        }

        private void InitializeAnchor()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Point saved;
            if (TryLoadPosition(out saved))
            {
                Point candidate = new Point(saved.X + ExpandedSize.Width, saved.Y);
                Rectangle proposed = new Rectangle(
                    candidate.X - ExpandedSize.Width,
                    candidate.Y,
                    ExpandedSize.Width,
                    ExpandedSize.Height);
                foreach (Screen screen in Screen.AllScreens)
                {
                    Rectangle visible = Rectangle.Intersect(proposed, screen.WorkingArea);
                    if (visible.Width >= (int)S(100f) && visible.Height >= (int)S(80f))
                    {
                        _anchor = ClampAnchor(candidate);
                        return;
                    }
                }
            }

            _anchor = new Point(
                area.Right - (int)Math.Round(S(24f)),
                area.Top + (int)Math.Round(S(24f)));
        }

        private Point ClampAnchor(Point anchor)
        {
            Size size = ExpandedSize;
            Rectangle proposed = new Rectangle(anchor.X - size.Width, anchor.Y, size.Width, size.Height);
            Screen target = Screen.PrimaryScreen;
            int best = -1;
            foreach (Screen screen in Screen.AllScreens)
            {
                Rectangle visible = Rectangle.Intersect(proposed, screen.WorkingArea);
                int area = visible.Width * visible.Height;
                if (area > best)
                {
                    best = area;
                    target = screen;
                }
            }

            Rectangle wa = target.WorkingArea;
            int margin = (int)Math.Round(S(8f));
            int minX = wa.Left + size.Width + margin;
            int maxX = wa.Right - margin;
            int x = minX <= maxX ? Math.Min(Math.Max(anchor.X, minX), maxX) : wa.Right - margin;
            int minY = wa.Top + margin;
            int maxY = wa.Bottom - size.Height - margin;
            int y = minY <= maxY ? Math.Min(Math.Max(anchor.Y, minY), maxY) : wa.Top;
            return new Point(x, y);
        }

        private void ApplyModeBounds(bool expanded)
        {
            _expanded = expanded;
            Size size = expanded ? ExpandedSize : CollapsedSize;
            Bounds = new Rectangle(_anchor.X - size.Width, _anchor.Y, size.Width, size.Height);
            UpdateRegion();
            Invalidate();
        }

        private void Expand()
        {
            if (_expanded)
            {
                return;
            }
            ApplyModeBounds(true);
            _collapseAt = _hovered ? DateTime.MaxValue : DateTime.Now.AddSeconds(HotkeyDisplaySeconds);
            if (_hovered)
            {
                SpawnRipple(PointToClient(Cursor.Position), true);
            }
        }

        private void Collapse()
        {
            if (!_expanded)
            {
                return;
            }
            _hoverTimer.Stop();
            ClearRipples();
            _holdUntil = DateTime.MinValue;
            _collapseAt = DateTime.MaxValue;
            ApplyModeBounds(false);
        }

        private void ScheduleCollapse()
        {
            if (!_expanded)
            {
                return;
            }
            DateTime due = DateTime.Now.AddMilliseconds(AutoCollapseDelayMs);
            if (_holdUntil > due)
            {
                due = _holdUntil;
            }
            _collapseAt = due;
        }

        private void ClearRipples()
        {
            if (_rippleTimer != null)
            {
                _rippleTimer.Stop();
            }
            _ripples.Clear();
            _hasLastRipple = false;
            _lastRipplePoint = PointF.Empty;
            _lastRippleSpawn = -10.0;
        }

        private void SpawnRipple(Point clientPoint, bool force)
        {
            if (!_expanded)
            {
                return;
            }

            float x = clientPoint.X / _scale;
            float y = clientPoint.Y / _scale;
            if (x < 0f || x > CardW || y < 0f || y > CardH)
            {
                return;
            }

            double now = _rippleClock.Elapsed.TotalSeconds;
            if (!force)
            {
                if (now - _lastRippleSpawn < RippleMinIntervalSeconds)
                {
                    return;
                }
                if (_hasLastRipple)
                {
                    float dx = x - _lastRipplePoint.X;
                    float dy = y - _lastRipplePoint.Y;
                    if (dx * dx + dy * dy < RippleMinDistance * RippleMinDistance)
                    {
                        return;
                    }
                }
            }

            _lastRippleSpawn = now;
            _lastRipplePoint = new PointF(x, y);
            _hasLastRipple = true;
            _ripples.Add(new Ripple { X = x, Y = y, Start = now });
            while (_ripples.Count > RippleMaxCount)
            {
                _ripples.RemoveAt(0);
            }
            if (!_rippleTimer.Enabled)
            {
                _rippleTimer.Start();
            }
            Invalidate();
        }

        private void OnRippleTick(object sender, EventArgs e)
        {
            double now = _rippleClock.Elapsed.TotalSeconds;
            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                if (now - _ripples[i].Start >= RippleLifetimeSeconds)
                {
                    _ripples.RemoveAt(i);
                }
            }
            if (_ripples.Count == 0)
            {
                _rippleTimer.Stop();
            }
            Invalidate();
        }

        private void DrawRipples(Graphics g)
        {
            if (_ripples.Count == 0)
            {
                return;
            }

            double now = _rippleClock.Elapsed.TotalSeconds;
            for (int i = 0; i < _ripples.Count; i++)
            {
                Ripple ripple = _ripples[i];
                double age = now - ripple.Start;
                if (age < 0.0 || age >= RippleLifetimeSeconds)
                {
                    continue;
                }

                float progress = (float)(age / RippleLifetimeSeconds);
                int centerAlpha = (int)(42f * (1f - progress));
                if (centerAlpha > 0)
                {
                    using (SolidBrush center = new SolidBrush(Color.FromArgb(centerAlpha, 174, 228, 214)))
                    {
                        g.FillEllipse(center, S(ripple.X - 3f), S(ripple.Y - 3f), S(6f), S(6f));
                    }
                }

                for (int ring = 0; ring < 3; ring++)
                {
                    float ringProgress = progress - ring * 0.14f;
                    if (ringProgress <= 0f || ringProgress >= 1f)
                    {
                        continue;
                    }
                    float radius = 8f + 58f * ringProgress;
                    int alpha = (int)(82f * (1f - ringProgress) * (ring == 0 ? 1f : 0.55f));
                    if (alpha < 4)
                    {
                        continue;
                    }
                    using (Pen pen = new Pen(
                        Color.FromArgb(alpha, 150, 214, 198),
                        Math.Max(1f, S(1.4f))))
                    {
                        g.DrawEllipse(
                            pen,
                            S(ripple.X - radius),
                            S(ripple.Y - radius),
                            S(radius * 2f),
                            S(radius * 2f));
                    }
                }
            }
        }

        private bool TryLoadPosition(out Point point)
        {
            point = Point.Empty;
            try
            {
                if (!File.Exists(_settingsFile))
                {
                    return false;
                }
                string text = File.ReadAllText(_settingsFile).Trim();
                string[] parts = text.Split(',');
                if (parts.Length != 2)
                {
                    return false;
                }
                int x;
                int y;
                if (int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) &&
                    int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y))
                {
                    point = new Point(x, y);
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private void SavePosition()
        {
            try
            {
                string directory = Path.GetDirectoryName(_settingsFile);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                int x = _anchor.X - ExpandedSize.Width;
                int y = _anchor.Y;
                File.WriteAllText(
                    _settingsFile,
                    x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture));
            }
            catch
            {
            }
        }

        private void SaveReminders()
        {
            try
            {
                string directory = Path.GetDirectoryName(_remindersFile);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                File.WriteAllText(_remindersFile, _remindersEnabled ? "1" : "0");
            }
            catch
            {
            }
        }

        private void SaveStretch()
        {
            try
            {
                string directory = Path.GetDirectoryName(_stretchFile);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                File.WriteAllText(_stretchFile, _stretchEnabled ? "1" : "0");
            }
            catch
            {
            }
        }

        private void CheckReminders(DateTime now)
        {
            if (!_remindersEnabled)
            {
                return;
            }

            string message = null;
            TimeSpan lunchWarning = Schedule.LunchStart - TimeSpan.FromMinutes(5);
            TimeSpan endWarning30 = Schedule.WorkEnd - TimeSpan.FromMinutes(30);
            TimeSpan endWarning10 = Schedule.WorkEnd - TimeSpan.FromMinutes(10);
            if (now.Hour == lunchWarning.Hours && now.Minute == lunchWarning.Minutes)
            {
                message = "还有 5 分钟午休。";
            }
            else if (now.Hour == Schedule.LunchStart.Hours && now.Minute == Schedule.LunchStart.Minutes)
            {
                message = "午休开始，下午 " + TimeText(Schedule.LunchEnd) + " 继续。";
            }
            else if (now.Hour == Schedule.LunchEnd.Hours && now.Minute == Schedule.LunchEnd.Minutes)
            {
                message = "午休结束，下午工作开始。";
            }
            else if (now.Hour == endWarning30.Hours && now.Minute == endWarning30.Minutes)
            {
                message = "还有 30 分钟下班。";
            }
            else if (now.Hour == endWarning10.Hours && now.Minute == endWarning10.Minutes)
            {
                message = "还有 10 分钟下班。";
            }
            else if (now.Hour == Schedule.WorkEnd.Hours && now.Minute == Schedule.WorkEnd.Minutes)
            {
                string weekly = FormatHours(WeeklyWorkSeconds(now)) + " / " +
                    FormatHours(5.0 * Schedule.TotalWorkSeconds) + " 小时";
                message = "今日 8 小时已完成，辛苦了。本周 " + weekly + "。";
                if (now.DayOfWeek == DayOfWeek.Friday)
                {
                    message += "周末愉快。";
                }
            }

            if (message == null)
            {
                return;
            }

            string key = now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
            if (!_notifiedKeys.Add(key))
            {
                return;
            }

            try
            {
                _tray.ShowBalloonTip(4000, "今日工时", message, ToolTipIcon.Info);
            }
            catch
            {
            }
        }

        private void CheckStretch(DateTime now)
        {
            if (!_stretchEnabled || !IsStretchMinute(now))
            {
                return;
            }

            string key = "stretch-" + now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
            if (!_notifiedKeys.Add(key))
            {
                return;
            }

            try
            {
                _tray.ShowBalloonTip(4000, "今日工时", "已工作 1 小时，起来活动 2 分钟，喝口水。", ToolTipIcon.Info);
            }
            catch
            {
            }
        }

        private static bool IsStretchMinute(DateTime now)
        {
            TimeSpan time = now.TimeOfDay;
            return IsStretchInSegment(time, Schedule.WorkStart, Schedule.LunchStart) ||
                IsStretchInSegment(time, Schedule.LunchEnd, Schedule.WorkEnd);
        }

        private static bool IsStretchInSegment(TimeSpan time, TimeSpan segmentStart, TimeSpan segmentEnd)
        {
            TimeSpan offset = time - segmentStart;
            if (offset <= TimeSpan.Zero)
            {
                return false;
            }
            int minutes = (int)Math.Floor(offset.TotalMinutes);
            int segmentMinutes = (int)(segmentEnd - segmentStart).TotalMinutes;
            return minutes > 0 && minutes < segmentMinutes && minutes % 60 == 0;
        }

        private void OnTick(object sender, EventArgs e)
        {
            DateTime now = Now;
            if (now.TimeOfDay >= Schedule.AutoClose)
            {
                ExitApplication();
                return;
            }

            if (_expanded && !_hovered && !_menuOpen && !_dragging && DateTime.Now >= _collapseAt)
            {
                Collapse();
            }

            CheckReminders(now);
            CheckStretch(now);
            DateTime minute = TruncateToMinute(now);
            if (minute != _lastRenderedMinute)
            {
                _lastRenderedMinute = minute;
                UpdateTrayText(now);
                Invalidate();
            }
        }

        private static DateTime TruncateToMinute(DateTime value)
        {
            return new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Kind);
        }

        private void UpdateTrayText(DateTime now)
        {
            ViewState state = BuildState(now);
            string text;
            if (state.Phase == Phase.BeforeWork)
            {
                text = "今日工时 · 距上班 " + state.Big;
            }
            else if (state.Phase == Phase.Lunch)
            {
                text = "今日工时 · " + state.Percent + " · 午休剩余 " + state.Big;
            }
            else if (state.Phase == Phase.AfterWork)
            {
                text = "今日工时 · 已下班 100%";
            }
            else
            {
                text = "今日工时 · " + state.Percent + " · 距下班 " + state.Big;
            }

            if (text.Length > 60)
            {
                text = text.Substring(0, 60);
            }
            if (!string.Equals(text, _lastTrayText, StringComparison.Ordinal))
            {
                try
                {
                    _tray.Text = text;
                }
                catch
                {
                }
                _lastTrayText = text;
            }
        }

        private static string FormatDurationCeil(TimeSpan span)
        {
            double seconds = Math.Max(0.0, span.TotalSeconds);
            long minutes = (long)Math.Ceiling(seconds / 60.0);
            return FormatMinutes(minutes);
        }

        private static string FormatDurationFloor(TimeSpan span)
        {
            double seconds = Math.Max(0.0, span.TotalSeconds);
            long minutes = (long)Math.Floor(seconds / 60.0);
            return FormatMinutes(minutes);
        }

        private static string FormatMinutes(long minutes)
        {
            if (minutes < 0)
            {
                minutes = 0;
            }
            long hours = minutes / 60;
            long remainder = minutes % 60;
            if (hours > 0)
            {
                return remainder == 0
                    ? hours.ToString(CultureInfo.InvariantCulture) + " 小时"
                    : hours.ToString(CultureInfo.InvariantCulture) + " 小时 " + remainder.ToString(CultureInfo.InvariantCulture) + " 分";
            }
            return remainder.ToString(CultureInfo.InvariantCulture) + " 分钟";
        }

        private enum Phase
        {
            BeforeWork,
            Working,
            Lunch,
            AfterWork
        }

        private sealed class ViewState
        {
            public Phase Phase;
            public string Subtitle;
            public string Label;
            public string Big;
            public string Percent;
            public string PercentLabel;
            public string Status;
            public string Bottom;
            public string WeeklyText;
            public string WeeklyPercent;
            public string MonthlyText;
            public string MonthlyPercent;
            public double Progress;
            public Color ProgressColor;
            public Color ProgressColorLight;
            public Color PercentColor;
            public Color PillBg;
            public Color PillFg;
            public Color PillDot;
        }

        private static string TimeText(TimeSpan value)
        {
            return value.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        }

        private static string WeekdayName(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Monday: return "周一";
                case DayOfWeek.Tuesday: return "周二";
                case DayOfWeek.Wednesday: return "周三";
                case DayOfWeek.Thursday: return "周四";
                case DayOfWeek.Friday: return "周五";
                case DayOfWeek.Saturday: return "周六";
                default: return "周日";
            }
        }

        private static string PercentText(double progress)
        {
            int percent = (int)Math.Round(progress * 100.0);
            if (percent < 0)
            {
                percent = 0;
            }
            if (percent > 99)
            {
                percent = 99;
            }
            return percent.ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static double ElapsedWorkSeconds(DateTime now)
        {
            DateTime start = now.Date.Add(Schedule.WorkStart);
            DateTime lunchStart = now.Date.Add(Schedule.LunchStart);
            DateTime lunchEnd = now.Date.Add(Schedule.LunchEnd);
            DateTime end = now.Date.Add(Schedule.WorkEnd);
            if (now <= start)
            {
                return 0.0;
            }
            if (now < lunchStart)
            {
                return (now - start).TotalSeconds;
            }
            if (now < lunchEnd)
            {
                return (lunchStart - start).TotalSeconds;
            }
            if (now < end)
            {
                return (lunchStart - start).TotalSeconds + (now - lunchEnd).TotalSeconds;
            }
            return Schedule.TotalWorkSeconds;
        }

        private static double WeeklyWorkSeconds(DateTime now)
        {
            int offset = ((int)now.DayOfWeek + 6) % 7;
            DateTime monday = now.Date.AddDays(-offset);
            double total = 0.0;
            for (int i = 0; i < 7; i++)
            {
                DateTime day = monday.AddDays(i);
                if (!Schedule.IsWorkday(day))
                {
                    continue;
                }
                if (day < now.Date)
                {
                    total += Schedule.TotalWorkSeconds;
                }
                else if (day == now.Date)
                {
                    total += ElapsedWorkSeconds(now);
                }
            }
            return total;
        }

        private static double WeeklyTotalWorkSeconds(DateTime now)
        {
            int offset = ((int)now.DayOfWeek + 6) % 7;
            DateTime monday = now.Date.AddDays(-offset);
            int workdays = 0;
            for (int i = 0; i < 7; i++)
            {
                if (Schedule.IsWorkday(monday.AddDays(i)))
                {
                    workdays++;
                }
            }
            return workdays * Schedule.TotalWorkSeconds;
        }

        private static string FormatHours(double seconds)
        {
            double hours = seconds / 3600.0;
            double rounded = Math.Round(hours, 1);
            if (Math.Abs(rounded - Math.Round(rounded)) < 0.05)
            {
                return ((int)Math.Round(rounded)).ToString(CultureInfo.InvariantCulture);
            }
            return rounded.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string WeeklyPercentText(double weeklySeconds, double weeklyTotalSeconds)
        {
            double ratio = weeklyTotalSeconds <= 0.0 ? 0.0 : weeklySeconds / weeklyTotalSeconds;
            int percent = (int)Math.Floor(Math.Max(0.0, Math.Min(1.0, ratio)) * 100.0);
            return percent.ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static int WorkdaysInMonth(DateTime now)
        {
            int days = DateTime.DaysInMonth(now.Year, now.Month);
            int count = 0;
            for (int day = 1; day <= days; day++)
            {
                if (Schedule.IsWorkday(new DateTime(now.Year, now.Month, day)))
                {
                    count++;
                }
            }
            return count;
        }

        private static double MonthlyWorkSeconds(DateTime now)
        {
            int days = DateTime.DaysInMonth(now.Year, now.Month);
            double total = 0.0;
            for (int day = 1; day <= days; day++)
            {
                DateTime date = new DateTime(now.Year, now.Month, day);
                if (!Schedule.IsWorkday(date))
                {
                    continue;
                }
                if (date < now.Date)
                {
                    total += Schedule.TotalWorkSeconds;
                }
                else if (date == now.Date)
                {
                    total += ElapsedWorkSeconds(now);
                }
            }
            return total;
        }

        private ViewState BuildState(DateTime now)
        {
            DateTime start = now.Date.Add(Schedule.WorkStart);
            DateTime lunchStart = now.Date.Add(Schedule.LunchStart);
            DateTime lunchEnd = now.Date.Add(Schedule.LunchEnd);
            DateTime end = now.Date.Add(Schedule.WorkEnd);
            double total = Schedule.TotalWorkSeconds;
            double morningSeconds = (lunchStart - start).TotalSeconds;

            ViewState state = new ViewState();
            state.PercentLabel = "已完成";
            state.Subtitle = WeekdayName(now.DayOfWeek) + " · " + TimeText(Schedule.WorkStart) + " — " + TimeText(Schedule.WorkEnd);
            state.ProgressColor = Accent;
            state.ProgressColorLight = AccentLight;
            state.PercentColor = Accent;

            if (now < start)
            {
                state.Phase = Phase.BeforeWork;
                state.Label = "距离上班";
                state.Big = FormatDurationCeil(start - now);
                state.Percent = "0%";
                state.Progress = 0.0;
                state.Status = "准备中";
                state.Bottom = TimeText(Schedule.WorkStart) + " 开始计时";
                state.PillBg = PillIdleBg;
                state.PillFg = PillIdleFg;
                state.PillDot = PillIdleDot;
            }
            else if (now < lunchStart)
            {
                state.Phase = Phase.Working;
                double elapsed = (now - start).TotalSeconds;
                double progress = Math.Max(0.0, Math.Min(1.0, elapsed / total));
                state.Label = "距离下班";
                state.Big = FormatDurationCeil((lunchStart - now) + (end - lunchEnd));
                state.Percent = PercentText(progress);
                state.Progress = progress;
                state.Status = "工作中";
                state.Bottom = "已工作 " + FormatDurationFloor(now - start);
                state.PillBg = PillWorkBg;
                state.PillFg = PillWorkFg;
                state.PillDot = Accent;
            }
            else if (now < lunchEnd)
            {
                state.Phase = Phase.Lunch;
                double progress = Math.Max(0.0, Math.Min(1.0, morningSeconds / total));
                state.Label = "午休剩余";
                state.Big = FormatDurationCeil(lunchEnd - now);
                state.Percent = PercentText(progress);
                state.Progress = progress;
                state.Status = "午休中";
                state.Bottom = TimeText(Schedule.LunchStart) + "–" + TimeText(Schedule.LunchEnd) + " 午休";
                state.ProgressColor = BreakAccent;
                state.ProgressColorLight = BreakAccentLight;
                state.PercentColor = BreakAccent;
                state.PillBg = PillBreakBg;
                state.PillFg = PillBreakFg;
                state.PillDot = PillBreakDot;
            }
            else if (now < end)
            {
                state.Phase = Phase.Working;
                double elapsed = morningSeconds + (now - lunchEnd).TotalSeconds;
                double progress = Math.Max(0.0, Math.Min(1.0, elapsed / total));
                TimeSpan remaining = end - now;
                state.Label = "距离下班";
                state.Big = FormatDurationCeil(remaining);
                state.Percent = PercentText(progress);
                state.Progress = progress;
                state.Status = remaining <= TimeSpan.FromMinutes(10) ? "收尾中" : "工作中";
                state.Bottom = "已工作 " + FormatDurationFloor(TimeSpan.FromSeconds(elapsed));
                state.PillBg = PillWorkBg;
                state.PillFg = PillWorkFg;
                state.PillDot = Accent;
            }
            else
            {
                state.Phase = Phase.AfterWork;
                state.Label = "今日已结束";
                state.Big = "已下班";
                state.Percent = "100%";
                state.Progress = 1.0;
                state.Status = "已收工";
                state.Bottom = TimeText(Schedule.AutoClose) + " 自动关闭";
                state.PillBg = PillIdleBg;
                state.PillFg = PillIdleFg;
                state.PillDot = PillIdleDot;
            }

            double weeklyTotal = WeeklyTotalWorkSeconds(now);
            double weekly = WeeklyWorkSeconds(now);
            state.WeeklyText = "本周 " + FormatHours(weekly) + " / " + FormatHours(weeklyTotal) + " 小时";
            state.WeeklyPercent = WeeklyPercentText(weekly, weeklyTotal);

            double monthlyTotal = WorkdaysInMonth(now) * Schedule.TotalWorkSeconds;
            double monthly = MonthlyWorkSeconds(now);
            state.MonthlyText = "本月 " + FormatHours(monthly) + " / " + FormatHours(monthlyTotal) + " 小时";
            state.MonthlyPercent = WeeklyPercentText(monthly, monthlyTotal);

            return state;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            if (_expanded)
            {
                Bitmap backgroundCache = GetBackgroundCache();
                if (backgroundCache != null)
                {
                    g.DrawImageUnscaled(backgroundCache, 0, 0);
                }
                else
                {
                    FillBackground(g);
                }
                DrawRipples(g);
            }
            else
            {
                FillBackground(g);
            }

            using (GraphicsPath borderPath = RoundRect(
                new RectangleF(S(0.5f), S(0.5f), Width - S(1f), Height - S(1f)),
                S(CornerRadius)))
            using (Pen borderPen = new Pen(Border, Math.Max(1f, S(1f))))
            {
                g.DrawPath(borderPen, borderPath);
            }

            DateTime now = Now;
            ViewState state = BuildState(now);

            if (!_expanded)
            {
                DrawCollapsed(g, state);
                return;
            }

            Bitmap content = GetContentCache(now, state);
            if (content != null)
            {
                g.DrawImageUnscaled(content, 0, 0);
            }
            else
            {
                DrawExpandedContent(g, state);
            }
        }

        private void FillBackground(Graphics g)
        {
            using (LinearGradientBrush background = new LinearGradientBrush(
                ClientRectangle,
                BgTop,
                Bg,
                LinearGradientMode.ForwardDiagonal))
            {
                g.FillRectangle(background, ClientRectangle);
            }
        }

        private Bitmap GetBackgroundCache()
        {
            if (_backgroundCache != null && _backgroundCacheSize == ClientSize)
            {
                return _backgroundCache;
            }

            if (_backgroundCache != null)
            {
                _backgroundCache.Dispose();
                _backgroundCache = null;
            }

            Bitmap bitmap = new Bitmap(
                Math.Max(1, Width),
                Math.Max(1, Height),
                PixelFormat.Format32bppPArgb);
            using (Graphics cacheGraphics = Graphics.FromImage(bitmap))
            {
                using (LinearGradientBrush background = new LinearGradientBrush(
                    new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                    BgTop,
                    Bg,
                    LinearGradientMode.ForwardDiagonal))
                {
                    cacheGraphics.FillRectangle(background, 0, 0, bitmap.Width, bitmap.Height);
                }
            }

            _backgroundCache = bitmap;
            _backgroundCacheSize = ClientSize;
            return _backgroundCache;
        }

        private Bitmap GetContentCache(DateTime now, ViewState state)
        {
            DateTime minute = TruncateToMinute(now);
            if (_contentCache != null &&
                _contentCacheMinute == minute &&
                _contentCacheSize == ClientSize)
            {
                return _contentCache;
            }

            if (_contentCache != null)
            {
                _contentCache.Dispose();
                _contentCache = null;
            }

            Bitmap bitmap = new Bitmap(
                Math.Max(1, Width),
                Math.Max(1, Height),
                PixelFormat.Format32bppPArgb);
            using (Graphics cacheGraphics = Graphics.FromImage(bitmap))
            {
                cacheGraphics.Clear(Color.Transparent);
                cacheGraphics.SmoothingMode = SmoothingMode.AntiAlias;
                cacheGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                cacheGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                DrawExpandedContent(cacheGraphics, state);
            }

            _contentCache = bitmap;
            _contentCacheMinute = minute;
            _contentCacheSize = ClientSize;
            return _contentCache;
        }

        private void DrawExpandedContent(Graphics g, ViewState state)
        {
            DrawHourglass(g, state.Progress);
            DrawText(g, "今日工时", _fontTitle, TextPrimary, 60f, 12f, 180f, 24f, _sfLeft);
            DrawText(g, state.Subtitle, _fontSubtitle, TextMuted, 60f, 34f, 190f, 18f, _sfLeft);

            DrawPill(g, state);

            DrawText(g, state.Label, _fontLabel, TextMuted, 22f, 56f, 180f, 18f, _sfLeft);
            DrawText(g, state.PercentLabel, _fontPercentLabel, TextMuted, 270f, 56f, 88f, 18f, _sfRight);
            DrawText(g, state.Big, _fontBig, TextPrimary, 22f, 76f, 250f, 60f, _sfLeft);
            DrawText(g, state.Percent, _fontPercent, state.PercentColor, 270f, 78f, 88f, 48f, _sfRight);

            DrawProgressBar(g, state.Progress, state.ProgressColor, state.ProgressColorLight);

            DrawText(g, TimeText(Schedule.WorkStart), _fontBottom, TextMuted, 22f, 154f, 80f, 18f, _sfLeft);
            DrawText(g, state.Bottom, _fontBottom, TextMuted, 100f, 154f, 180f, 18f, _sfCenter);
            DrawText(g, TimeText(Schedule.WorkEnd), _fontBottom, TextMuted, 278f, 154f, 80f, 18f, _sfRight);

            using (Pen separator = new Pen(Track, S(1f)))
            {
                g.DrawLine(separator, S(22f), S(178f), S(358f), S(178f));
            }
            DrawText(g, state.WeeklyText, _fontWeekly, TextMuted, 22f, 184f, 260f, 18f, _sfLeft);
            DrawText(g, state.WeeklyPercent, _fontWeekly, Accent, 300f, 184f, 58f, 18f, _sfRight);
            DrawText(g, state.MonthlyText, _fontWeekly, TextMuted, 22f, 208f, 260f, 18f, _sfLeft);
            DrawText(g, state.MonthlyPercent, _fontWeekly, Accent, 300f, 208f, 58f, 18f, _sfRight);
        }

        private void DrawText(
            Graphics g,
            string text,
            Font font,
            Color color,
            float x,
            float y,
            float width,
            float height,
            StringFormat format)
        {
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.DrawString(text, font, brush, R(x, y, width, height), format);
            }
        }

        private void DrawCollapsed(Graphics g, ViewState state)
        {
            float cx = S(TabW / 2f);
            float cy = S(TabH / 2f);
            float radius = S(20.5f);
            RectangleF ring = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);
            using (Pen track = new Pen(Track, S(4f)))
            {
                g.DrawEllipse(track, ring);
            }

            float p = (float)Math.Max(0.0, Math.Min(1.0, state.Progress));
            if (p > 0.001f)
            {
                using (Pen progress = new Pen(state.ProgressColor, S(4f)))
                {
                    progress.StartCap = LineCap.Round;
                    progress.EndCap = LineCap.Round;
                    g.DrawArc(progress, ring, -90f, 360f * p);
                }
            }

            DrawHourglassShape(
                g,
                cx,
                S(16f),
                S(27f),
                S(38f),
                S(5.2f),
                state.Progress,
                TextPrimary,
                Accent,
                S(1.3f));
        }

        private void DrawHourglass(Graphics g, double progress)
        {
            float x = 22f;
            float y = 18f;
            float w = 30f;
            float h = 30f;
            RectangleF box = R(x, y, w, h);
            using (GraphicsPath background = RoundRect(box, S(9f)))
            using (SolidBrush fill = new SolidBrush(IconBg))
            using (Pen border = new Pen(IconBorder, S(1f)))
            {
                g.FillPath(fill, background);
                g.DrawPath(border, background);
            }

            DrawHourglassShape(
                g,
                S(x + w / 2f),
                S(y + 7f),
                S(y + 15f),
                S(y + 23f),
                S(5.2f),
                progress,
                Accent,
                Accent,
                S(1.4f));
        }

        private void DrawHourglassShape(
            Graphics g,
            float cx,
            float top,
            float neck,
            float bottom,
            float half,
            double progress,
            Color outlineColor,
            Color sandColor,
            float outlineWidth)
        {
            PointF[] upper = new PointF[]
            {
                new PointF(cx - half, top),
                new PointF(cx + half, top),
                new PointF(cx, neck)
            };
            PointF[] lower = new PointF[]
            {
                new PointF(cx, neck),
                new PointF(cx - half, bottom),
                new PointF(cx + half, bottom)
            };

            float p = (float)Math.Max(0.0, Math.Min(1.0, progress));

            using (GraphicsPath upperPath = new GraphicsPath())
            {
                upperPath.AddPolygon(upper);
                GraphicsState saved = g.Save();
                g.SetClip(upperPath, CombineMode.Intersect);
                float surface = top + (neck - top) * p;
                if (surface < neck)
                {
                    using (SolidBrush sand = new SolidBrush(sandColor))
                    {
                        g.FillRectangle(sand, cx - half, surface, half * 2f, neck - surface);
                    }
                }
                g.Restore(saved);
            }

            using (GraphicsPath lowerPath = new GraphicsPath())
            {
                lowerPath.AddPolygon(lower);
                GraphicsState saved = g.Save();
                g.SetClip(lowerPath, CombineMode.Intersect);
                float surface = bottom - (bottom - neck) * p;
                if (surface < bottom)
                {
                    using (SolidBrush sand = new SolidBrush(sandColor))
                    {
                        g.FillRectangle(sand, cx - half, surface, half * 2f, bottom - surface);
                    }
                }
                g.Restore(saved);
            }

            using (Pen outline = new Pen(outlineColor, outlineWidth))
            {
                outline.LineJoin = LineJoin.Round;
                outline.StartCap = LineCap.Round;
                outline.EndCap = LineCap.Round;
                g.DrawPolygon(outline, upper);
                g.DrawPolygon(outline, lower);
            }
        }

        private void DrawPill(Graphics g, ViewState state)
        {
            RectangleF pill = R(292f, 18f, 66f, 24f);
            using (GraphicsPath path = RoundRect(pill, S(12f)))
            using (SolidBrush fill = new SolidBrush(state.PillBg))
            {
                g.FillPath(fill, path);
            }

            using (SolidBrush dot = new SolidBrush(state.PillDot))
            {
                g.FillEllipse(dot, S(303f), S(27.5f), S(5f), S(5f));
            }

            using (SolidBrush textBrush = new SolidBrush(state.PillFg))
            {
                g.DrawString(state.Status, _fontPill, textBrush, R(312f, 18f, 42f, 24f), _sfMiddle);
            }
        }

        private void DrawProgressBar(Graphics g, double progress, Color color, Color colorLight)
        {
            RectangleF track = R(22f, 138f, 336f, 10f);
            using (GraphicsPath path = RoundRect(track, S(5f)))
            using (SolidBrush fill = new SolidBrush(Track))
            {
                g.FillPath(fill, path);
            }

            float p = (float)Math.Max(0.0, Math.Min(1.0, progress));
            if (p <= 0.001f)
            {
                return;
            }

            float fullWidth = S(336f);
            float width = Math.Max(S(10f), fullWidth * p);
            RectangleF filled = new RectangleF(S(22f), S(138f), width, S(10f));
            using (GraphicsPath path = RoundRect(filled, S(5f)))
            using (LinearGradientBrush fill = new LinearGradientBrush(
                new RectangleF(S(22f), S(138f), Math.Max(width, S(2f)), S(10f)),
                color,
                colorLight,
                LinearGradientMode.Horizontal))
            {
                g.FillPath(fill, path);
            }
        }

        private void OnFormMouseEnter(object sender, EventArgs e)
        {
            _hovered = true;
            if (_expanded)
            {
                _collapseAt = DateTime.MaxValue;
                return;
            }
            _hoverTimer.Stop();
            _hoverTimer.Start();
        }

        private void OnFormMouseLeave(object sender, EventArgs e)
        {
            _hovered = false;
            _hoverTimer.Stop();
            Cursor = Cursors.Default;
            if (_expanded && !_menuOpen && !_dragging)
            {
                ScheduleCollapse();
            }
        }

        private void OnFormMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            if (!_expanded)
            {
                Expand();
                return;
            }

            SpawnRipple(e.Location, true);
            _dragging = true;
            _dragMouseStart = Cursor.Position;
            _dragWindowStart = Location;
            Capture = true;
        }

        private void OnFormMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragging)
            {
                Point current = Cursor.Position;
                Location = new Point(
                    _dragWindowStart.X + current.X - _dragMouseStart.X,
                    _dragWindowStart.Y + current.Y - _dragMouseStart.Y);
                return;
            }

            if (_expanded)
            {
                SpawnRipple(e.Location, false);
            }
        }

        private void OnFormMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            Capture = false;
            bool dragged = _dragging;
            _dragging = false;

            if (dragged)
            {
                _anchor = ClampAnchor(new Point(Location.X + Width, Location.Y));
                Location = new Point(_anchor.X - Width, _anchor.Y);
                SavePosition();
            }

            _hovered = ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (_expanded && !_hovered && !_menuOpen)
            {
                ScheduleCollapse();
            }
        }

        private void ToggleVisible()
        {
            if (Visible)
            {
                HideToTray();
            }
            else
            {
                ShowWindow();
            }
        }

        private void ShowWindow()
        {
            ShowForAWhile();
            Activate();
            BringToFront();
        }

        private void CopySummary()
        {
            string summary = BuildSummary(Now);
            try
            {
                Clipboard.SetText(summary);
                _tray.ShowBalloonTip(2000, "今日工时", "已复制今日摘要", ToolTipIcon.Info);
            }
            catch
            {
                MessageBox.Show(this, "复制失败，请稍后重试。", "今日工时", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private string BuildSummary(DateTime now)
        {
            ViewState state = BuildState(now);
            if (state.Phase == Phase.BeforeWork)
            {
                return "今日工时：距上班 " + state.Big + "；" + state.WeeklyText + "。";
            }
            if (state.Phase == Phase.Lunch)
            {
                return "今日工时：午休中，进度 " + state.Percent + "，午休剩余 " + state.Big + "；" + state.WeeklyText + "。";
            }
            if (state.Phase == Phase.AfterWork)
            {
                return "今日工时：已下班，进度 100%；" + state.WeeklyText + "。";
            }
            return "今日工时：" + state.Bottom + "，进度 " + state.Percent + "，距下班 " + state.Big + "；" + state.WeeklyText + "。";
        }

        private void CopyPeriodSummary()
        {
            ViewState state = BuildState(Now);
            string summary = state.WeeklyText + "（" + state.WeeklyPercent + "）；" +
                state.MonthlyText + "（" + state.MonthlyPercent + "）。";
            try
            {
                Clipboard.SetText(summary);
                _tray.ShowBalloonTip(2000, "今日工时", "已复制本周/本月摘要", ToolTipIcon.Info);
            }
            catch
            {
                MessageBox.Show(this, "复制失败，请稍后重试。", "今日工时", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ShowForAWhile()
        {
            if (!Visible)
            {
                Show();
            }
            if (!_expanded)
            {
                Expand();
            }
            _holdUntil = DateTime.Now.AddSeconds(HotkeyDisplaySeconds);
            _collapseAt = _holdUntil;
            Invalidate();
        }

        private void HideToTray()
        {
            _hovered = false;
            _hoverTimer.Stop();
            ClearRipples();
            _holdUntil = DateTime.MinValue;
            _collapseAt = DateTime.MaxValue;
            Hide();
        }

        private void ExitApplication()
        {
            _timer.Stop();
            _hoverTimer.Stop();
            _rippleTimer.Stop();
            SavePosition();
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            _hoverTimer.Stop();
            _rippleTimer.Stop();
            SavePosition();
            if (_tray != null)
            {
                _tray.Visible = false;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_tray != null)
            {
                try { _tray.Dispose(); } catch { }
            }
            if (_tip != null)
            {
                try { _tip.Dispose(); } catch { }
            }
            if (_menu != null)
            {
                try { _menu.Dispose(); } catch { }
            }
            if (_appIcon != null)
            {
                try { _appIcon.Dispose(); } catch { }
            }
            _timer.Dispose();
            _hoverTimer.Dispose();
            _rippleTimer.Dispose();
            if (_contentCache != null)
            {
                _contentCache.Dispose();
                _contentCache = null;
            }
            if (_backgroundCache != null)
            {
                _backgroundCache.Dispose();
                _backgroundCache = null;
            }
            _fontTitle.Dispose();
            _fontSubtitle.Dispose();
            _fontLabel.Dispose();
            _fontBig.Dispose();
            _fontPercent.Dispose();
            _fontPercentLabel.Dispose();
            _fontBottom.Dispose();
            _fontWeekly.Dispose();
            _fontPill.Dispose();
            _sfLeft.Dispose();
            _sfRight.Dispose();
            _sfCenter.Dispose();
            _sfMiddle.Dispose();
            base.OnFormClosed(e);
        }
    }
}
