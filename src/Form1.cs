using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace control_center;

public partial class Form1 : Form
{
    private const string HealthUrl = "http://127.0.0.1:11434/health";
    private const string SmartModelUrl = "https://huggingface.co/bartowski/Qwen2.5-7B-Instruct-GGUF/resolve/main/Qwen2.5-7B-Instruct-Q4_K_M.gguf";
    private const string SmartModelFilename = "qwen2.5-7b-instruct-q4_k_m.gguf";
    private const long SmartModelBytes = 4683074240L;

    private const string LightModelUrl = "https://huggingface.co/IndexTeam/Index-Translate-2B-GGUF/resolve/main/Index-Translate-2B.Q8_0.gguf";
    private const string LightModelFilename = "Index-Translate-2B.Q8_0.gguf";
    private const long LightModelBytes = 2076674560L;

    private const string ModelFilename = SmartModelFilename;
    private const long ExpectedModelBytes = SmartModelBytes;
    public const string AppVersion = "v1.1.8";
    public const string GitHubRepo = "keltuze/AI-Translator";

    private readonly string _baseDir;
    private readonly HttpClient _httpClient;
    private readonly System.Windows.Forms.Timer _healthTimer;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly ToolStripMenuItem _menuItemToggle;
    private readonly ToolStripMenuItem _menuItemShow;
    private readonly ToolStripMenuItem _menuItemExit;

    private bool _isServerHealthy = false;
    private bool _isExiting = false;
    private Process? _curlDownloadProcess = null;
    private CancellationTokenSource? _downloadCts = null;

    // UI Language State
    private string _currentLang = "ru";
    private Button _btnLangRu = null!;
    private Button _btnLangEn = null!;
    private Button _btnLangCn = null!;
    private Button _btnCheckUpdate = null!;
    private ProgressBar _pbAppUpdate = null!;
    private CancellationTokenSource? _updateCts = null;
    private bool _isUpdatingApp = false;

    // UI Controls
    private Label _lblHeaderStatus = null!;
    private Button _btnServerToggle = null!;
    private Label _lblServerHint = null!;
    private Label _lblDiscordTitle = null!;
    private Label _lblDiscordStatus = null!;
    private Button _btnInstallDiscord = null!;
    private Button _btnUninstallDiscord = null!;
    private ComboBox _cbDiscordProfile = null!;
    private Button _btnSwitchDiscord = null!;
    private bool _isRefreshingDiscordProfiles = false;
    private Label _lblGoogleHint = null!;
    private Label _lblModelTitle = null!;
    private Label _lblModelStatus = null!;
    private Label _lblModelPath = null!;
    private ProgressBar _pbDownload = null!;
    private Label _lblDownloadProgress = null!;
    private Button _btnDownloadModel = null!;
    private Button _btnDownloadLight = null!;
    private Button _btnQuickSwitch = null!;
    private Button _btnBrowseModel = null!;
    private Button _btnCancelDownload = null!;
    private Button _btnOpenFolder = null!;
    private Button _btnDeleteModel = null!;
    private Label _lblMemoTitle = null!;
    private Label _lblMemoText = null!;
    private CheckBox _cbAutostart = null!;
    private Button _btnMinimize = null!;
    private Button _btnExit = null!;
    private Label _lblAuthorFooter = null!;
    private LinkLabel _lnkBoosty = null!;
    private Label _lblVencordThanks = null!;
    private LinkLabel _lnkVencord = null!;
    private Label _lblRepoFooter = null!;
    private LinkLabel _lnkRepo = null!;
    private Label _lblNotification = null!;
    private System.Windows.Forms.Timer _notificationTimer = null!;

    // Quick Translate Side Panel
    private bool _isSidePanelOpen = false;
    private const int BaseFormWidth = 800;
    private const int SidePanelWidth = 380;
    private int _savedFormLeft = -1;
    private CancellationTokenSource? _quickTransCancelSource;

    private Button _btnToggleSidePanel = null!;
    private Panel _pnlSideTranslator = null!;
    private Label _lblSideTitle = null!;
    private Button _btnCloseSide = null!;
    private ComboBox _cbSourceLanguage = null!;
    private Button _btnSidePaste = null!;
    private Button _btnSideClear = null!;
    private TextBox _txtSideInput = null!;
    private Button _btnSideTranslate = null!;
    private Button _btnAutoTranslate = null!;
    private bool _isAutoTranslateEnabled = false;
    private Button _btnWarhammerMode = null!;
    private bool _isWarhammerModeEnabled = false;
    private string _lastTranslatedText = "";
    private System.Windows.Forms.Timer? _autoTranslateDebounceTimer;
    private Label _lblSideStatus = null!;
    private Label _lblTargetLang = null!;
    private ComboBox _cbTargetLanguage = null!;
    private Button _btnSwapLanguages = null!;
    private Button _btnToggleOutputMode = null!;
    private Button _btnSideCopy = null!;
    private TextBox _txtSideOutput = null!;
    private PictureBox _picSideOutput = null!;
    private Bitmap? _lastTranslatedImage;
    private Label _lblSideHint = null!;

    public Form1()
    {
        Program.Log("Form1 constructor starting");
        try
        {
            ChangeWindowMessageFilter(Program.WM_SHOW_AI_TRANSLATOR, MSGFLT_ADD);
        }
        catch { }
        _baseDir = DetectBaseDir();
        LoadConfig();
        _httpClient = new HttpClient { Timeout = TimeSpan.FromMilliseconds(800) };

        // Tray Menu & NotifyIcon
        _trayMenu = new ContextMenuStrip();
        _menuItemToggle = new ToolStripMenuItem("▶ Запустить сервер (GPU / Vulkan)", null, (s, e) => ToggleServer());
        _menuItemShow = new ToolStripMenuItem("🌐 Панель управления", null, (s, e) => ShowWindow());
        _menuItemExit = new ToolStripMenuItem("❌ Выход", null, (s, e) => FullExit());

        _trayMenu.Items.Add(_menuItemShow);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(_menuItemToggle);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(_menuItemExit);

        _notifyIcon = new NotifyIcon
        {
            Text = "AI Translator (Остановлен)",
            ContextMenuStrip = _trayMenu,
            Visible = true,
            Icon = CreateCircleIcon(false)
        };
        _notifyIcon.DoubleClick += (s, e) => ShowWindow();

        BuildModernUi();

        _healthTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _healthTimer.Tick += async (s, e) =>
        {
            try
            {
                await CheckHealthAsync();
            }
            catch (Exception ex)
            {
                Program.Log($"HealthTimer exception: {ex}");
            }
        };
        _healthTimer.Start();

        _notificationTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _notificationTimer.Tick += (s, e) =>
        {
            _lblNotification.Text = "";
            _notificationTimer.Stop();
        };

        UpdateDiscordStatus();
        UpdateModelStatus();
        EnsureEngineExtracted();

        // Autostart check
        _cbAutostart.Checked = IsAutostartEnabled();

// Check command line arguments for starting minimized
        string[] args = Environment.GetCommandLineArgs();
        foreach (var a in args)
        {
            if (a.Equals("-minimized", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("--minimized", StringComparison.OrdinalIgnoreCase))
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Opacity = 0;
                break;
            }
        }
    }

    protected override void OnShown(EventArgs e)
    {
        Program.Log("Form1 OnShown");
        base.OnShown(e);
        string[] args = Environment.GetCommandLineArgs();
        foreach (var a in args)
        {
            if (a.Equals("-minimized", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("--minimized", StringComparison.OrdinalIgnoreCase))
            {
                Hide();
                Opacity = 1;
                break;
            }
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Program.Log($"Form1 OnFormClosing: CloseReason={e.CloseReason}, isExiting={_isExiting}");
        if (!_isExiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideWindow();
            return;
        }

        _healthTimer.Stop();
        _notificationTimer.Stop();
        _autoTranslateDebounceTimer?.Stop();
        _autoTranslateDebounceTimer?.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Program.Log($"Form1 OnFormClosed: CloseReason={e.CloseReason}");
        base.OnFormClosed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Program.WM_SHOW_AI_TRANSLATOR)
        {
            Program.Log("WM_SHOW_AI_TRANSLATOR received in WndProc, showing window");
            ShowWindow();
        }
        base.WndProc(ref m);
    }

    private void ShowWindow()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(ShowWindow));
            return;
        }

        if (!Visible)
        {
            Show();
        }
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        ShowInTaskbar = true;
        TopMost = true;
        BringToFront();
        Activate();
        TopMost = false;
        Program.SetForegroundWindow(Handle);
        try
        {
            LoadConfig();
            UpdateModelStatus();
        }
        catch { }
    }

    private void HideWindow()
    {
        Hide();
        ShowInTaskbar = false;
        _notifyIcon.ShowBalloonTip(1500, "AI Translator", "Программа свернута в системный трей возле часов.", ToolTipIcon.Info);

        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
        }
        catch { }
    }

    private void FullExit()
    {
        _isExiting = true;
        try { _updateCts?.Cancel(); } catch { }
        try { _downloadCts?.Cancel(); } catch { }
        try
        {
            if (_curlDownloadProcess != null && !_curlDownloadProcess.HasExited)
                _curlDownloadProcess.Kill();
        }
        catch { }
        Close();
        Application.Exit();
    }

    private string DetectBaseDir()
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
            {
                string? dir = Path.GetDirectoryName(exePath);
                if (!string.IsNullOrEmpty(dir))
                    return dir;
            }
            string? baseDir = AppContext.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir))
                return baseDir.TrimEnd('\\', '/');
        }
        catch { }

        return @"C:\AI Translate";
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilter(uint message, uint dwFlag);
    private const uint MSGFLT_ADD = 1;

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

    private static Icon CreateCircleIcon(bool isActive)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            var outerColor = isActive ? Color.FromArgb(34, 197, 94) : Color.FromArgb(140, 145, 155);
            using (var brush = new SolidBrush(outerColor))
            {
                g.FillEllipse(brush, 2, 2, size - 4, size - 4);
            }

            using (var pen = new Pen(Color.FromArgb(240, 255, 255, 255), 2))
            {
                g.DrawEllipse(pen, 2, 2, size - 4, size - 4);
            }

            using (var whiteBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(whiteBrush, 10, 10, size - 20, size - 20);
            }
        }

        IntPtr hIcon = bmp.GetHicon();
        var tempIcon = Icon.FromHandle(hIcon);
        var icon = (Icon)tempIcon.Clone();
        DestroyIcon(hIcon);
        return icon;
    }

    private void BuildModernUi()
    {
        Text = "AI Translator Control Center";
        Size = new Size(800, 775);
        MinimumSize = new Size(780, 740);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(28, 29, 33);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        var mainPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(16),
            AutoScroll = true
        };
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // Header
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));  // Server control
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 126)); // Discord card
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 135)); // Model card
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 160)); // Usage memo
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 108)); // Bottom bar
        CreateSideTranslatorPanel();
        Controls.Add(mainPanel);
        Controls.Add(_pnlSideTranslator);

        // 1. Header
        var headerPanel = new Panel { Dock = DockStyle.Fill };
        var lblTitle = new Label
        {
            Text = "🌐 AI Translator",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(0, 8)
        };

        // Language Buttons: [ RU ] [ EN ] [ CN ]
        var pnlLang = new FlowLayoutPanel
        {
            Location = new Point(148, 8),
            Size = new Size(125, 30),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        _btnLangRu = CreateLangButton("RU");
        _btnLangRu.Click += (s, e) => SwitchLanguage("ru");

        _btnLangEn = CreateLangButton("EN");
        _btnLangEn.Click += (s, e) => SwitchLanguage("en");

        _btnLangCn = CreateLangButton("CN");
        _btnLangCn.Click += (s, e) => SwitchLanguage("zh");

        pnlLang.Controls.Add(_btnLangRu);
        pnlLang.Controls.Add(_btnLangEn);
        pnlLang.Controls.Add(_btnLangCn);

        _btnCheckUpdate = new Button
        {
            Text = "🔍 Проверить обновления",
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
            BackColor = Color.FromArgb(55, 60, 68),
            ForeColor = Color.FromArgb(220, 225, 235),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(165, 28),
            Location = new Point(280, 6),
            Cursor = Cursors.Hand
        };
        _btnCheckUpdate.FlatAppearance.BorderSize = 0;
        _btnCheckUpdate.Click += (s, e) => CheckForUpdates(isManualClick: true);

        _pbAppUpdate = new ProgressBar
        {
            Location = new Point(280, 36),
            Size = new Size(165, 4),
            Style = ProgressBarStyle.Continuous,
            Visible = false
        };

        _btnToggleSidePanel = new Button
        {
            Text = "◀ Ручной перевод",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(55, 60, 68),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(150, 28),
            Location = new Point(454, 6),
            Cursor = Cursors.Hand
        };
        _btnToggleSidePanel.FlatAppearance.BorderSize = 0;
        _btnToggleSidePanel.Click += (s, e) => ToggleSidePanel();

        _lblHeaderStatus = new Label
        {
            Text = "⚪ Сервер остановлен",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(156, 163, 175),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight,
            Dock = DockStyle.Right,
            Width = 145
        };
        headerPanel.Controls.Add(_lblHeaderStatus);
        headerPanel.Controls.Add(_btnToggleSidePanel);
        headerPanel.Controls.Add(_btnCheckUpdate);
        headerPanel.Controls.Add(_pbAppUpdate);
        headerPanel.Controls.Add(pnlLang);
        headerPanel.Controls.Add(lblTitle);
        mainPanel.Controls.Add(headerPanel, 0, 0);

        // 2. Server Control Card
        var pnlServer = CreateCardPanel();
        _btnServerToggle = new Button
        {
            Text = "▶ Запустить сервер",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(34, 197, 94),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(210, 44),
            Location = new Point(14, 18),
            Cursor = Cursors.Hand
        };
        _btnServerToggle.FlatAppearance.BorderSize = 0;
        _btnServerToggle.Click += (s, e) => ToggleServer();

        _lblServerHint = new Label
        {
            Text = "Локальная модель в видеопамяти\nПеред запуском тяжелых 3D-игр нажмите «Остановить», чтобы освободить VRAM.",
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = Color.FromArgb(180, 185, 195),
            Location = new Point(236, 14),
            Size = new Size(470, 56)
        };
        pnlServer.Controls.Add(_btnServerToggle);
        pnlServer.Controls.Add(_lblServerHint);
        mainPanel.Controls.Add(pnlServer, 0, 1);

        // 3. Discord Integration Card
        var pnlDiscord = CreateCardPanel();
        _lblDiscordTitle = new Label
        {
            Text = "1. Интеграция с Discord (плагин Vencord)",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(14, 10),
            AutoSize = true
        };
        _lblDiscordStatus = new Label
        {
            Text = "Проверка статуса...",
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            ForeColor = Color.FromArgb(219, 222, 225),
            Location = new Point(14, 34),
            Size = new Size(730, 20),
            AutoEllipsis = true
        };

        _cbDiscordProfile = new ComboBox
        {
            Location = new Point(14, 58),
            Size = new Size(330, 24),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Color.FromArgb(50, 54, 60),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.8f),
            Visible = false
        };
        _cbDiscordProfile.SelectedIndexChanged += (s, e) => UpdateDiscordButtonStates();

        _btnSwitchDiscord = new Button
        {
            Text = "Переключить",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(55, 60, 68),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(100, 28),
            Location = new Point(350, 58),
            Cursor = Cursors.Hand,
            Visible = false
        };
        _btnSwitchDiscord.FlatAppearance.BorderSize = 0;
        _btnSwitchDiscord.Click += (s, e) => SwitchToSelectedDiscordProfile();

        _btnInstallDiscord = new Button
        {
            Text = "🚀 Установить в Discord (1 клик)",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(88, 101, 242), // Discord Blurple
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(160, 28),
            Location = new Point(456, 58),
            Cursor = Cursors.Hand
        };
        _btnInstallDiscord.FlatAppearance.BorderSize = 0;
        _btnInstallDiscord.Click += (s, e) => CheckOrInstallDiscord();

        _btnUninstallDiscord = new Button
        {
            Text = "🗑️ Удалить",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(218, 55, 60), // Discord Danger Red #DA373C
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(110, 28),
            Location = new Point(622, 58),
            Cursor = Cursors.Hand,
            Visible = false
        };
        _btnUninstallDiscord.FlatAppearance.BorderSize = 0;
        _btnUninstallDiscord.Click += (s, e) => DeleteSelectedDiscordProfile();

        _lblGoogleHint = new Label
        {
            Text = "💡 Для Google Translate: достаточно нажать только эту кнопку! Сервер и нейросеть можно не качать.",
            Font = new Font("Segoe UI", 8.4f),
            ForeColor = Color.FromArgb(160, 165, 175),
            Location = new Point(14, 92),
            Size = new Size(720, 20),
            AutoEllipsis = true
        };

        pnlDiscord.Controls.Add(_lblDiscordTitle);
        pnlDiscord.Controls.Add(_lblDiscordStatus);
        pnlDiscord.Controls.Add(_cbDiscordProfile);
        pnlDiscord.Controls.Add(_btnSwitchDiscord);
        pnlDiscord.Controls.Add(_btnInstallDiscord);
        pnlDiscord.Controls.Add(_btnUninstallDiscord);
        pnlDiscord.Controls.Add(_lblGoogleHint);
        _cbDiscordProfile.BringToFront();
        _btnSwitchDiscord.BringToFront();
        _btnInstallDiscord.BringToFront();
        _btnUninstallDiscord.BringToFront();
        mainPanel.Controls.Add(pnlDiscord, 0, 2);

        // 4. Model Card
        var pnlModel = CreateCardPanel();
        _lblModelTitle = new Label
        {
            Text = "2. Локальная нейросеть (GGUF / любая модель)",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(14, 10),
            AutoSize = true
        };
        _lblModelStatus = new Label
        {
            Text = "Статус модели...",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(34, 197, 94),
            Location = new Point(460, 10),
            Size = new Size(245, 22),
            TextAlign = ContentAlignment.TopRight
        };
        _lblModelPath = new Label
        {
            Text = "Файл: " + Path.Combine(_baseDir, "models", ModelFilename),
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = Color.FromArgb(160, 165, 175),
            Location = new Point(14, 34),
            Size = new Size(690, 20)
        };

        _pbDownload = new ProgressBar
        {
            Location = new Point(14, 58),
            Size = new Size(690, 18),
            Style = ProgressBarStyle.Continuous,
            Visible = false
        };

        _lblDownloadProgress = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = Color.FromArgb(96, 165, 250),
            Location = new Point(14, 80),
            Size = new Size(480, 20),
            Visible = false
        };

        _btnDownloadModel = new Button
        {
            Text = "🧠 1. Умная (Qwen 7B ~4.7 ГБ)",
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            BackColor = Color.FromArgb(59, 130, 246),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(260, 36),
            Location = new Point(14, 76),
            Cursor = Cursors.Hand
        };
        _btnDownloadModel.FlatAppearance.BorderSize = 0;
        _btnDownloadModel.Click += (s, e) => StartDownload(false);

        _btnDownloadLight = new Button
        {
            Text = "⚡ 2. Легкая (Index 2B ~2.0 ГБ)",
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(260, 36),
            Location = new Point(284, 76),
            Cursor = Cursors.Hand
        };
        _btnDownloadLight.FlatAppearance.BorderSize = 0;
        _btnDownloadLight.Click += (s, e) => StartDownload(true);

        _btnQuickSwitch = new Button
        {
            Text = "⚡ Переключить модель",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            BackColor = Color.FromArgb(139, 92, 246),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(220, 36),
            Location = new Point(14, 76),
            Cursor = Cursors.Hand,
            Visible = false
        };
        _btnQuickSwitch.FlatAppearance.BorderSize = 0;
        _btnQuickSwitch.Click += (s, e) => ToggleOfficialModel();

        _btnBrowseModel = new Button
        {
            Text = "📁 Указать файл на диске",
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.FromArgb(55, 60, 68),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(200, 36),
            Location = new Point(304, 76),
            Cursor = Cursors.Hand
        };
        _btnBrowseModel.FlatAppearance.BorderSize = 0;
        _btnBrowseModel.Click += (s, e) => BrowseModelFile();

        _btnCancelDownload = new Button
        {
            Text = "⏹ Приостановить",
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.FromArgb(239, 68, 68),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(150, 32),
            Location = new Point(555, 78),
            Visible = false,
            Cursor = Cursors.Hand
        };
        _btnCancelDownload.FlatAppearance.BorderSize = 0;
        _btnCancelDownload.Click += (s, e) => CancelDownload();

        _btnOpenFolder = new Button
        {
            Text = "📂 Открыть папку",
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.FromArgb(55, 60, 68),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(215, 36),
            Location = new Point(14, 76),
            Cursor = Cursors.Hand
        };
        _btnOpenFolder.FlatAppearance.BorderSize = 0;
        _btnOpenFolder.Click += (s, e) => OpenModelFolder();

        _btnDeleteModel = new Button
        {
            Text = "🗑️ Удалить модель",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            BackColor = Color.FromArgb(218, 55, 60), // Discord Danger Red
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(229, 36),
            Location = new Point(476, 76),
            Cursor = Cursors.Hand,
            Visible = false
        };
        _btnDeleteModel.FlatAppearance.BorderSize = 0;
        _btnDeleteModel.Click += (s, e) => DeleteModelFile();

        pnlModel.Controls.Add(_lblModelTitle);
        pnlModel.Controls.Add(_lblModelStatus);
        pnlModel.Controls.Add(_lblModelPath);
        pnlModel.Controls.Add(_pbDownload);
        pnlModel.Controls.Add(_lblDownloadProgress);
        pnlModel.Controls.Add(_btnDownloadModel);
        pnlModel.Controls.Add(_btnDownloadLight);
        pnlModel.Controls.Add(_btnQuickSwitch);
        pnlModel.Controls.Add(_btnBrowseModel);
        pnlModel.Controls.Add(_btnOpenFolder);
        pnlModel.Controls.Add(_btnDeleteModel);
        pnlModel.Controls.Add(_btnCancelDownload);
        mainPanel.Controls.Add(pnlModel, 0, 3);

        // 5. Usage Memo Card
        var pnlMemo = CreateCardPanel();
        _lblMemoTitle = new Label
        {
            Text = "3. Памятка по использованию",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(14, 10),
            AutoSize = true
        };
        _lblMemoText = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = Color.FromArgb(200, 205, 215),
            Location = new Point(14, 34),
            Size = new Size(690, 114)
        };
        pnlMemo.Controls.Add(_lblMemoTitle);
        pnlMemo.Controls.Add(_lblMemoText);
        mainPanel.Controls.Add(pnlMemo, 0, 4);

        // 6. Bottom Bar
        var bottomPanel = new Panel { Dock = DockStyle.Fill };
        _cbAutostart = new CheckBox
        {
            Text = "Запускать свернутым в трей при старте Windows",
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(220, 225, 230),
            Location = new Point(0, 10),
            AutoSize = true,
            Cursor = Cursors.Hand
        };
        _cbAutostart.CheckedChanged += (s, e) => SetAutostart(_cbAutostart.Checked);

        _btnMinimize = new Button
        {
            Text = "Свернуть в трей",
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.FromArgb(55, 60, 68),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(135, 34),
            Location = new Point(445, 6),
            Cursor = Cursors.Hand
        };
        _btnMinimize.FlatAppearance.BorderSize = 0;
        _btnMinimize.Click += (s, e) => HideWindow();

        _btnExit = new Button
        {
            Text = "Выход",
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.FromArgb(75, 40, 45),
            ForeColor = Color.FromArgb(255, 180, 180),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(110, 34),
            Location = new Point(595, 6),
            Cursor = Cursors.Hand
        };
        _btnExit.FlatAppearance.BorderSize = 0;
        _btnExit.Click += (s, e) => FullExit();

        _lblNotification = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(250, 204, 21),
            Location = new Point(0, 28),
            AutoSize = true
        };

        var pnlCredits = new FlowLayoutPanel
        {
            Location = new Point(0, 46),
            Size = new Size(740, 22),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        _lblAuthorFooter = new Label
        {
            Text = "Автор: KelTuze (Discord: @keltuze) • ",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(160, 165, 175),
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 0),
            Cursor = Cursors.Hand
        };
        _lblAuthorFooter.Click += (s, e) =>
        {
            try
            {
                Clipboard.SetText("keltuze");
                ShowNotification(_currentLang == "zh" ? "作者 Discord: keltuze 已复制到剪贴板！" : _currentLang == "en" ? "Author discord: keltuze copied to clipboard!" : "Ник автора keltuze скопирован в буфер обмена!");
            }
            catch { }
        };

        _lnkBoosty = new LinkLabel
        {
            Text = "Отблагодарить: boosty.to/keltuze",
            Font = new Font("Segoe UI", 8.5f),
            LinkColor = Color.FromArgb(249, 115, 22),
            ActiveLinkColor = Color.FromArgb(251, 146, 60),
            VisitedLinkColor = Color.FromArgb(249, 115, 22),
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 0),
            Cursor = Cursors.Hand
        };
        _lnkBoosty.LinkClicked += (s, e) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "https://boosty.to/keltuze", UseShellExecute = true });
            }
            catch { }
        };

        pnlCredits.Controls.Add(_lblAuthorFooter);
        pnlCredits.Controls.Add(_lnkBoosty);

        var pnlVencordCredits = new FlowLayoutPanel
        {
            Location = new Point(0, 64),
            Size = new Size(740, 20),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        _lblVencordThanks = new Label
        {
            Text = "Благодарность: интеграция работает на базе ",
            Font = new Font("Segoe UI", 8.2f),
            ForeColor = Color.FromArgb(140, 145, 155),
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 0)
        };

        _lnkVencord = new LinkLabel
        {
            Text = "Vencord (github.com/Vendicated/Vencord)",
            Font = new Font("Segoe UI", 8.2f),
            LinkColor = Color.FromArgb(96, 165, 250),
            ActiveLinkColor = Color.FromArgb(147, 197, 253),
            VisitedLinkColor = Color.FromArgb(96, 165, 250),
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 0),
            Cursor = Cursors.Hand
        };
        _lnkVencord.LinkClicked += (s, e) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/Vendicated/Vencord",
                    UseShellExecute = true
                });
            }
            catch { }
        };

        pnlVencordCredits.Controls.Add(_lblVencordThanks);
        pnlVencordCredits.Controls.Add(_lnkVencord);

        var pnlRepoCredits = new FlowLayoutPanel
        {
            Location = new Point(0, 82),
            Size = new Size(740, 20),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        _lblRepoFooter = new Label
        {
            Text = "Проект на GitHub (скачать свежую версию): ",
            Font = new Font("Segoe UI", 8.2f),
            ForeColor = Color.FromArgb(140, 145, 155),
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 0)
        };

        _lnkRepo = new LinkLabel
        {
            Text = "github.com/keltuze/AI-Translator",
            Font = new Font("Segoe UI", 8.2f),
            LinkColor = Color.FromArgb(96, 165, 250),
            ActiveLinkColor = Color.FromArgb(147, 197, 253),
            VisitedLinkColor = Color.FromArgb(96, 165, 250),
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 0),
            Cursor = Cursors.Hand
        };
        _lnkRepo.LinkClicked += (s, e) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/keltuze/AI-Translator",
                    UseShellExecute = true
                });
            }
            catch { }
        };

        pnlRepoCredits.Controls.Add(_lblRepoFooter);
        pnlRepoCredits.Controls.Add(_lnkRepo);

        bottomPanel.Controls.Add(_cbAutostart);
        bottomPanel.Controls.Add(_btnMinimize);
        bottomPanel.Controls.Add(_btnExit);
        bottomPanel.Controls.Add(_lblNotification);
        bottomPanel.Controls.Add(pnlCredits);
        bottomPanel.Controls.Add(pnlVencordCredits);
        bottomPanel.Controls.Add(pnlRepoCredits);
        mainPanel.Controls.Add(bottomPanel, 0, 5);

        ApplyLanguage();
    }

    private static Button CreateLangButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
            Size = new Size(38, 26),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 3, 0)
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private void SwitchLanguage(string lang)
    {
        _currentLang = lang;
        ApplyLanguage();
        SaveConfig();
        SyncVencordLanguage();
    }

    private void SyncVencordLanguage()
    {
        // Only touch the Translate plugin language key. Never overwrite dist or
        // renderer.js: that is what used to wipe third-party Vencord plugins.
        try
        {
            foreach (string dir in new[] { VencordProfiles.UserDir, VencordProfiles.AiDir })
            {
                string settingsJson = Path.Combine(dir, "settings", "settings.json");
                if (!File.Exists(settingsJson))
                    continue;

                var root = JsonNode.Parse(File.ReadAllText(settingsJson))?.AsObject();
                if (root != null && root["plugins"] is JsonObject plugins && plugins["Translate"] is JsonObject tr)
                {
                    tr["uiLanguage"] = _currentLang;
                    File.WriteAllText(settingsJson, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                }
            }
        }
        catch { }
    }

    private void ApplyLanguage()
    {
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        // Update button colors
        UpdateLangBtnStyle(_btnLangRu, _currentLang == "ru");
        UpdateLangBtnStyle(_btnLangEn, _currentLang == "en");
        UpdateLangBtnStyle(_btnLangCn, _currentLang == "zh");

        if (_btnCheckUpdate != null && !_isUpdatingApp && !_btnCheckUpdate.Text.Contains("!"))
        {
            _btnCheckUpdate.Text = ru ? "🔍 Проверить обновления" : zh ? "🔍 检查更新" : "🔍 Check for Updates";
        }

        // Header status
        if (_isServerHealthy)
        {
            _lblHeaderStatus.Text = ru ? "🟢 Сервер активен (GPU / Vulkan)" :
                                   zh ? "🟢 服务器运行中 (GPU / Vulkan)" :
                                        "🟢 Server active (GPU / Vulkan)";
            _lblHeaderStatus.ForeColor = Color.FromArgb(34, 197, 94);
        }
        else
        {
            _lblHeaderStatus.Text = ru ? "⚪ Сервер остановлен" :
                                   zh ? "⚪ 服务器已停止" :
                                        "⚪ Server stopped";
            _lblHeaderStatus.ForeColor = Color.FromArgb(156, 163, 175);
        }

        // Server control
        _btnServerToggle.Text = _isServerHealthy ? 
            (ru ? "⏹ Остановить сервер" : zh ? "⏹ 停止服务器" : "⏹ Stop Server") :
            (ru ? "▶ Запустить сервер" : zh ? "▶ 启动服务器" : "▶ Start Server");

        // Discord card
        _lblDiscordTitle.Text = ru ? "1. Интеграция с Discord (плагин Vencord)" :
                               zh ? "1. Discord 整合 (Vencord 插件)" :
                                    "1. Discord Integration (Vencord Plugin)";

        _btnSwitchDiscord.Text = ru ? "Переключить" : zh ? "切换" : "Switch";
        _btnUninstallDiscord.Text = ru ? "🗑️ Удалить" : zh ? "🗑️ 删除" : "🗑️ Delete";

        UpdateDiscordStatus();

        // Model card
        _btnDownloadModel.Text = ru ? "📥 Скачать базовую модель (Qwen 2.5 7B)" :
                                zh ? "📥 下载推荐模型 (Qwen 2.5 7B)" :
                                     "📥 Download Default Model (Qwen 2.5 7B)";

        _btnBrowseModel.Text = ru ? "📁 Указать свой .gguf файл" :
                              zh ? "📁 选择本地 .gguf 文件" :
                                   "📁 Select .gguf file";

        _btnCancelDownload.Text = ru ? "⏹ Приостановить" :
                                 zh ? "⏹ 暂停" :
                                      "⏹ Pause";

        UpdateModelStatus();

        // Memo card (universal gaming chat)
        _lblMemoTitle.Text = ru ? "3. Памятка по использованию" :
                            zh ? "3. 使用指南" :
                                 "3. Quick Usage Guide";

        _lblMemoText.Text = ru ?
            "• Автоперевод в Discord: значок 文A возле поля ввода горит зелёным — перевод включён (входящие переводятся в чате, а вы пишете и жмёте Enter — улетает на английском).\n" +
            "• Клик по 文A: быстро включить/выключить автоперевод. ПКМ по нему: выбор языков и провайдера (ИИ / Google).\n" +
            "• Два режима: умный ИИ с игровым сленгом (с сервером) или быстрый Google Translate (без сервера).\n" +
            "• Самопроверка: под каждым вашим отправленным сообщением всегда тихой строкой пишется исходный русский перевод.\n" +
            "• Правила перевода: запрет дословных идиом («кусков пирога»), понимание сленга и защита тегов [[T0]]." :
            zh ?
            "• Discord 自动翻译: 输入框旁的 文A 图标亮绿色表示翻译开启 (聊天消息自动翻译，输入母语按 Enter 即自动发送英语)。\n" +
            "• 点击 文A 图标: 快速开启/关闭自动翻译。右键点击: 设置语言与翻译服务 (AI / 谷歌翻译)。\n" +
            "• 两种模式: 本地智能 AI 支持游戏术语 (需启动服务器) 或在线谷歌翻译 (无需服务器)。\n" +
            "• 发送自检: 您发送的每条消息下方都会以小灰字显示您的原文。\n" +
            "• 翻译规则: 禁止直译成语俚语、支持常用游戏聊天术语，并自动保护 [[T0]] 格式标签。" :
            "• Auto-translate in Discord: green 文A icon near the chat bar means translation is ON (incoming messages are translated in chat, and typing + pressing Enter sends in English).\n" +
            "• Click 文A: quickly toggle auto-translate ON/OFF. Right-click: configure languages and translation provider (AI / Google).\n" +
            "• Two modes: Smart local AI with gaming slang (with server) or online Google Translate (no server needed).\n" +
            "• Self-check: beneath every English message you send, your original text is shown in small gray text.\n" +
            "• Translation rules: literal idioms ('piece of cake') prevented, gaming chat slang and [[T0]] tags preserved.";

        // Bottom bar
        _cbAutostart.Text = ru ? "Запускать свернутым в трей при старте Windows" :
                           zh ? "开机自启并最小化到系统托盘" :
                                "Start minimized to system tray on Windows startup";

        _btnMinimize.Text = ru ? "Свернуть в трей" :
                           zh ? "最小化到托盘" :
                                "Minimize to Tray";

        _btnExit.Text = ru ? "Выход" :
                       zh ? "退出" :
                            "Exit";

        _lblAuthorFooter.Text = ru ? "Автор: KelTuze (Discord: @keltuze) • " :
                               zh ? "作者: KelTuze (Discord: @keltuze) • " :
                                    "Author: KelTuze (Discord: @keltuze) • ";

        _lnkBoosty.Text = ru ? "Отблагодарить: boosty.to/keltuze" :
                         zh ? "赞助支持: boosty.to/keltuze" :
                              "Support: boosty.to/keltuze";

        _lblVencordThanks.Text = ru ? "Благодарность: интеграция работает на базе " :
                                 zh ? "特别致谢: Discord 整合基于开源项目 " :
                                      "Special thanks: Discord integration built on ";

        _lblRepoFooter.Text = ru ? "Проект на GitHub (скачать свежую версию): " :
                              zh ? "GitHub 开源主页 (下载最新版本): " :
                                   "GitHub Project (download latest version): ";

        UpdateSidePanelTexts();

        // Tray menu
        _menuItemShow.Text = ru ? "🌐 Панель управления" : zh ? "🌐 控制面板" : "🌐 Control Panel";
        _menuItemExit.Text = ru ? "❌ Выход" : zh ? "❌ 退出" : "❌ Exit";
        _menuItemToggle.Text = _isServerHealthy ?
            (ru ? "⏹ Остановить сервер (VRAM)" : zh ? "⏹ 停止服务器 (释放显存)" : "⏹ Stop Server (VRAM)") :
            (ru ? "▶ Запустить сервер (GPU / Vulkan)" : zh ? "▶ 启动服务器 (GPU / Vulkan)" : "▶ Start Server (GPU / Vulkan)");
    }

    private static void UpdateLangBtnStyle(Button btn, bool isActive)
    {
        if (isActive)
        {
            btn.BackColor = Color.FromArgb(88, 101, 242);
            btn.ForeColor = Color.White;
        }
        else
        {
            btn.BackColor = Color.FromArgb(50, 54, 60);
            btn.ForeColor = Color.FromArgb(200, 205, 215);
        }
    }

    private Panel CreateCardPanel()
    {
        return new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(43, 45, 49),
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 8)
        };
    }

    private void ShowNotification(string message)
    {
        _lblNotification.Text = message;
        _notificationTimer.Stop();
        _notificationTimer.Start();
    }

    private async Task CheckHealthAsync()
    {
        try
        {
            bool isHealthy = false;
            try
            {
                using var resp = await _httpClient.GetAsync(HealthUrl);
                isHealthy = resp.IsSuccessStatusCode;
            }
            catch { }

            if (isHealthy != _isServerHealthy)
            {
                _isServerHealthy = isHealthy;
                UpdateServerUi();
            }
        }
        catch (Exception ex)
        {
            Program.Log($"CheckHealthAsync exception: {ex}");
        }
    }

    private void UpdateServerUi()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(UpdateServerUi));
            return;
        }

        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        if (_isServerHealthy)
        {
            _lblHeaderStatus.Text = ru ? "🟢 Сервер активен (GPU / Vulkan)" :
                                   zh ? "🟢 服务器运行中 (GPU / Vulkan)" :
                                        "🟢 Server active (GPU / Vulkan)";
            _lblHeaderStatus.ForeColor = Color.FromArgb(34, 197, 94);
            _btnServerToggle.Text = ru ? "⏹ Остановить сервер" : zh ? "⏹ 停止服务器" : "⏹ Stop Server";
            _btnServerToggle.BackColor = Color.FromArgb(239, 68, 68);
            _menuItemToggle.Text = ru ? "⏹ Остановить сервер (VRAM)" : zh ? "⏹ 停止服务器 (释放显存)" : "⏹ Stop Server (VRAM)";
            _notifyIcon.Icon = CreateCircleIcon(true);
            _notifyIcon.Text = "AI Translator: Active";
        }
        else
        {
            _lblHeaderStatus.Text = ru ? "⚪ Сервер остановлен" :
                                   zh ? "⚪ 服务器已停止" :
                                        "⚪ Server stopped";
            _lblHeaderStatus.ForeColor = Color.FromArgb(156, 163, 175);
            _btnServerToggle.Text = ru ? "▶ Запустить сервер" : zh ? "▶ 启动服务器" : "▶ Start Server";
            _btnServerToggle.BackColor = Color.FromArgb(34, 197, 94);
            _menuItemToggle.Text = ru ? "▶ Запустить сервер (GPU / Vulkan)" : zh ? "▶ 启动服务器 (GPU / Vulkan)" : "▶ Start Server (GPU / Vulkan)";
            _notifyIcon.Icon = CreateCircleIcon(false);
            _notifyIcon.Text = "AI Translator: Stopped";
        }
    }

    private void ToggleServer()
    {
        if (_isServerHealthy)
        {
            StopServer();
        }
        else
        {
            StartServer();
        }
    }

    private void EnsureEngineExtracted()
    {
        string engineExe = Path.Combine(_baseDir, "engine", "llama-server.exe");
        if (!File.Exists(engineExe))
        {
            try
            {
                string engineDir = Path.Combine(_baseDir, "engine");
                Directory.CreateDirectory(engineDir);
                var asm = Assembly.GetExecutingAssembly();
                using var stream = asm.GetManifestResourceStream("control_center.engine.zip");
                if (stream != null)
                {
                    ShowNotification("Распаковка встроенного движка llama.cpp (Vulkan)...");
                    using var archive = new ZipArchive(stream);
                    archive.ExtractToDirectory(engineDir, true);
                }
            }
            catch (Exception ex)
            {
                ShowNotification($"Ошибка распаковки движка: {ex.Message}");
            }
        }
    }

    private void StartServer()
    {
        EnsureEngineExtracted();
        string engineExe = Path.Combine(_baseDir, "engine", "llama-server.exe");
        if (!File.Exists(engineExe))
        {
            ShowNotification("Ошибка: engine\\llama-server.exe не найден!");
            return;
        }

        string modelPath = GetCurrentModelPath();
        if (!File.Exists(modelPath))
        {
            ShowNotification("Ошибка: файл модели не найден. Сначала скачайте модель!");
            return;
        }

        if (Process.GetProcessesByName("llama-server").Length > 0)
        {
            ShowNotification(_currentLang == "zh" ? "本地 AI 服务已在运行或正在加载中..." :
                             _currentLang == "en" ? "Server is already starting or running..." :
                                                    "Сервер уже запускается или активен...");
            return;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = engineExe,
                Arguments = $"-m \"{modelPath}\" -ngl 99 -c 2048 --port 11434 --host 127.0.0.1 -t 4",
                WorkingDirectory = _baseDir,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            proc.OutputDataReceived += (s, e) => AppendLog(e.Data);
            proc.ErrorDataReceived += (s, e) => AppendLog(e.Data);
            proc.Exited += (s, e) => { try { proc.Dispose(); } catch { } };
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            ShowNotification(_currentLang == "zh" ? "正在将模型加载到显存 (GPU / Vulkan)..." :
                             _currentLang == "en" ? "Loading model into VRAM (GPU / Vulkan)..." :
                                                    "Запуск сервера в видеопамять (GPU / Vulkan)...");
        }
        catch (Exception ex)
        {
            ShowNotification($"Ошибка запуска: {ex.Message}");
        }
    }

    private void StopServer()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "taskkill",
                Arguments = "/F /IM llama-server.exe",
                CreateNoWindow = true,
                UseShellExecute = false
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(1000);

            _isServerHealthy = false;
            UpdateServerUi();
            ShowNotification("Сервер остановлен. Видеопамять (VRAM) освобождена!");
        }
        catch (Exception ex)
        {
            ShowNotification($"Ошибка остановки: {ex.Message}");
        }
    }

    private void AppendLog(string? line)
    {
        if (string.IsNullOrEmpty(line)) return;
        try
        {
            string logFile = Path.Combine(_baseDir, "server.log");
            File.AppendAllText(logFile, $"[{DateTime.Now:HH:mm:ss}] {line}\n");
        }
        catch { }
    }

    private sealed class DiscordProfileItem
    {
        public string Id { get; init; } = "";
        public string Text { get; init; } = "";
        public override string ToString() => Text;
    }

    private void UpdateDiscordStatus()
    {
        if (_lblDiscordStatus == null || _cbDiscordProfile == null)
            return;

        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        string discordDir = GetDiscordDir();
        bool discordExists = Directory.Exists(discordDir);
        bool ourLoader = discordExists && IsDiscordPatched(discordDir);

        bool otherLoader = false;
        if (discordExists && !ourLoader)
        {
            try
            {
                string? latestAsar = GetLatestAppAsar(discordDir);
                if (latestAsar != null)
                {
                    long length = new FileInfo(latestAsar).Length;
                    otherLoader = length > 0 && length < 10_000;
                }
            }
            catch { }
        }

        var profiles = VencordProfiles.Scan();
        VencordProfiles.NormalizeActive();
        string active = VencordProfiles.GetActive();

        _isRefreshingDiscordProfiles = true;
        try
        {
            _cbDiscordProfile.Items.Clear();
            foreach (var profile in profiles)
            {
                _cbDiscordProfile.Items.Add(new DiscordProfileItem
                {
                    Id = profile.Id,
                    Text = FormatDiscordProfileItem(profile)
                });
            }

            int activeIndex = -1;
            for (int i = 0; i < _cbDiscordProfile.Items.Count; i++)
            {
                if (_cbDiscordProfile.Items[i] is DiscordProfileItem item && item.Id == active)
                {
                    activeIndex = i;
                    break;
                }
            }

            if (activeIndex >= 0)
                _cbDiscordProfile.SelectedIndex = activeIndex;
            else if (_cbDiscordProfile.Items.Count > 0)
                _cbDiscordProfile.SelectedIndex = 0;
        }
        finally
        {
            _isRefreshingDiscordProfiles = false;
        }

        bool hasAi = profiles.Any(p => p.Id == VencordProfiles.AiId);
        bool aiUsable = VencordProfiles.AiUsable;
        _cbDiscordProfile.Visible = profiles.Count >= 2;
        _btnSwitchDiscord.Visible = profiles.Count >= 2;
        _btnUninstallDiscord.Visible = hasAi;
        _btnInstallDiscord.Enabled = discordExists;
        _btnUninstallDiscord.Enabled = hasAi;

        // With two profiles the first row is: profile list + Switch + actions.
        // With one profile there is nothing to switch, so left-align the actions
        // instead of leaving a large empty gap.
        if (profiles.Count >= 2)
        {
            _btnInstallDiscord.Location = new Point(456, 58);
            _btnInstallDiscord.Size = new Size(175, 28);
            _btnUninstallDiscord.Location = new Point(637, 58);
        }
        else
        {
            _btnInstallDiscord.Location = new Point(14, 58);
            _btnInstallDiscord.Size = new Size(200, 28);
            _btnUninstallDiscord.Location = new Point(222, 58);
        }

        string action = aiUsable
            ? (ru ? "«Проверить плагин»" : zh ? "“检查插件”" : "\"Check Plugin\"")
            : (ru ? "«Установить в Discord»" : zh ? "“安装至 Discord”" : "\"Install in Discord\"");

        if (!discordExists)
        {
            _lblDiscordStatus.Text = ru ? "🔴 Discord не найден в LocalAppData. Сначала установите официальный Discord." :
                                    zh ? "🔴 未在 LocalAppData 找到 Discord。请先安装官方 Discord。" :
                                         "🔴 Discord not found in LocalAppData. Please install official Discord first.";
            _lblDiscordStatus.ForeColor = Color.FromArgb(239, 68, 68);
        }
        else if (profiles.Count == 0)
        {
            _lblDiscordStatus.Text = ru ? "⚪ Плагин не установлен (обычный чистый Discord)." :
                                    zh ? "⚪ 插件未安装 (官方原版 Discord)。" :
                                         "⚪ Plugin not installed (vanilla Discord).";
            _lblDiscordStatus.ForeColor = Color.FromArgb(156, 163, 175);
        }
        else if (!ourLoader)
        {
            if (otherLoader && aiUsable)
            {
                _lblDiscordStatus.Text = ru ? $"🟡 Vencord подключён напрямую. Нажмите {action}, чтобы включить переключение профилей." :
                                        zh ? $"🟡 Vencord 已直接连接。点击{action}以启用配置切换。" :
                                             $"🟡 Vencord is connected directly. Click {action} to enable profile switching.";
            }
            else if (otherLoader)
            {
                _lblDiscordStatus.Text = ru ? $"🟡 Ваш Vencord подключён. Нажмите {action}, чтобы добавить переводчик." :
                                        zh ? $"🟡 您的 Vencord 已连接。点击{action}以添加翻译器。" :
                                             $"🟡 Your Vencord is connected. Click {action} to add the translator.";
            }
            else
            {
                _lblDiscordStatus.Text = ru ? $"🟠 Discord не подключён. Нажмите {action}." :
                                        zh ? $"🟠 Discord 未接入。请点击{action}。" :
                                             $"🟠 Discord is not connected. Click {action}.";
            }
            _lblDiscordStatus.ForeColor = Color.FromArgb(249, 115, 22);
        }
        else if (active == VencordProfiles.AiId)
        {
            _lblDiscordStatus.Text = ru ? "🟢 Активен: Translate AI (переводчик включён)." :
                                    zh ? "🟢 当前: Translate AI (翻译已启用)。" :
                                         "🟢 Active: Translate AI (translator is ON).";
            _lblDiscordStatus.ForeColor = Color.FromArgb(34, 197, 94);
        }
        else if (active == VencordProfiles.UserId)
        {
            _lblDiscordStatus.Text = ru ? "🟡 Активен: Текущий Vencord (переводчик выключен)." :
                                    zh ? "🟡 当前: 现有 Vencord (翻译未启用)。" :
                                         "🟡 Active: Current Vencord (translator is OFF).";
            _lblDiscordStatus.ForeColor = Color.FromArgb(250, 204, 21);
        }
        else
        {
            _lblDiscordStatus.Text = ru ? $"🟠 Профиль не выбран — нажмите {action}." :
                                    zh ? $"🟠 未选择配置 — 请点击{action}。" :
                                         $"🟠 No profile selected — click {action}.";
            _lblDiscordStatus.ForeColor = Color.FromArgb(249, 115, 22);
        }

        _btnInstallDiscord.Text = aiUsable
            ? (ru ? "🔄 Проверить плагин" : zh ? "🔄 检查插件" : "🔄 Check Plugin")
            : (ru ? "🚀 Установить в Discord" : zh ? "🚀 安装至 Discord" : "🚀 Install in Discord");

        _lblGoogleHint.Text = aiUsable
            ? (ru ? "💡 Профили не смешиваются: ваш Vencord, плагины и темы сохраняются. Переключение — в любой момент." :
               zh ? "💡 配置相互独立: 您的 Vencord、插件和主题都会保留。可随时切换。" :
                    "💡 Profiles are isolated: your Vencord, plugins and themes stay intact. Switch anytime.")
            : (ru ? "💡 Для Google Translate: достаточно нажать только эту кнопку! Сервер и нейросеть можно не качать." :
               zh ? "💡 谷歌翻译模式：仅需点击此安装按钮！无需下载模型或启动本地服务器。" :
                    "💡 For Google Translate: just click this install button! No need to download the model or run the server.");

        UpdateDiscordButtonStates();
    }

    private string FormatDiscordProfileItem(VencordProfileInfo profile)
    {
        string name;
        if (profile.Id == VencordProfiles.AiId)
            name = "Translate AI";
        else
            name = _currentLang == "zh" ? "当前 Vencord" :
                   _currentLang == "en" ? "Current Vencord" :
                                          "Текущий Vencord";

        return $"{name} — {profile.CreatedAt:dd.MM.yyyy}";
    }

    private string GetSelectedDiscordProfileId()
    {
        if (_cbDiscordProfile?.SelectedItem is DiscordProfileItem item)
            return item.Id;

        string active = VencordProfiles.GetActive();
        if (!string.IsNullOrEmpty(active))
            return active;

        if (VencordProfiles.AiUsable) return VencordProfiles.AiId;
        if (VencordProfiles.UserUsable) return VencordProfiles.UserId;
        return "";
    }

    private void UpdateDiscordButtonStates()
    {
        if (_isRefreshingDiscordProfiles || _btnSwitchDiscord == null)
            return;

        string selected = GetSelectedDiscordProfileId();
        string active = VencordProfiles.GetActive();

        _btnSwitchDiscord.Enabled = !string.IsNullOrEmpty(selected) && selected != active;
        // Keep Delete clickable for every selection so the user gets an explicit
        // explanation when the protected "Current Vencord" profile is selected.
        _btnUninstallDiscord.Enabled = !string.IsNullOrEmpty(selected);
    }

    private bool IsDiscordPatched(string discordLocal)
    {
        try
        {
            if (!Directory.Exists(discordLocal)) return false;

            string? latestAsar = GetLatestAppAsar(discordLocal);
            return latestAsar != null && IsOurProfileLoader(latestAsar);
        }
        catch
        {
            return false;
        }
    }

    private static string? GetLatestAppAsar(string discordLocal)
    {
        try
        {
            var appDirs = Directory.GetDirectories(discordLocal, "app-*");
            if (appDirs.Length == 0) return null;
            Array.Sort(appDirs);
            string asar = Path.Combine(appDirs[^1], "resources", "app.asar");
            return File.Exists(asar) ? asar : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// A Vencord bootstrap is tiny, but so is ours. Only our own loader reads
    /// active.json and points Vencord at the selected profile, so status must
    /// look for its marker instead of guessing by file size.
    /// </summary>
    private static bool IsOurProfileLoader(string appAsar)
    {
        try
        {
            var fi = new FileInfo(appAsar);
            if (fi.Length > 20_000)
                return false;

            byte[] bytes = File.ReadAllBytes(appAsar);
            string text = Encoding.UTF8.GetString(bytes);
            return text.Contains("Vencord.profiles", StringComparison.Ordinal) &&
                   text.Contains("active.json", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static byte[] BuildProfileLoaderAsar()
    {
        // The loader is intentionally tiny and stable: it never needs rewriting
        // when the user switches profiles. It reads active.json, points Vencord
        // at the right data directory and requires the matching patcher.
        const string loaderJs = """
(() => {
    const fs = require("fs");
    const path = require("path");
    const appData = process.env.APPDATA || require("electron").app.getPath("appData");
    const root = path.join(appData, "Vencord.profiles");
    const userDir = path.join(appData, "Vencord");
    const aiDir = path.join(root, "ai");

    const log = (msg) => {
        try { fs.appendFileSync(path.join(root, "loader.log"), new Date().toISOString() + " " + msg + "\n"); } catch (e) { }
    };

    let active = "";
    try {
        const cfg = JSON.parse(fs.readFileSync(path.join(root, "active.json"), "utf8"));
        active = (cfg && cfg.profile) || "";
    } catch (e) { }

    if (active === "none") return;

    let touchedEnv = false;
    const load = (dir, useProfileDataDir) => {
        const patcher = path.join(dir, "dist", "patcher.js");
        if (!fs.existsSync(patcher)) return false;

        if (useProfileDataDir) {
            process.env.VENCORD_USER_DATA_DIR = dir;
            touchedEnv = true;
        } else if (touchedEnv) {
            try { delete process.env.VENCORD_USER_DATA_DIR; } catch (e) { }
        }

        try {
            require(patcher);
            return true;
        } catch (e) {
            log("Failed to load " + patcher + ": " + ((e && e.stack) || e));
            return false;
        }
    };

    if (active === "ai") {
        if (load(aiDir, true)) return;
        load(userDir, false);
        return;
    }

    if (active === "user") {
        if (load(userDir, false)) return;
        load(aiDir, true);
        return;
    }

    if (load(userDir, false)) return;
    load(aiDir, true);
})();
""";

        byte[] indexJs = System.Text.Encoding.UTF8.GetBytes(loaderJs);
        byte[] pkgJson = System.Text.Encoding.UTF8.GetBytes("{\n\t\"name\": \"discord\",\n\t\"main\": \"index.js\"\n}");

        string headerJson = $"{{\"files\":{{\"index.js\":{{\"size\":{indexJs.Length},\"offset\":\"0\"}},\"package.json\":{{\"size\":{pkgJson.Length},\"offset\":\"{indexJs.Length}\"}}}}}}";
        byte[] headerBytes = System.Text.Encoding.UTF8.GetBytes(headerJson);

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        bw.Write((uint)4);
        bw.Write((uint)(headerBytes.Length + 8));
        bw.Write((uint)(headerBytes.Length + 4));
        bw.Write((uint)headerBytes.Length);
        bw.Write(headerBytes);
        bw.Write(indexJs);
        bw.Write(pkgJson);

        return ms.ToArray();
    }

    private void CheckOrInstallDiscord()
    {
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        try
        {
            if (!Directory.Exists(GetDiscordDir()))
            {
                ShowNotification(ru ? "Discord не найден. Сначала установите официальный Discord." :
                                 zh ? "未找到 Discord，请先安装官方客户端。" :
                                      "Discord not found. Please install the official client first.");
                UpdateDiscordStatus();
                return;
            }

            if (!VencordProfiles.AiUsable)
            {
                ShowNotification(ru ? "Создание профиля Translate AI..." :
                                 zh ? "正在创建 Translate AI 配置..." :
                                      "Creating the Translate AI profile...");

                KillDiscordAndWait();
                CreateAiProfile();
                VencordProfiles.SetActive(VencordProfiles.AiId);
                EnsureDiscordPatched();
                UpdateDiscordStatus();
                StartDiscord();

                ShowNotification(ru ? "✅ Переводчик установлен. Профиль «Мой Vencord» не изменён." :
                                 zh ? "✅ 翻译插件已安装。您的 Vencord 配置未被修改。" :
                                      "✅ Translator installed. Your current Vencord profile was not modified.");
                return;
            }

            // AI profile exists: this button now means "check, repair, update if needed".
            VencordProfiles.NormalizeActive();
            if (VencordProfiles.GetActive() == VencordProfiles.NoneId)
            {
                VencordProfiles.SetActive(VencordProfiles.UserUsable
                    ? VencordProfiles.UserId
                    : VencordProfiles.AiId);
            }

            bool versionChanged = VencordProfiles.GetAppVersion(VencordProfiles.AiId) != AppVersion;
            bool distChanged = !IsAiDistCurrent();
            bool needsPatch = IsAnyAppUnpatched();

            bool aiActive = VencordProfiles.GetActive() == VencordProfiles.AiId;
            bool needsKill = needsPatch || (aiActive && (versionChanged || distChanged));

            if (needsKill)
            {
                bool wasRunning = false;
                try { wasRunning = Process.GetProcessesByName("Discord").Length > 0; } catch { }

                KillDiscordAndWait();

                if (versionChanged || distChanged)
                    UpdateAiProfile();
                if (needsPatch)
                    EnsureDiscordPatched();

                UpdateDiscordStatus();
                if (wasRunning)
                    StartDiscord();
            }
            else
            {
                if (versionChanged || distChanged)
                    UpdateAiProfile();

                UpdateDiscordStatus();
            }

            var profiles = VencordProfiles.Scan();
            if (profiles.Count >= 2)
            {
                string? chosen = ShowDiscordProfilePicker();
                string activeNow = VencordProfiles.GetActive();
                if (chosen != null && chosen != activeNow)
                {
                    SwitchToDiscordProfile(chosen);
                }
                else
                {
                    UpdateDiscordStatus();
                    ShowNotification(chosen == null
                        ? (ru ? "Плагин проверен. Профиль не изменён." :
                           zh ? "插件检查完成。配置未更改。" :
                                "Plugin checked. Profile unchanged.")
                        : (ru ? $"Этот профиль уже активен: {ProfileDisplayName(chosen)}" :
                           zh ? $"该配置已处于活动状态: {ProfileDisplayName(chosen)}" :
                                $"This profile is already active: {ProfileDisplayName(chosen)}"));
                }
            }
            else
            {
                UpdateDiscordStatus();
                ShowNotification(ru ? "Плагин проверен. Всё на месте." :
                                 zh ? "插件检查完成，一切正常。" :
                                      "Plugin checked. Everything is in place.");
            }
        }
        catch (Exception ex)
        {
            ShowNotification(ru ? $"Ошибка проверки плагина: {ex.Message}" :
                             zh ? $"检查插件时出错: {ex.Message}" :
                                  $"Plugin check failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Shows the two profiles (Current Vencord / Translate AI) with their dates
    /// so the user can pick one explicitly after pressing "Check Plugin".
    /// </summary>
    private string? ShowDiscordProfilePicker()
    {
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        using var dialog = new Form
        {
            Text = ru ? "Выбор профиля Vencord" : zh ? "选择 Vencord 配置" : "Choose a Vencord profile",
            ClientSize = new Size(430, 230),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            BackColor = Color.FromArgb(32, 34, 37),
            ForeColor = Color.FromArgb(219, 222, 225),
            Font = new Font("Segoe UI", 9f)
        };

        var hint = new Label
        {
            Text = ru ? "Выберите, какой Vencord должен работать в Discord:" :
                   zh ? "请选择 Discord 中要使用的 Vencord：" :
                        "Choose which Vencord Discord should use:",
            Location = new Point(16, 14),
            Size = new Size(398, 22)
        };

        var list = new ListBox
        {
            Location = new Point(16, 40),
            Size = new Size(398, 120),
            BackColor = Color.FromArgb(44, 47, 51),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9.4f)
        };

        foreach (var item in _cbDiscordProfile.Items)
        {
            if (item is not DiscordProfileItem raw)
                continue;

            bool isActive = raw.Id == VencordProfiles.GetActive();
            list.Items.Add(new DiscordProfileItem
            {
                Id = raw.Id,
                Text = isActive
                    ? raw.Text + (ru ? "  ✓ активен" : zh ? "  ✓ 当前" : "  ✓ active")
                    : raw.Text
            });
        }
        string preferred = GetSelectedDiscordProfileId();
        int preferredIndex = -1;
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (list.Items[i] is DiscordProfileItem d && d.Id == preferred)
            {
                preferredIndex = i;
                break;
            }
        }
        if (preferredIndex < 0 && list.Items.Count > 0)
            preferredIndex = 0;
        if (preferredIndex >= 0)
            list.SelectedIndex = preferredIndex;

        var btnOk = new Button
        {
            Text = ru ? "Выбрать" : zh ? "选择" : "Select",
            DialogResult = DialogResult.OK,
            Location = new Point(228, 176),
            Size = new Size(90, 30),
            BackColor = Color.FromArgb(88, 101, 242),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnOk.FlatAppearance.BorderSize = 0;

        var btnCancel = new Button
        {
            Text = ru ? "Отмена" : zh ? "取消" : "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(324, 176),
            Size = new Size(90, 30),
            BackColor = Color.FromArgb(55, 60, 68),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnCancel.FlatAppearance.BorderSize = 0;

        dialog.AcceptButton = btnOk;
        dialog.CancelButton = btnCancel;
        dialog.Controls.Add(hint);
        dialog.Controls.Add(list);
        dialog.Controls.Add(btnOk);
        dialog.Controls.Add(btnCancel);

        return dialog.ShowDialog(this) == DialogResult.OK
            ? (list.SelectedItem as DiscordProfileItem)?.Id
            : null;
    }

    private void SwitchToSelectedDiscordProfile()
    {
        SwitchToDiscordProfile(GetSelectedDiscordProfileId());
    }

    private void SwitchToDiscordProfile(string id)
    {
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        if (string.IsNullOrEmpty(id) || id == VencordProfiles.NoneId)
            return;

        if (id == VencordProfiles.AiId && !VencordProfiles.AiUsable)
        {
            ShowNotification(ru ? "Профиль Translate AI не найден. Нажмите «Установить»." :
                             zh ? "未找到 Translate AI 配置。请点击“安装”。" :
                                  "Translate AI profile not found. Click Install.");
            return;
        }

        if (id == VencordProfiles.UserId && !VencordProfiles.UserUsable)
        {
            ShowNotification(ru ? "Ваш Vencord не найден или повреждён." :
                             zh ? "未找到您的 Vencord 或已损坏。" :
                                  "Your Vencord was not found or is damaged.");
            return;
        }

        string active = VencordProfiles.GetActive();
        if (id == active)
        {
            ShowNotification(ru ? "Этот профиль уже активен." :
                             zh ? "该配置已处于活动状态。" :
                                  "This profile is already active.");
            return;
        }

        try
        {
            bool wasRunning = false;
            try { wasRunning = Process.GetProcessesByName("Discord").Length > 0; } catch { }

            KillDiscordAndWait();
            VencordProfiles.SetActive(id);
            EnsureDiscordPatched();
            UpdateDiscordStatus();
            if (wasRunning)
                StartDiscord();

            ShowNotification(ru ? $"✅ Активен профиль: {ProfileDisplayName(id)}" :
                             zh ? $"✅ 当前配置: {ProfileDisplayName(id)}" :
                                  $"✅ Active profile: {ProfileDisplayName(id)}");
        }
        catch (Exception ex)
        {
            ShowNotification(ru ? $"Ошибка переключения: {ex.Message}" :
                             zh ? $"切换失败: {ex.Message}" :
                                  $"Switch failed: {ex.Message}");
        }
    }

    private void DeleteSelectedDiscordProfile()
    {
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        string selected = GetSelectedDiscordProfileId();
        if (selected == VencordProfiles.UserId)
        {
            MessageBox.Show(
                ru ? "Это ваш собственный Vencord. Удаление отключено, чтобы не потерять плагины и темы." :
                zh ? "这是您自己的 Vencord。为避免丢失插件和主题，删除已禁用。" :
                     "This is your own Vencord. Deletion is disabled to protect your plugins and themes.",
                ru ? "Защита профиля" : zh ? "配置保护" : "Profile protection",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (selected != VencordProfiles.AiId)
            return;

        string name = ProfileDisplayName(VencordProfiles.AiId);
        string confirm = ru
            ? $"Вы уверены, что хотите удалить плагин \"{name}\"?\n\nПрофиль будет удалён без возможности восстановления."
            : zh
                ? $"您确定要删除插件“{name}”吗？\n\n该配置将被永久删除。"
                : $"Are you sure you want to delete the \"{name}\" plugin?\n\nThis profile will be deleted permanently.";
        string title = ru ? "Удаление плагина" : zh ? "删除插件" : "Delete plugin";

        if (MessageBox.Show(confirm, title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        bool wasActive = VencordProfiles.GetActive() == VencordProfiles.AiId;
        bool wasRunning = false;
        try { wasRunning = Process.GetProcessesByName("Discord").Length > 0; } catch { }

        try
        {
            if (wasActive)
                KillDiscordAndWait();

            if (wasActive)
            {
                if (VencordProfiles.UserUsable)
                {
                    VencordProfiles.SetActive(VencordProfiles.UserId);
                    EnsureDiscordPatched();
                }
                else
                {
                    VencordProfiles.SetActive(VencordProfiles.NoneId);
                    RestoreVanillaAsar();
                }
            }

            if (Directory.Exists(VencordProfiles.AiDir))
                Directory.Delete(VencordProfiles.AiDir, true);
            VencordProfiles.Forget(VencordProfiles.AiId);

            if (wasActive && wasRunning)
                StartDiscord();

            UpdateDiscordStatus();
            ShowNotification(ru ? $"✅ Плагин \"{name}\" удалён." :
                             zh ? $"✅ 插件“{name}”已删除。" :
                                  $"✅ Plugin \"{name}\" deleted.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ru ? $"Ошибка удаления плагина: {ex.Message}" :
                             zh ? $"删除插件时出错: {ex.Message}" :
                                  $"Error deleting plugin: {ex.Message}",
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private string ProfileDisplayName(string id)
    {
        if (id == VencordProfiles.AiId)
            return "Translate AI";

        return _currentLang == "zh" ? "当前 Vencord" :
               _currentLang == "en" ? "Current Vencord" :
                                      "Текущий Vencord";
    }

    private void CreateAiProfile()
    {
        string aiDir = VencordProfiles.AiDir;
        Directory.CreateDirectory(aiDir);

        string userSettings = Path.Combine(VencordProfiles.UserDir, "settings");
        string aiSettings = Path.Combine(aiDir, "settings");
        if (Directory.Exists(userSettings) && !Directory.Exists(aiSettings))
            CopyDirectory(userSettings, aiSettings);

        string userThemes = Path.Combine(VencordProfiles.UserDir, "themes");
        string aiThemes = Path.Combine(aiDir, "themes");
        if (Directory.Exists(userThemes) && !Directory.Exists(aiThemes))
            CopyDirectory(userThemes, aiThemes);

        bool hadSettings = File.Exists(Path.Combine(aiSettings, "settings.json"));

        var asm = Assembly.GetExecutingAssembly();
        using Stream? stream = asm.GetManifestResourceStream("control_center.vencord.zip");
        if (stream == null)
            throw new InvalidOperationException("Embedded vencord.zip was not found.");

        ExtractVencordZip(stream, aiDir, hadSettings);
        ApplyTranslateSettings(Path.Combine(aiSettings, "settings.json"), hadSettings);
        VencordProfiles.Touch(VencordProfiles.AiId, updated: true, appVersion: AppVersion);
    }

    private void UpdateAiProfile()
    {
        string aiDir = VencordProfiles.AiDir;
        if (!Directory.Exists(aiDir) || !VencordProfiles.AiUsable)
        {
            CreateAiProfile();
            return;
        }

        string aiSettings = Path.Combine(aiDir, "settings");
        Directory.CreateDirectory(aiSettings);
        bool hadSettings = File.Exists(Path.Combine(aiSettings, "settings.json"));

        var asm = Assembly.GetExecutingAssembly();
        using Stream? stream = asm.GetManifestResourceStream("control_center.vencord.zip");
        if (stream == null)
            throw new InvalidOperationException("Embedded vencord.zip was not found.");

        string staging = Path.Combine(aiDir, ".dist.new");
        string oldDist = Path.Combine(aiDir, ".dist.old");
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
        if (Directory.Exists(oldDist)) Directory.Delete(oldDist, true);
        Directory.CreateDirectory(staging);

        try
        {
            ExtractVencordZip(stream, aiDir, hadSettings, staging);

            string distDir = Path.Combine(aiDir, "dist");
            bool movedOld = false;
            if (Directory.Exists(distDir))
            {
                Directory.Move(distDir, oldDist);
                movedOld = true;
            }

            try
            {
                Directory.Move(staging, distDir);
            }
            catch
            {
                if (movedOld && !Directory.Exists(distDir) && Directory.Exists(oldDist))
                {
                    try { Directory.Move(oldDist, distDir); } catch { }
                }
                throw;
            }

            if (Directory.Exists(oldDist))
                Directory.Delete(oldDist, true);

            ApplyTranslateSettings(Path.Combine(aiSettings, "settings.json"), hadSettings);
            VencordProfiles.Touch(VencordProfiles.AiId, updated: true, appVersion: AppVersion);
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
        }
    }

    private void ExtractVencordZip(Stream stream, string targetDir, bool hadSettings, string? distStagingDir = null)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;

            if (hadSettings &&
                entry.FullName.Equals("settings/settings.json", StringComparison.OrdinalIgnoreCase))
                continue;

            string relPath = entry.FullName.Replace('/', Path.DirectorySeparatorChar);

            if (entry.FullName.Equals("settings/quickCss.css", StringComparison.OrdinalIgnoreCase))
            {
                string cssPath = Path.Combine(targetDir, relPath);
                if (File.Exists(cssPath))
                {
                    MergeQuickCssEntry(cssPath, entry);
                    continue;
                }
            }

            string destPath;
            if (distStagingDir != null &&
                entry.FullName.StartsWith("dist/", StringComparison.OrdinalIgnoreCase))
            {
                string inner = entry.FullName.Substring("dist/".Length)
                    .Replace('/', Path.DirectorySeparatorChar);
                destPath = Path.Combine(distStagingDir, inner);
            }
            else
            {
                destPath = Path.Combine(targetDir, relPath);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            entry.ExtractToFile(destPath, true);
        }
    }

    private static void MergeQuickCssEntry(string cssPath, ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        MergeQuickCssBlock(cssPath, reader.ReadToEnd());
    }

    private static void MergeQuickCssBlock(string cssPath, string block)
    {
        const string marker = "/* === AI Translator (auto) === */";

        string existing = File.Exists(cssPath) ? File.ReadAllText(cssPath) : "";
        if (existing.Contains(marker, StringComparison.Ordinal))
            return;

        if (existing.Length > 0 && !existing.EndsWith("\n", StringComparison.Ordinal))
            existing += "\n";

        File.WriteAllText(cssPath, existing + "\n" + marker + "\n" + block + "\n");
    }

    private void ApplyTranslateSettings(string settingsJson, bool hadSettings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsJson)!);

        JsonObject root;
        try
        {
            root = File.Exists(settingsJson)
                ? JsonNode.Parse(File.ReadAllText(settingsJson))?.AsObject() ?? new JsonObject()
                : new JsonObject();
        }
        catch
        {
            // A damaged settings file must not block the installer.
            root = new JsonObject();
        }

        if (root["plugins"] is not JsonObject)
            root["plugins"] = new JsonObject();
        var plugins = root["plugins"]!.AsObject();

        if (plugins["Translate"] is not JsonObject)
            plugins["Translate"] = new JsonObject();
        var tr = plugins["Translate"]!.AsObject();

        tr["enabled"] = true;
        if (!tr.ContainsKey("autoTranslateIncoming")) tr["autoTranslateIncoming"] = true;
        if (!tr.ContainsKey("autoTranslate")) tr["autoTranslate"] = true;
        if (!tr.ContainsKey("service")) tr["service"] = "local_ai";
        if (!tr.ContainsKey("warhammerMode")) tr["warhammerMode"] = false;

        if (!hadSettings)
        {
            if (_currentLang == "en")
            {
                tr["receivedInput"] = "auto";
                tr["receivedOutput"] = "en";
                tr["sentInput"] = "en";
                tr["sentOutput"] = "ru";
            }
            else if (_currentLang == "zh")
            {
                tr["receivedInput"] = "auto";
                tr["receivedOutput"] = "zh-CN";
                tr["sentInput"] = "zh-CN";
                tr["sentOutput"] = "ru";
            }
            else
            {
                tr["receivedInput"] = "auto";
                tr["receivedOutput"] = "ru";
                tr["sentInput"] = "ru";
                tr["sentOutput"] = "en";
            }
        }

        tr["uiLanguage"] = _currentLang;

        // The AI profile ships its own prebuilt dist. Vencord's auto-updater must
        // not replace it with a stock build and silently remove the translator.
        root["autoUpdate"] = false;
        root["autoUpdateNotification"] = false;

        File.WriteAllText(settingsJson, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private void EnsureDiscordPatched()
    {
        string discordLocal = GetDiscordDir();
        if (!Directory.Exists(discordLocal))
            return;

        byte[] loader = BuildProfileLoaderAsar();

        foreach (string targetApp in Directory.GetDirectories(discordLocal, "app-*"))
        {
            string resources = Path.Combine(targetApp, "resources");
            if (!Directory.Exists(resources))
                continue;

            string appAsar = Path.Combine(resources, "app.asar");
            string backupAsar = Path.Combine(resources, "_app.asar");
            string appFolder = Path.Combine(resources, "app");

            // Legacy installers used resources\app. Move it aside instead of
            // deleting it, then let Electron load app.asar. If neither app.asar
            // nor _app.asar exists, resources\app may be the real unpacked
            // Discord app: never destroy it, just skip this folder.
            if (Directory.Exists(appFolder))
            {
                if (!File.Exists(appAsar) && !File.Exists(backupAsar))
                    continue;

                string backupFolder = appFolder + ".ai-translator.bak";
                if (Directory.Exists(backupFolder))
                    backupFolder += "-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try { Directory.Move(appFolder, backupFolder); } catch { }
            }

            if (File.Exists(appAsar) && !File.Exists(backupAsar))
            {
                if (new FileInfo(appAsar).Length > 1_000_000)
                    File.Move(appAsar, backupAsar);
            }
            else if (File.Exists(appAsar) && File.Exists(backupAsar))
            {
                if (new FileInfo(appAsar).Length > 1_000_000)
                {
                    File.Delete(backupAsar);
                    File.Move(appAsar, backupAsar);
                }
            }

            File.WriteAllBytes(appAsar, loader);
        }
    }

    private bool IsAiDistCurrent()
    {
        try
        {
            string renderer = Path.Combine(VencordProfiles.AiDir, "dist", "renderer.js");
            if (!File.Exists(renderer))
                return false;

            var asm = Assembly.GetExecutingAssembly();
            using Stream? stream = asm.GetManifestResourceStream("control_center.vencord.zip");
            if (stream == null)
                return true;

            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            ZipArchiveEntry? entry = archive.GetEntry("dist/renderer.js");
            if (entry == null)
                return true;

            var fi = new FileInfo(renderer);
            if (fi.Length != entry.Length)
                return false;

            using var entryStream = entry.Open();
            using var fileStream = File.OpenRead(renderer);
            using var sha = System.Security.Cryptography.SHA256.Create();
            byte[] expected = sha.ComputeHash(entryStream);
            byte[] actual = sha.ComputeHash(fileStream);
            return expected.AsSpan().SequenceEqual(actual);
        }
        catch
        {
            // Do not force repeated updates because of a transient IO error.
            return true;
        }
    }

    private bool IsAnyAppUnpatched()
    {
        try
        {
            string discordLocal = GetDiscordDir();
            if (!Directory.Exists(discordLocal))
                return false;

            foreach (string targetApp in Directory.GetDirectories(discordLocal, "app-*"))
            {
                string resources = Path.Combine(targetApp, "resources");
                if (!Directory.Exists(resources))
                    continue;

                string appAsar = Path.Combine(resources, "app.asar");
                string backupAsar = Path.Combine(resources, "_app.asar");

                if (Directory.Exists(Path.Combine(resources, "app")))
                {
                    if (File.Exists(appAsar) || File.Exists(backupAsar))
                        return true;
                }

                if (!File.Exists(appAsar))
                {
                    if (File.Exists(backupAsar))
                        return true;
                    continue;
                }

                if (!IsOurProfileLoader(appAsar))
                    return true;
            }
        }
        catch { }

        return false;
    }

    private void RestoreVanillaAsar()
    {
        try
        {
            string discordLocal = GetDiscordDir();
            if (!Directory.Exists(discordLocal))
                return;

            foreach (string targetApp in Directory.GetDirectories(discordLocal, "app-*"))
            {
                string resources = Path.Combine(targetApp, "resources");
                if (!Directory.Exists(resources))
                    continue;

                string appAsar = Path.Combine(resources, "app.asar");
                string backupAsar = Path.Combine(resources, "_app.asar");

                if (!File.Exists(backupAsar))
                    continue;

                try
                {
                    if (File.Exists(appAsar))
                        File.Delete(appAsar);
                    File.Move(backupAsar, appAsar);
                }
                catch { }
            }
        }
        catch { }
    }

    /// <summary>
    /// Discord's stable installation folder. The environment override keeps
    /// integration tests (and unusual portable layouts) away from the real
    /// installation while sharing one code path.
    /// </summary>
    private static string GetDiscordDir()
    {
        string? custom = Environment.GetEnvironmentVariable("AI_TRANSLATOR_DISCORD_DIR");
        if (!string.IsNullOrWhiteSpace(custom))
            return custom;

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Discord");
    }

    private static void KillDiscordAndWait()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "taskkill",
                Arguments = "/F /IM Discord.exe",
                CreateNoWindow = true,
                UseShellExecute = false
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(3000);
        }
        catch { }

        for (int i = 0; i < 30; i++)
        {
            try
            {
                if (Process.GetProcessesByName("Discord").Length == 0)
                    break;
            }
            catch { break; }

            Thread.Sleep(200);
        }

        Thread.Sleep(300);
    }

    private static void StartDiscord()
    {
        try
        {
            string discordDir = GetDiscordDir();
            string updateExe = Path.Combine(discordDir, "Update.exe");
            if (File.Exists(updateExe))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = updateExe,
                    Arguments = "--processStart Discord.exe",
                    UseShellExecute = true
                });
                return;
            }

            // Fallback for installs without Update.exe (portable/custom builds).
            var appDirs = Directory.GetDirectories(discordDir, "app-*");
            Array.Sort(appDirs);
            for (int i = appDirs.Length - 1; i >= 0; i--)
            {
                string exe = Path.Combine(appDirs[i], "Discord.exe");
                if (File.Exists(exe))
                {
                    Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true });
                    return;
                }
            }
        }
        catch { }
    }

    private static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var file in Directory.GetFiles(src))
        {
            File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
        }
        foreach (var dir in Directory.GetDirectories(src))
        {
            CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }
    }

    private string GetCurrentModelPath()
    {
        string defaultPath = Path.Combine(_baseDir, "models", ModelFilename);
        string configPath = Path.Combine(_baseDir, "config.json");
        if (File.Exists(configPath))
        {
            try
            {
                string json = File.ReadAllText(configPath);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("model_path", out var p))
                {
                    string val = p.GetString() ?? "";
                    if (!string.IsNullOrEmpty(val) && File.Exists(val))
                        return val;
                }
            }
            catch { }
        }
        return defaultPath;
    }

    private void ToggleOfficialModel()
    {
        string current = Path.GetFileName(GetCurrentModelPath());
        string targetFile = current.Equals(LightModelFilename, StringComparison.OrdinalIgnoreCase) 
            ? SmartModelFilename 
            : LightModelFilename;

        string targetPath = Path.Combine(_baseDir, "models", targetFile);
        if (File.Exists(targetPath))
        {
            SaveCustomModelPath(targetPath);
            UpdateModelStatus();

            bool ru = _currentLang == "ru";
            bool zh = _currentLang == "zh";

            if (_isServerHealthy)
            {
                ShowNotification(ru ? "Перезапуск сервера с выбранной моделью..." :
                                 zh ? "正在切换模型并重启服务..." :
                                      "Switching model and restarting server...");
                StopServer();
                Thread.Sleep(800);
                StartServer();
            }
            else
            {
                ShowNotification(ru ? $"Выбрана модель: {targetFile}" :
                                 zh ? $"已选择模型: {targetFile}" :
                                      $"Selected model: {targetFile}");
            }
        }
    }

    private void UpdateModelStatus()
    {
        string path = GetCurrentModelPath();
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        string fileName = Path.GetFileName(path);
        if (string.IsNullOrEmpty(fileName)) fileName = SmartModelFilename;

        _lblModelPath.Text = (ru ? "Файл: " : zh ? "文件: " : "File: ") + path;

        string smartPath = Path.Combine(_baseDir, "models", SmartModelFilename);
        string lightPath = Path.Combine(_baseDir, "models", LightModelFilename);

        bool smartExists = File.Exists(smartPath) && new FileInfo(smartPath).Length > 50 * 1024 * 1024;
        bool lightExists = File.Exists(lightPath) && new FileInfo(lightPath).Length > 50 * 1024 * 1024;

        if (File.Exists(path) && new FileInfo(path).Length > 50 * 1024 * 1024)
        {
            var info = new FileInfo(path);
            double gb = info.Length / (1024.0 * 1024.0 * 1024.0);

            _lblModelTitle.Text = ru ? $"2. Локальная нейросеть ({fileName})" :
                                  zh ? $"2. 本地大模型 ({fileName})" :
                                       $"2. Local AI Model ({fileName})";

            _lblServerHint.Text = ru ? 
                $"Модель: {fileName} в видеопамяти\nПеред запуском тяжелых 3D-игр нажмите «Остановить», чтобы освободить {Math.Ceiling(gb):F0} ГБ VRAM." :
                zh ?
                $"模型: {fileName} 载入显存\n在启动大型 3D 游戏前，点击“停止”可释放 {Math.Ceiling(gb):F0} GB 显存。" :
                $"Model: {fileName} in VRAM\nBefore launching heavy 3D games, click 'Stop' to release {Math.Ceiling(gb):F0} GB VRAM.";

            _lblModelStatus.Text = ru ? $"🟢 Готова ({gb:F2} ГБ)" :
                                   zh ? $"🟢 就绪 ({gb:F2} GB)" :
                                        $"🟢 Ready ({gb:F2} GB)";
            _lblModelStatus.ForeColor = Color.FromArgb(34, 197, 94);

            _btnOpenFolder.Text = ru ? "📂 Папка" : zh ? "📂 文件夹" : "📂 Folder";
            _btnOpenFolder.Location = new Point(244, 76);
            _btnOpenFolder.Size = new Size(130, 36);
            _btnOpenFolder.Visible = true;

            _btnBrowseModel.Text = ru ? "📁 Свой .gguf" : zh ? "📁 更改文件" : "📁 Browse";
            _btnBrowseModel.Location = new Point(384, 76);
            _btnBrowseModel.Size = new Size(140, 36);
            _btnBrowseModel.Visible = true;

            _btnDeleteModel.Text = ru ? $"🗑️ Удалить ({gb:F2} ГБ)" :
                                  zh ? $"🗑️ 删除 ({gb:F2} GB)" :
                                       $"🗑️ Delete ({gb:F2} GB)";
            _btnDeleteModel.Location = new Point(534, 76);
            _btnDeleteModel.Size = new Size(170, 36);
            _btnDeleteModel.Visible = true;

            if (smartExists && lightExists)
            {
                bool isActiveLight = fileName.Equals(LightModelFilename, StringComparison.OrdinalIgnoreCase);
                _btnQuickSwitch.Text = isActiveLight ?
                    (ru ? "🧠 Включить Qwen 7B" : zh ? "🧠 切换至 Qwen 7B" : "🧠 Switch to Qwen 7B") :
                    (ru ? "⚡ Включить Index 2B" : zh ? "⚡ 切换至 Index 2B" : "⚡ Switch to Index 2B");
                _btnQuickSwitch.Location = new Point(14, 76);
                _btnQuickSwitch.Size = new Size(220, 36);
                _btnQuickSwitch.Visible = true;
                _btnDownloadModel.Visible = false;
                _btnDownloadLight.Visible = false;
            }
            else if (!lightExists)
            {
                _btnDownloadLight.Text = ru ? "⚡ Скачать легкую (2 ГБ)" : zh ? "⚡ 下载轻量模型 (2 GB)" : "⚡ Download Light (2 GB)";
                _btnDownloadLight.Location = new Point(14, 76);
                _btnDownloadLight.Size = new Size(220, 36);
                _btnDownloadLight.Visible = true;
                _btnDownloadModel.Visible = false;
                _btnQuickSwitch.Visible = false;
            }
            else if (!smartExists)
            {
                _btnDownloadModel.Text = ru ? "🧠 Скачать умную (4.7 ГБ)" : zh ? "🧠 下载聪明大模型 (4.7 GB)" : "🧠 Download Smart (4.7 GB)";
                _btnDownloadModel.Location = new Point(14, 76);
                _btnDownloadModel.Size = new Size(220, 36);
                _btnDownloadModel.Visible = true;
                _btnDownloadLight.Visible = false;
                _btnQuickSwitch.Visible = false;
            }
            else
            {
                _btnDownloadModel.Visible = false;
                _btnDownloadLight.Visible = false;
                _btnQuickSwitch.Visible = false;
            }
        }
        else
        {
            _lblModelTitle.Text = ru ? "2. Локальная нейросеть (выберите модель для скачивания)" :
                                  zh ? "2. 本地大模型 (请选择要下载的模型)" :
                                       "2. Local AI Model (select model to download)";

            _lblServerHint.Text = ru ? 
                "Модель не загружена в видеопамять\nВыберите Умную (для мощных ПК) или Легкую (для ноутбуков/слабых карт)." :
                zh ?
                "模型未载入显存\n请选择聪明大模型 (推荐) 或游戏轻量模型 (低显存)。" :
                "Model not loaded in VRAM\nSelect Smart Model (recommended) or Light Gaming (low VRAM).";

            _lblModelStatus.Text = ru ? "🔴 Не скачана" : zh ? "🔴 未下载" : "🔴 Not downloaded";
            _lblModelStatus.ForeColor = Color.FromArgb(239, 68, 68);

            _btnDownloadModel.Text = ru ? "🧠 1. Умная (Qwen 7B ~4.7 ГБ)" :
                                     zh ? "🧠 1. 聪明模型 (Qwen 7B ~4.7 GB)" :
                                          "🧠 1. Smart (Qwen 7B ~4.7 GB)";
            _btnDownloadModel.Location = new Point(14, 76);
            _btnDownloadModel.Size = new Size(260, 36);
            _btnDownloadModel.Visible = true;

            _btnDownloadLight.Text = ru ? "⚡ 2. Легкая (Index 2B ~2.0 ГБ)" :
                                     zh ? "⚡ 2. 游戏轻量 (Index 2B ~2.0 GB)" :
                                          "⚡ 2. Light Gaming (Index 2B ~2.0 GB)";
            _btnDownloadLight.Location = new Point(284, 76);
            _btnDownloadLight.Size = new Size(260, 36);
            _btnDownloadLight.Visible = true;

            _btnBrowseModel.Text = ru ? "📁 Свой .gguf" : zh ? "📁 本地 .gguf" : "📁 Browse .gguf";
            _btnBrowseModel.Location = new Point(554, 76);
            _btnBrowseModel.Size = new Size(150, 36);
            _btnBrowseModel.Visible = true;

            _btnOpenFolder.Visible = false;
            _btnDeleteModel.Visible = false;
            _btnQuickSwitch.Visible = false;
        }
    }

    private void OpenModelFolder()
    {
        try
        {
            string path = GetCurrentModelPath();
            string modelsDir = Path.GetDirectoryName(path) ?? Path.Combine(_baseDir, "models");
            if (!Directory.Exists(modelsDir))
                Directory.CreateDirectory(modelsDir);

            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{path}\"",
                    UseShellExecute = true
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{modelsDir}\"",
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            ShowNotification($"Ошибка открытия папки: {ex.Message}");
        }
    }

    private void DeleteModelFile()
    {
        string path = GetCurrentModelPath();
        if (!File.Exists(path)) return;

        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        var info = new FileInfo(path);
        double gb = info.Length / (1024.0 * 1024.0 * 1024.0);

        string confirmMsg = ru ? $"Вы действительно хотите удалить файл нейросети ({gb:F2} ГБ), чтобы освободить место на диске?\n\nФайл:\n{path}\n\n(При необходимости вы сможете скачать модель заново в 1 клик или использовать бесплатный режим Google Translate)." :
                            zh ? $"您确定要删除此神经网络模型文件 ({gb:F2} GB) 以释放磁盘空间吗？\n\n文件:\n{path}\n\n(之后您随时可以重新一键下载，或直接使用无需服务器的谷歌翻译模式)。" :
                                 $"Are you sure you want to delete the neural model file ({gb:F2} GB) to free up disk space?\n\nFile:\n{path}\n\n(You can re-download it anytime in 1 click, or use online Google Translate mode without the model).";
        string confirmTitle = ru ? "Удаление модели" :
                              zh ? "删除模型" :
                                   "Delete Model";

        var res = MessageBox.Show(confirmMsg, confirmTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (res != DialogResult.Yes) return;

        try
        {
            if (_isServerHealthy)
            {
                StopServer();
                Thread.Sleep(1000);
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            string partFile = path + ".part";
            if (File.Exists(partFile))
            {
                try { File.Delete(partFile); } catch { }
            }

            string smartPath = Path.Combine(_baseDir, "models", SmartModelFilename);
            string lightPath = Path.Combine(_baseDir, "models", LightModelFilename);

            if (path.Equals(smartPath, StringComparison.OrdinalIgnoreCase) && File.Exists(lightPath))
            {
                SaveCustomModelPath(lightPath);
            }
            else if (path.Equals(lightPath, StringComparison.OrdinalIgnoreCase) && File.Exists(smartPath))
            {
                SaveCustomModelPath(smartPath);
            }
            else
            {
                SaveCustomModelPath("");
            }

            UpdateModelStatus();

            ShowNotification(ru ? $"✅ Файл модели удален. Освобождено {gb:F2} ГБ на диске!" :
                             zh ? $"✅ 模型文件已删除。已释放 {gb:F2} GB 磁盘空间！" :
                                  $"✅ Model file deleted. Freed {gb:F2} GB of disk space!");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ru ? $"Не удалось удалить файл (возможно, он занят другим процессом): {ex.Message}" :
                            zh ? $"无法删除文件 (可能正被其他进程占用): {ex.Message}" :
                                 $"Failed to delete file (may be locked by another process): {ex.Message}",
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BrowseModelFile()
    {
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        string modelsDir = Path.Combine(_baseDir, "models");
        if (!Directory.Exists(modelsDir))
        {
            try { Directory.CreateDirectory(modelsDir); } catch { }
        }

        using var ofd = new OpenFileDialog
        {
            Title = ru ? "Выберите файл модели нейросети (GGUF)" :
                    zh ? "选择本地大模型文件 (GGUF)" :
                         "Select AI Model File (GGUF)",
            Filter = "GGUF Models (*.gguf)|*.gguf|All Files (*.*)|*.*",
            InitialDirectory = modelsDir
        };
        if (ofd.ShowDialog() == DialogResult.OK)
        {
            SaveCustomModelPath(ofd.FileName);
            UpdateModelStatus();

            if (_isServerHealthy)
            {
                ShowNotification(ru ? "Перезапуск сервера с новой моделью..." :
                                 zh ? "正在使用新模型重启服务..." :
                                      "Restarting server with new model...");
                StopServer();
                Thread.Sleep(800);
                StartServer();
            }
            else
            {
                ShowNotification(ru ? "Модель выбрана! Нажмите «Запустить сервер»." :
                                 zh ? "模型已选定！点击“启动服务器”。" :
                                      "Model selected! Click 'Start Server'.");
            }
        }
    }

    private void LoadConfig()
    {
        string configPath = Path.Combine(_baseDir, "config.json");
        if (File.Exists(configPath))
        {
            try
            {
                string json = File.ReadAllText(configPath);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("lang", out var l))
                {
                    string val = l.GetString() ?? "";
                    if (val == "en" || val == "zh" || val == "ru")
                        _currentLang = val;
                }
            }
            catch { }
        }
        else
        {
            string sysLang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLower();
            if (sysLang == "zh") _currentLang = "zh";
            else if (sysLang == "ru") _currentLang = "ru";
            else _currentLang = "en";
        }
    }

    private void SaveConfig()
    {
        SaveCustomModelPath(GetCurrentModelPath());
    }

    private void SaveCustomModelPath(string path)
    {
        try
        {
            string configPath = Path.Combine(_baseDir, "config.json");
            JsonObject cfg;
            if (File.Exists(configPath))
                cfg = JsonNode.Parse(File.ReadAllText(configPath))?.AsObject() ?? new JsonObject();
            else
                cfg = new JsonObject();

            // Preserve unknown keys (for example discord_warhammer) instead of
            // dropping everything except model_path/lang.
            cfg["model_path"] = path;
            cfg["lang"] = _currentLang;

            File.WriteAllText(configPath, cfg.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void StartDownload(bool isLight = false)
    {
        if (_downloadCts != null && !_downloadCts.IsCancellationRequested)
            return;

        string modelsDir = Path.Combine(_baseDir, "models");
        Directory.CreateDirectory(modelsDir);

        string targetFilename = isLight ? LightModelFilename : SmartModelFilename;
        string targetUrl = isLight ? LightModelUrl : SmartModelUrl;
        long targetBytes = isLight ? LightModelBytes : SmartModelBytes;

        string destFile = Path.Combine(modelsDir, targetFilename);
        string partFile = destFile + ".part";

        _btnDownloadModel.Visible = false;
        _btnDownloadLight.Visible = false;
        _btnQuickSwitch.Visible = false;
        _btnBrowseModel.Visible = false;
        _btnOpenFolder.Visible = false;
        _btnDeleteModel.Visible = false;
        _pbDownload.Visible = true;
        _lblDownloadProgress.Visible = true;
        _btnCancelDownload.Visible = true;

        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();
        var ct = _downloadCts.Token;

        void SafeUi(Action act)
        {
            if (!IsDisposed && !_isExiting && IsHandleCreated)
            {
                try { BeginInvoke(act); } catch { }
            }
        }

        Task.Run(async () =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "curl.exe",
                    Arguments = $"-L -C - --fail --retry 5 --retry-delay 2 -o \"{partFile}\" \"{targetUrl}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                _curlDownloadProcess = Process.Start(psi);
                long lastBytes = File.Exists(partFile) ? new FileInfo(partFile).Length : 0;
                var lastTime = DateTime.UtcNow;

                while (_curlDownloadProcess != null && !_curlDownloadProcess.HasExited)
                {
                    await Task.Delay(500);

                    if (ct.IsCancellationRequested)
                    {
                        try { _curlDownloadProcess?.Kill(); } catch { }
                        break;
                    }

                    if (File.Exists(partFile))
                    {
                        var info = new FileInfo(partFile);
                        long currentBytes = info.Length;
                        var now = DateTime.UtcNow;
                        double elapsed = (now - lastTime).TotalSeconds;

                        if (elapsed >= 0.5)
                        {
                            double speedBps = Math.Max(0, (currentBytes - lastBytes) / elapsed);
                            lastBytes = currentBytes;
                            lastTime = now;

                            int percent = (int)Math.Clamp((currentBytes * 100) / targetBytes, 0, 100);
                            double mbDown = currentBytes / (1024.0 * 1024.0);
                            double mbTotal = targetBytes / (1024.0 * 1024.0);
                            double mbSpeed = speedBps / (1024.0 * 1024.0);

                            SafeUi(() =>
                            {
                                _pbDownload.Value = percent;
                                string tag = isLight ? "Index 2B" : "Qwen 7B";
                                _lblDownloadProgress.Text = $"Загрузка ({tag}): {mbDown:F1} / {mbTotal:F1} МБ ({percent}%) — {mbSpeed:F1} МБ/с";
                            });
                        }
                    }
                }

                if (_curlDownloadProcess != null)
                {
                    try { _curlDownloadProcess.WaitForExit(1000); } catch { }
                }

                int exitCode = _curlDownloadProcess?.HasExited == true ? _curlDownloadProcess.ExitCode : -1;
                try { _curlDownloadProcess?.Dispose(); } catch { }
                _curlDownloadProcess = null;
                _downloadCts?.Dispose();
                _downloadCts = null;

                if (exitCode == 0 && File.Exists(partFile))
                {
                    var finalInfo = new FileInfo(partFile);
                    long minAcceptable = isLight ? 1900000000L : 4500000000L;
                    if (finalInfo.Length >= minAcceptable)
                    {
                        if (File.Exists(destFile)) File.Delete(destFile);
                        File.Move(partFile, destFile);

                        SafeUi(() =>
                        {
                            _pbDownload.Visible = false;
                            _lblDownloadProgress.Visible = false;
                            _btnCancelDownload.Visible = false;
                            SaveCustomModelPath(destFile);
                            UpdateModelStatus();
                            bool ru = _currentLang == "ru";
                            bool zh = _currentLang == "zh";
                            ShowNotification(ru ? "Модель успешно загружена и готова к работе!" :
                                             zh ? "模型下载成功，已就绪！" :
                                                  "Model successfully downloaded and ready!");
                        });
                        return;
                    }
                }

                SafeUi(() =>
                {
                    _pbDownload.Visible = false;
                    _lblDownloadProgress.Visible = false;
                    _btnCancelDownload.Visible = false;
                    UpdateModelStatus();
                    bool ru = _currentLang == "ru";
                    bool zh = _currentLang == "zh";
                    ShowNotification(ru ? "Загрузка приостановлена." : zh ? "下载已暂停。" : "Download paused.");
                });
            }
            catch (Exception ex)
            {
                try { _curlDownloadProcess?.Dispose(); } catch { }
                _curlDownloadProcess = null;
                _downloadCts?.Dispose();
                _downloadCts = null;

                SafeUi(() =>
                {
                    _pbDownload.Visible = false;
                    _lblDownloadProgress.Visible = false;
                    _btnCancelDownload.Visible = false;
                    UpdateModelStatus();
                    ShowNotification($"Ошибка загрузки: {ex.Message}");
                });
            }
        });
    }

    private void CancelDownload()
    {
        _downloadCts?.Cancel();
    }

    private static bool IsAutostartEnabled()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string shortcutPath = Path.Combine(appData, @"Microsoft\Windows\Start Menu\Programs\Startup\AI_Translator.lnk");
        return File.Exists(shortcutPath);
    }

    private static void SetAutostart(bool enable)
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string shortcutPath = Path.Combine(appData, @"Microsoft\Windows\Start Menu\Programs\Startup\AI_Translator.lnk");

            if (enable)
            {
                string exePath = Application.ExecutablePath;
                string script = $"$ws = New-Object -ComObject WScript.Shell; $s = $ws.CreateShortcut('{shortcutPath}'); $s.TargetPath = '{exePath}'; $s.Arguments = '-minimized'; $s.Save()";
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = $"-NoProfile -Command \"{script}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using var p = Process.Start(psi);
                p?.WaitForExit(2000);
            }
            else
            {
                if (File.Exists(shortcutPath))
                    File.Delete(shortcutPath);
            }
        }
        catch { }
    }

    private async void CheckForUpdates(bool isManualClick = true)
    {
        if (_isUpdatingApp) return;

        try
        {
            if (isManualClick)
            {
                _btnCheckUpdate.Text = _currentLang == "zh" ? "⏳ 检查中..." : _currentLang == "en" ? "⏳ Checking..." : "⏳ Проверка...";
                _btnCheckUpdate.Cursor = Cursors.WaitCursor;
            }

            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AI-Translator-App");
            client.Timeout = TimeSpan.FromSeconds(10);

            string url = $"https://api.github.com/repos/{GitHubRepo}/releases/latest";
            var resp = await client.GetAsync(url);

            if (!resp.IsSuccessStatusCode)
            {
                if (isManualClick)
                {
                    ShowNotification(_currentLang == "zh" ? "未能连接到 GitHub Releases" : _currentLang == "en" ? "Failed to check GitHub releases" : "Релизы на GitHub пока не найдены или нет связи");
                }
                return;
            }

            string json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "" : "";
            string releaseName = root.TryGetProperty("name", out var nProp) ? nProp.GetString() ?? tagName : tagName;
            string body = root.TryGetProperty("body", out var bProp) ? bProp.GetString() ?? "" : "";

            // Find download URL for AI_Translator.exe
            string? downloadUrl = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string assetName = asset.GetProperty("name").GetString() ?? "";
                    if (assetName.Equals("AI_Translator.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }

            bool isNewer = IsVersionNewer(tagName, AppVersion);

            if (isNewer && !string.IsNullOrEmpty(downloadUrl))
            {
                _btnCheckUpdate.Text = $"⚡ {tagName}!";
                _btnCheckUpdate.BackColor = Color.FromArgb(249, 115, 22); // Orange alert

                string msg = _currentLang == "zh" ?
                    $"发现新版本 {tagName}!\n\n更新内容:\n{body}\n\n立即自动下载并更新程序？" :
                    _currentLang == "en" ?
                    $"New version {tagName} available!\n\nChangelog:\n{body}\n\nDownload and update now?" :
                    $"Доступна новая версия {tagName}!\n\nЧто нового:\n{body}\n\nСкачать и обновить программу сейчас?";

                var dialogRes = MessageBox.Show(msg, "AI Translator Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (dialogRes == DialogResult.Yes)
                {
                    await PerformSelfUpdateAsync(downloadUrl, tagName);
                }
            }
            else
            {
                _btnCheckUpdate.Text = _currentLang == "ru" ? "🔍 Проверить обновления" :
                                       _currentLang == "zh" ? "🔍 检查更新" :
                                            "🔍 Check for Updates";
                _btnCheckUpdate.BackColor = Color.FromArgb(55, 60, 68);

                if (isManualClick)
                {
                    if (!string.IsNullOrEmpty(downloadUrl))
                    {
                        string msg = _currentLang == "zh" ?
                            $"您已在使用最新版本 ({AppVersion})。\n是否重新下载最新 Release 覆盖更新？" :
                            _currentLang == "en" ?
                            $"You have the latest version ({AppVersion}).\nDo you want to re-download and reinstall the latest Release?" :
                            $"У вас уже установлена последняя версия ({AppVersion}).\nХотите принудительно перекачать свежую сборку с GitHub?";

                        var res = MessageBox.Show(msg, "AI Translator", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (res == DialogResult.Yes)
                        {
                            await PerformSelfUpdateAsync(downloadUrl, tagName);
                        }
                    }
                    else
                    {
                        ShowNotification(_currentLang == "zh" ? $"已是最新版本 ({AppVersion})" : _currentLang == "en" ? $"Already up to date ({AppVersion})" : $"Установлена актуальная версия ({AppVersion})");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (isManualClick)
            {
                ShowNotification("Ошибка проверки: " + ex.Message);
            }
        }
        finally
        {
            if (!_isUpdatingApp)
            {
                _btnCheckUpdate.Cursor = Cursors.Hand;
            }
        }
    }

    private async Task PerformSelfUpdateAsync(string downloadUrl, string newVersion)
    {
        if (_isUpdatingApp) return;

        string exePath = Environment.ProcessPath ?? Path.Combine(_baseDir, "AI_Translator.exe");
        string tempNewExe = Path.Combine(Path.GetTempPath(), $"AI_Translator_update_{Guid.NewGuid():N}.exe");
        string updaterScript = Path.Combine(Path.GetTempPath(), "ai_translator_updater.bat");

        _isUpdatingApp = true;
        _updateCts = new CancellationTokenSource();

        try
        {
            _btnCheckUpdate.Cursor = Cursors.WaitCursor;
            _btnCheckUpdate.BackColor = Color.FromArgb(37, 99, 235); // Vivid Blue Accent
            _btnCheckUpdate.ForeColor = Color.White;
            _btnCheckUpdate.Text = "⏳ 0%";
            _pbAppUpdate.Value = 0;
            _pbAppUpdate.Visible = true;

            _notificationTimer.Stop();
            _lblNotification.Text = _currentLang == "zh" ? "正在连接 GitHub..." : _currentLang == "en" ? "Connecting to GitHub..." : "Подключение к GitHub...";

            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AI-Translator-App");
            using var resp = await client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, _updateCts.Token);
            resp.EnsureSuccessStatusCode();

            long totalBytes = resp.Content.Headers.ContentLength ?? -1L;
            double totalMb = totalBytes > 0 ? totalBytes / (1024.0 * 1024.0) : 0;

            using (var contentStream = await resp.Content.ReadAsStreamAsync(_updateCts.Token))
            using (var fs = new FileStream(tempNewExe, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                byte[] buffer = new byte[81920];
                long totalRead = 0;
                int bytesRead;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                long lastUpdateTick = 0;

                while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, _updateCts.Token)) > 0)
                {
                    await fs.WriteAsync(buffer.AsMemory(0, bytesRead), _updateCts.Token);
                    totalRead += bytesRead;

                    if (sw.ElapsedMilliseconds - lastUpdateTick > 100 || (totalBytes > 0 && totalRead == totalBytes))
                    {
                        lastUpdateTick = sw.ElapsedMilliseconds;
                        double downloadedMb = totalRead / (1024.0 * 1024.0);
                        double elapsedSec = sw.Elapsed.TotalSeconds;
                        double speedMb = elapsedSec > 0.1 ? (downloadedMb / elapsedSec) : 0;

                        if (totalBytes > 0)
                        {
                            int pct = (int)Math.Clamp((totalRead * 100) / totalBytes, 0, 100);
                            _pbAppUpdate.Value = pct;
                            _btnCheckUpdate.Text = $"⏳ {pct}% ({downloadedMb:F0}/{totalMb:F0} МБ)";
                            _lblNotification.Text = _currentLang == "zh" ?
                                $"正在下载更新: {pct}% ({downloadedMb:F1}/{totalMb:F1} MB) — {speedMb:F1} MB/s" :
                                _currentLang == "en" ?
                                $"Downloading update: {pct}% ({downloadedMb:F1}/{totalMb:F1} MB) — {speedMb:F1} MB/s" :
                                $"Скачивание обновления {newVersion}: {pct}% ({downloadedMb:F1}/{totalMb:F1} МБ) — {speedMb:F1} МБ/с";
                        }
                        else
                        {
                            _btnCheckUpdate.Text = $"⏳ {downloadedMb:F1} МБ";
                            _lblNotification.Text = $"Скачивание: {downloadedMb:F1} МБ — {speedMb:F1} МБ/с";
                        }
                    }
                }
            }

            if (new FileInfo(tempNewExe).Length < 1024 * 1024)
            {
                throw new Exception("Скачанный файл повреждён или слишком мал.");
            }

            _pbAppUpdate.Value = 100;
            _btnCheckUpdate.BackColor = Color.FromArgb(22, 163, 74); // Success green
            _btnCheckUpdate.Text = "✅ Перезапуск...";
            _lblNotification.Text = _currentLang == "zh" ? "更新下载完成，正在重启..." : _currentLang == "en" ? "Update ready, restarting..." : "Обновление скачано! Перезапуск программы...";

            // Write batch updater
            int pid = Process.GetCurrentProcess().Id;
            string batContent = $@"@echo off
chcp 65001 >nul
timeout /t 1 /nobreak >nul
taskkill /F /PID {pid} >nul 2>&1
timeout /t 1 /nobreak >nul
copy /y ""{tempNewExe}"" ""{exePath}"" >nul
start """" ""{exePath}""
del ""{tempNewExe}"" >nul 2>&1
(goto) 2>nul & del ""%~f0""
";
            File.WriteAllText(updaterScript, batContent, new UTF8Encoding(false));

            Process.Start(new ProcessStartInfo
            {
                FileName = updaterScript,
                UseShellExecute = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            _isExiting = true;
            Application.Exit();
        }
        catch (OperationCanceledException)
        {
            try { if (File.Exists(tempNewExe)) File.Delete(tempNewExe); } catch { }
            _pbAppUpdate.Visible = false;
            _btnCheckUpdate.Text = _currentLang == "ru" ? "🔍 Проверить обновления" :
                                   _currentLang == "zh" ? "🔍 检查更新" :
                                        "🔍 Check for Updates";
            _btnCheckUpdate.BackColor = Color.FromArgb(55, 60, 68);
            _btnCheckUpdate.Cursor = Cursors.Hand;
            ShowNotification("Скачивание обновления отменено.");
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tempNewExe)) File.Delete(tempNewExe); } catch { }
            _pbAppUpdate.Visible = false;
            _btnCheckUpdate.Text = _currentLang == "ru" ? "🔍 Проверить обновления" :
                                   _currentLang == "zh" ? "🔍 检查更新" :
                                        "🔍 Check for Updates";
            _btnCheckUpdate.BackColor = Color.FromArgb(55, 60, 68);
            _btnCheckUpdate.Cursor = Cursors.Hand;
            MessageBox.Show("Ошибка обновления: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _isUpdatingApp = false;
            _updateCts?.Dispose();
            _updateCts = null;
        }
    }

    private static bool IsVersionNewer(string remoteTag, string localTag)
    {
        try
        {
            string r = remoteTag.TrimStart('v', 'V').Trim();
            string l = localTag.TrimStart('v', 'V').Trim();
            if (Version.TryParse(r, out var vr) && Version.TryParse(l, out var vl))
            {
                return vr > vl;
            }
            return !string.Equals(remoteTag, localTag, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    // ==========================================
    // Quick Translate Side Panel Implementation
    // ==========================================
    private void CreateSideTranslatorPanel()
    {
        _pnlSideTranslator = new Panel
        {
            Dock = DockStyle.Left,
            Width = SidePanelWidth,
            BackColor = Color.FromArgb(24, 25, 29),
            ForeColor = Color.White,
            Visible = false,
            Padding = new Padding(14)
        };

        // Right separator border
        _pnlSideTranslator.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(45, 49, 58), 1);
            e.Graphics.DrawLine(pen, _pnlSideTranslator.Width - 1, 0, _pnlSideTranslator.Width - 1, _pnlSideTranslator.Height);
        };

        // Header: Title + Close Button
        _lblSideTitle = new Label
        {
            Text = "📝 Ручной перевод",
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(14, 12),
            Size = new Size(280, 26),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _btnCloseSide = new Button
        {
            Text = "✕",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(45, 49, 58),
            ForeColor = Color.FromArgb(200, 205, 215),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(28, 28),
            Location = new Point(338, 10),
            Cursor = Cursors.Hand
        };
        _btnCloseSide.FlatAppearance.BorderSize = 0;
        _btnCloseSide.Click += (s, e) => CloseSidePanel();

        // Top Bar: Source Language (Auto-detect) + Paste + Clear
        _cbSourceLanguage = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.FromArgb(36, 39, 45),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(14, 44),
            Size = new Size(165, 28)
        };

        _btnSidePaste = new Button
        {
            Text = "📋 Вставить",
            Font = new Font("Segoe UI", 8.8f),
            BackColor = Color.FromArgb(45, 49, 58),
            ForeColor = Color.FromArgb(220, 225, 235),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(92, 28),
            Location = new Point(184, 44),
            Cursor = Cursors.Hand
        };
        _btnSidePaste.FlatAppearance.BorderSize = 0;
        _btnSidePaste.Click += async (s, e) =>
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    var img = Clipboard.GetImage();
                    if (img != null)
                    {
                        using var bmp = new Bitmap(img);
                        await ProcessSideOcrImageAsync(bmp);
                        return;
                    }
                }

                if (Clipboard.ContainsText())
                {
                    string paste = Clipboard.GetText();
                    _txtSideInput.Text = paste;
                    _txtSideInput.SelectionStart = _txtSideInput.Text.Length;
                    _txtSideInput.Focus();
                }
            }
            catch { }
        };

        _btnSideClear = new Button
        {
            Text = "✕ Очистить",
            Font = new Font("Segoe UI", 8.5f),
            BackColor = Color.FromArgb(38, 41, 48),
            ForeColor = Color.FromArgb(156, 163, 175),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(86, 28),
            Location = new Point(280, 44),
            Cursor = Cursors.Hand
        };
        _btnSideClear.FlatAppearance.BorderSize = 0;
        _btnSideClear.Click += (s, e) =>
        {
            _autoTranslateDebounceTimer?.Stop();
            _autoTranslateDebounceTimer?.Dispose();
            _autoTranslateDebounceTimer = null;
            _lastTranslatedText = "";
            _txtSideInput.Text = "";
            _txtSideOutput.Text = "";
            _lblSideStatus.Text = "";
            _lastTranslatedImage?.Dispose();
            _lastTranslatedImage = null;
            if (_picSideOutput != null)
            {
                _picSideOutput.Image = null;
                _picSideOutput.Visible = false;
            }
            if (_txtSideOutput != null) _txtSideOutput.Visible = true;
            if (_btnToggleOutputMode != null) _btnToggleOutputMode.Visible = false;
            _btnSideCopy.Text = _currentLang switch { "zh" => "📋 复制", "en" => "📋 Copy", _ => "📋 Скопировать" };
            _isWarhammerModeEnabled = false;
            UpdateWarhammerButtonStyle();
            _txtSideInput.Focus();
        };

        // Top Box: Input TextBox (Height = 195)
        _txtSideInput = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 9.5f),
            BackColor = Color.FromArgb(32, 34, 39),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(14, 76),
            Size = new Size(352, 195),
            AllowDrop = true
        };
        _txtSideInput.KeyDown += async (s, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                _ = PerformQuickTranslationAsync();
            }
            else if (e.Control && e.KeyCode == Keys.V)
            {
                try
                {
                    if (Clipboard.ContainsImage())
                    {
                        e.SuppressKeyPress = true;
                        var img = Clipboard.GetImage();
                        if (img != null)
                        {
                            using var bmp = new Bitmap(img);
                            await ProcessSideOcrImageAsync(bmp);
                        }
                    }
                }
                catch { }
            }
        };
        _txtSideInput.DragEnter += (s, e) =>
        {
            if (e.Data != null && (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Text)))
                e.Effect = DragDropEffects.Copy;
        };
        _txtSideInput.DragDrop += async (s, e) =>
        {
            try
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
                    if (files.Length > 0 && File.Exists(files[0]))
                    {
                        string ext = Path.GetExtension(files[0]).ToLower();
                        if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp")
                        {
                            using var fs = new FileStream(files[0], FileMode.Open, FileAccess.Read);
                            using var bmp = new Bitmap(fs);
                            await ProcessSideOcrImageAsync(bmp);
                            return;
                        }
                    }
                }
            }
            catch { }
        };

        // Auto-translate listener with debounce & 1-to-1 unchanged text suppression
        _txtSideInput.TextChanged += (s, e) =>
        {
            if (!_isAutoTranslateEnabled) return;

            string current = _txtSideInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(current))
            {
                _txtSideOutput.Text = "";
                _lblSideStatus.Text = "";
                _lastTranslatedText = "";
                return;
            }

            // If text is 1-in-1 unchanged, do not translate!
            if (current == _lastTranslatedText)
            {
                return;
            }

            if (_autoTranslateDebounceTimer == null)
            {
                _autoTranslateDebounceTimer = new System.Windows.Forms.Timer { Interval = 450 };
                _autoTranslateDebounceTimer.Tick += (ts, te) =>
                {
                    _autoTranslateDebounceTimer?.Stop();

                    if (!_isAutoTranslateEnabled) return;
                    string toTrans = _txtSideInput.Text.Trim();
                    if (!string.IsNullOrWhiteSpace(toTrans) && toTrans != _lastTranslatedText)
                    {
                        _ = PerformQuickTranslationAsync();
                    }
                };
            }
            _autoTranslateDebounceTimer.Stop();
            _autoTranslateDebounceTimer.Start();
        };

        // Middle Row: Prominent Translate Button + Auto-translate Toggle Button
        _btnSideTranslate = new Button
        {
            Text = "⚡ Перевести (Ctrl+Enter)",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(59, 130, 246),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(224, 34),
            Location = new Point(14, 277),
            Cursor = Cursors.Hand
        };
        _btnSideTranslate.FlatAppearance.BorderSize = 0;
        _btnSideTranslate.Click += (s, e) => _ = PerformQuickTranslationAsync();

        _btnAutoTranslate = new Button
        {
            Text = "⚡ Авто: ВЫКЛ",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            BackColor = Color.FromArgb(45, 49, 58),
            ForeColor = Color.FromArgb(160, 165, 175),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(122, 34),
            Location = new Point(244, 277),
            Cursor = Cursors.Hand
        };
        _btnAutoTranslate.FlatAppearance.BorderSize = 0;
        _btnAutoTranslate.Click += (s, e) =>
        {
            _isAutoTranslateEnabled = !_isAutoTranslateEnabled;
            UpdateAutoTranslateButtonStyle();

            if (_isAutoTranslateEnabled)
            {
                string text = _txtSideInput.Text.Trim();
                if (!string.IsNullOrWhiteSpace(text) && text != _lastTranslatedText)
                {
                    _ = PerformQuickTranslationAsync();
                }
            }
            else
            {
                _autoTranslateDebounceTimer?.Stop();
                _autoTranslateDebounceTimer?.Dispose();
                _autoTranslateDebounceTimer = null;
            }
        };

        // Warhammer 40k Mode Toggle Button
        _btnWarhammerMode = new Button
        {
            Text = "⚙️ Warhammer 40k: ВЫКЛ",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            BackColor = Color.FromArgb(36, 39, 46),
            ForeColor = Color.FromArgb(156, 163, 175),
            FlatStyle = FlatStyle.Flat,
            Size = new Size(352, 28),
            Location = new Point(14, 316),
            Cursor = Cursors.Hand
        };
        _btnWarhammerMode.FlatAppearance.BorderSize = 0;
        _btnWarhammerMode.Click += (s, e) =>
        {
            _isWarhammerModeEnabled = !_isWarhammerModeEnabled;
            UpdateWarhammerButtonStyle();

            string text = _txtSideInput.Text.Trim();
            if (!string.IsNullOrWhiteSpace(text))
            {
                _lastTranslatedText = "";
                _ = PerformQuickTranslationAsync();
            }
        };

        // Status Label under the button
        _lblSideStatus = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(156, 163, 175),
            Location = new Point(14, 348),
            Size = new Size(352, 18),
            TextAlign = ContentAlignment.MiddleLeft
        };

        // Bottom Bar: Target Language Selection ("На язык:") + Swap + Large Copy Button
        _lblTargetLang = new Label
        {
            Text = "На язык:",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(156, 163, 175),
            Location = new Point(14, 373),
            Size = new Size(52, 22),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _cbTargetLanguage = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.FromArgb(36, 39, 45),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(68, 370),
            Size = new Size(100, 28)
        };

        _btnSwapLanguages = new Button
        {
            Text = "⇄",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(45, 49, 58),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(32, 28),
            Location = new Point(172, 370),
            Cursor = Cursors.Hand
        };
        _btnSwapLanguages.FlatAppearance.BorderSize = 0;
        _btnSwapLanguages.Click += (s, e) => SwapTranslationDirection();

        _btnToggleOutputMode = new Button
        {
            Text = "🖼️",
            Font = new Font("Segoe UI", 9.5f),
            BackColor = Color.FromArgb(74, 108, 247),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(38, 30),
            Location = new Point(206, 368),
            Cursor = Cursors.Hand,
            Visible = false
        };
        _btnToggleOutputMode.FlatAppearance.BorderSize = 0;
        _btnToggleOutputMode.Click += (s, e) =>
        {
            if (_lastTranslatedImage == null) return;
            bool showImg = !_picSideOutput.Visible;
            _picSideOutput.Visible = showImg;
            _txtSideOutput.Visible = !showImg;
            _btnToggleOutputMode.Text = showImg ? "🖼️" : "📝";
            _btnToggleOutputMode.BackColor = showImg ? Color.FromArgb(74, 108, 247) : Color.FromArgb(45, 49, 58);
            _btnSideCopy.Text = showImg
                ? (_currentLang switch { "zh" => "📋 复制图片", "en" => "📋 Copy Image", _ => "📋 Копировать картинку" })
                : (_currentLang switch { "zh" => "📋 复制", "en" => "📋 Copy", _ => "📋 Скопировать" });
        };

        // Extra wide & large copy button so it's effortless to click!
        _btnSideCopy = new Button
        {
            Text = "📋 Скопировать",
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(118, 30),
            Location = new Point(248, 368),
            Cursor = Cursors.Hand
        };
        _btnSideCopy.FlatAppearance.BorderSize = 0;
        _btnSideCopy.Click += (s, e) =>
        {
            if (_picSideOutput.Visible && _lastTranslatedImage != null)
            {
                try
                {
                    Clipboard.SetImage(_lastTranslatedImage);
                    ShowNotification(_currentLang switch { "zh" => "翻译图片已复制！", "en" => "Translated image copied!", _ => "Переведенная картинка скопирована в буфер!" });
                }
                catch { }
            }
            else
            {
                string outText = _txtSideOutput.Text;
                if (!string.IsNullOrWhiteSpace(outText))
                {
                    try
                    {
                        Clipboard.SetText(outText);
                        ShowNotification(_currentLang switch { "zh" => "翻译结果已复制！", "en" => "Translation copied!", _ => "Перевод скопирован в буфер!" });
                    }
                    catch { }
                }
            }
        };

        // Bottom Box: Output TextBox (Height = 262)
        _txtSideOutput = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 9.5f),
            BackColor = Color.FromArgb(18, 19, 22),
            ForeColor = Color.FromArgb(240, 243, 250),
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(14, 404),
            Size = new Size(352, 262)
        };

        // Bottom PictureBox: Output Image (Height = 262)
        _picSideOutput = new PictureBox
        {
            Location = new Point(14, 404),
            Size = new Size(352, 262),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(18, 19, 22),
            BorderStyle = BorderStyle.FixedSingle,
            Cursor = Cursors.Hand,
            Visible = false
        };
        _picSideOutput.Click += (s, e) =>
        {
            if (_lastTranslatedImage != null)
            {
                try
                {
                    Clipboard.SetImage(_lastTranslatedImage);
                    ShowNotification(_currentLang switch { "zh" => "翻译图片已复制到剪贴板！", "en" => "Translated image copied!", _ => "Картинка скопирована в буфер!" });
                }
                catch { }
            }
        };
        _picSideOutput.DoubleClick += (s, e) =>
        {
            if (_lastTranslatedImage != null)
            {
                try
                {
                    string tmp = Path.Combine(Path.GetTempPath(), $"translated_screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
                    _lastTranslatedImage.Save(tmp, ImageFormat.Png);
                    Process.Start(new ProcessStartInfo(tmp) { UseShellExecute = true });
                }
                catch { }
            }
        };

        // Bottom Hint Label
        _lblSideHint = new Label
        {
            Text = "💡 Термины Starsector, сленг и фракции",
            Font = new Font("Segoe UI", 8f),
            ForeColor = Color.FromArgb(107, 114, 128),
            Location = new Point(14, 672),
            Size = new Size(352, 20),
            TextAlign = ContentAlignment.MiddleCenter
        };

        PopulateTranslateLanguages();
        UpdateAutoTranslateButtonStyle();
        UpdateWarhammerButtonStyle();

        _pnlSideTranslator.Controls.Add(_lblSideTitle);
        _pnlSideTranslator.Controls.Add(_btnCloseSide);
        _pnlSideTranslator.Controls.Add(_cbSourceLanguage);
        _pnlSideTranslator.Controls.Add(_btnSidePaste);
        _pnlSideTranslator.Controls.Add(_btnSideClear);
        _pnlSideTranslator.Controls.Add(_txtSideInput);
        _pnlSideTranslator.Controls.Add(_btnSideTranslate);
        _pnlSideTranslator.Controls.Add(_btnAutoTranslate);
        _pnlSideTranslator.Controls.Add(_btnWarhammerMode);
        _pnlSideTranslator.Controls.Add(_lblSideStatus);
        _pnlSideTranslator.Controls.Add(_lblTargetLang);
        _pnlSideTranslator.Controls.Add(_cbTargetLanguage);
        _pnlSideTranslator.Controls.Add(_btnSwapLanguages);
        _pnlSideTranslator.Controls.Add(_btnToggleOutputMode);
        _pnlSideTranslator.Controls.Add(_btnSideCopy);
        _pnlSideTranslator.Controls.Add(_txtSideOutput);
        _pnlSideTranslator.Controls.Add(_picSideOutput);
        _pnlSideTranslator.Controls.Add(_lblSideHint);
    }

    private void UpdateWarhammerButtonStyle()
    {
        if (_btnWarhammerMode == null) return;
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        if (_isWarhammerModeEnabled)
        {
            _btnWarhammerMode.BackColor = Color.FromArgb(140, 29, 29); // Gothic Imperial Crimson
            _btnWarhammerMode.ForeColor = Color.FromArgb(254, 240, 138); // Pale Gold
            _btnWarhammerMode.Text = ru ? "⚔️ Warhammer 40k: ВКЛ" : zh ? "⚔️ 战锤40K模式: 开启" : "⚔️ Warhammer 40k: ON";
        }
        else
        {
            _btnWarhammerMode.BackColor = Color.FromArgb(36, 39, 46);
            _btnWarhammerMode.ForeColor = Color.FromArgb(156, 163, 175);
            _btnWarhammerMode.Text = ru ? "⚙️ Warhammer 40k: ВЫКЛ" : zh ? "⚙️ 战锤40K模式: 关闭" : "⚙️ Warhammer 40k: OFF";
        }
    }

    private void UpdateAutoTranslateButtonStyle()
    {
        if (_btnAutoTranslate == null) return;
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        if (_isAutoTranslateEnabled)
        {
            _btnAutoTranslate.BackColor = Color.FromArgb(16, 185, 129); // Vibrant emerald green
            _btnAutoTranslate.ForeColor = Color.White;
            _btnAutoTranslate.Text = ru ? "⚡ Авто: ВКЛ" : zh ? "⚡ 自动: 开启" : "⚡ Auto: ON";
        }
        else
        {
            _btnAutoTranslate.BackColor = Color.FromArgb(45, 49, 58);
            _btnAutoTranslate.ForeColor = Color.FromArgb(160, 165, 175);
            _btnAutoTranslate.Text = ru ? "⚡ Авто: ВЫКЛ" : zh ? "⚡ 自动: 关闭" : "⚡ Auto: OFF";
        }
    }

    private void PopulateTranslateLanguages()
    {
        if (_cbSourceLanguage == null || _cbTargetLanguage == null) return;

        int prevSrcIdx = _cbSourceLanguage.SelectedIndex;
        int prevTgtIdx = _cbTargetLanguage.SelectedIndex;

        _cbSourceLanguage.Items.Clear();
        _cbTargetLanguage.Items.Clear();

        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        // Source: Auto-detect + specific languages
        _cbSourceLanguage.Items.Add(ru ? "🌐 Автоопределение" : zh ? "🌐 自动检测" : "🌐 Auto-detect");
        _cbSourceLanguage.Items.Add("🇬🇧 English");
        _cbSourceLanguage.Items.Add("🇷🇺 Русский");
        _cbSourceLanguage.Items.Add(ru ? "🇨🇳 Китайский" : zh ? "🇨🇳 中文" : "🇨🇳 Chinese");
        _cbSourceLanguage.Items.Add(ru ? "🇩🇪 Немецкий" : zh ? "🇩🇪 德语" : "🇩🇪 German");
        _cbSourceLanguage.Items.Add(ru ? "🇫🇷 Французский" : zh ? "🇫🇷 法语" : "🇫🇷 French");
        _cbSourceLanguage.Items.Add(ru ? "🇯🇵 Японский" : zh ? "🇯🇵 日语" : "🇯🇵 Japanese");

        // Target: specific languages (default Russian)
        _cbTargetLanguage.Items.Add("🇷🇺 Русский");
        _cbTargetLanguage.Items.Add("🇬🇧 English");
        _cbTargetLanguage.Items.Add(ru ? "🇨🇳 Китайский" : zh ? "🇨🇳 中文" : "🇨🇳 Chinese");
        _cbTargetLanguage.Items.Add(ru ? "🇩🇪 Немецкий" : zh ? "🇩🇪 德语" : "🇩🇪 German");
        _cbTargetLanguage.Items.Add(ru ? "🇫🇷 Французский" : zh ? "🇫🇷 法语" : "🇫🇷 French");
        _cbTargetLanguage.Items.Add(ru ? "🇯🇵 Японский" : zh ? "🇯🇵 日语" : "🇯🇵 Japanese");

        _cbSourceLanguage.SelectedIndex = (prevSrcIdx >= 0 && prevSrcIdx < _cbSourceLanguage.Items.Count) ? prevSrcIdx : 0;
        _cbTargetLanguage.SelectedIndex = (prevTgtIdx >= 0 && prevTgtIdx < _cbTargetLanguage.Items.Count) ? prevTgtIdx : 0;
    }

    private string GetSelectedSourceLangCode()
    {
        return _cbSourceLanguage?.SelectedIndex switch
        {
            1 => "en",
            2 => "ru",
            3 => "zh-CN",
            4 => "de",
            5 => "fr",
            6 => "ja",
            _ => "auto"
        };
    }

    private string GetSelectedTargetLangCode()
    {
        return _cbTargetLanguage?.SelectedIndex switch
        {
            1 => "en",
            2 => "zh-CN",
            3 => "de",
            4 => "fr",
            5 => "ja",
            _ => "ru"
        };
    }

    private void SetSourceLangCode(string code)
    {
        if (_cbSourceLanguage == null) return;
        _cbSourceLanguage.SelectedIndex = code.ToLowerInvariant() switch
        {
            "en" => 1,
            "ru" => 2,
            "zh" or "zh-cn" => 3,
            "de" => 4,
            "fr" => 5,
            "ja" => 6,
            _ => 0
        };
    }

    private void SetTargetLangCode(string code)
    {
        if (_cbTargetLanguage == null) return;
        _cbTargetLanguage.SelectedIndex = code.ToLowerInvariant() switch
        {
            "en" => 1,
            "zh" or "zh-cn" => 2,
            "de" => 3,
            "fr" => 4,
            "ja" => 5,
            _ => 0
        };
    }

    private void SwapTranslationDirection()
    {
        string src = GetSelectedSourceLangCode();
        string tgt = GetSelectedTargetLangCode();

        if (src == "auto")
        {
            SetSourceLangCode(tgt);
            SetTargetLangCode(tgt == "ru" ? "en" : "ru");
        }
        else
        {
            SetSourceLangCode(tgt);
            SetTargetLangCode(src);
        }

        string outText = _txtSideOutput.Text.Trim();
        if (!string.IsNullOrWhiteSpace(outText))
        {
            _txtSideInput.Text = outText;
            _txtSideOutput.Text = "";
            _lblSideStatus.Text = "";
            _lastTranslatedText = "";
            _txtSideInput.Focus();
        }
    }

    private void ToggleSidePanel()
    {
        if (!_isSidePanelOpen)
        {
            _savedFormLeft = this.Left;
            var screen = Screen.FromControl(this).WorkingArea;
            int newLeft = this.Left - SidePanelWidth;
            if (newLeft < screen.Left)
                newLeft = screen.Left;

            this.SuspendLayout();
            _pnlSideTranslator.Visible = true;
            this.Left = newLeft;
            this.Width = BaseFormWidth + SidePanelWidth;
            _isSidePanelOpen = true;

            UpdateSidePanelTexts();
            _btnToggleSidePanel.Text = _currentLang switch { "zh" => "▶ 隐藏面板", "en" => "▶ Hide Manual", _ => "▶ Скрыть переводчик" };
            _btnToggleSidePanel.BackColor = Color.FromArgb(79, 70, 229);

            this.ResumeLayout(true);
            _txtSideInput.Focus();
        }
        else
        {
            CloseSidePanel();
        }
    }

    private void CloseSidePanel()
    {
        if (!_isSidePanelOpen) return;

        this.SuspendLayout();
        _isSidePanelOpen = false;

        // 1. Cancel in-flight translation & debounce timers
        try
        {
            _quickTransCancelSource?.Cancel();
            _quickTransCancelSource?.Dispose();
        }
        catch { }
        _quickTransCancelSource = null;

        _autoTranslateDebounceTimer?.Stop();
        _autoTranslateDebounceTimer?.Dispose();
        _autoTranslateDebounceTimer = null;

        // 2. Clear all text, cached buffers & reset auto-translate state as requested by user
        _txtSideInput.Text = "";
        _txtSideOutput.Text = "";
        _lblSideStatus.Text = "";
        _lastTranslatedText = "";
        _isAutoTranslateEnabled = false;
        UpdateAutoTranslateButtonStyle();
        _isWarhammerModeEnabled = false;
        UpdateWarhammerButtonStyle();

        _lastTranslatedImage?.Dispose();
        _lastTranslatedImage = null;
        if (_picSideOutput != null)
        {
            _picSideOutput.Image = null;
            _picSideOutput.Visible = false;
        }
        if (_txtSideOutput != null) _txtSideOutput.Visible = true;
        if (_btnToggleOutputMode != null) _btnToggleOutputMode.Visible = false;
        _btnSideCopy.Text = _currentLang switch { "zh" => "📋 复制", "en" => "📋 Copy", _ => "📋 Скопировать" };

        // 3. Hide side panel and restore exact form size and screen position
        _pnlSideTranslator.Visible = false;
        this.Width = BaseFormWidth;

        var screen = Screen.FromControl(this).WorkingArea;
        int targetLeft = _savedFormLeft >= 0 ? _savedFormLeft : (this.Left + SidePanelWidth);
        if (targetLeft + BaseFormWidth > screen.Right)
            targetLeft = screen.Right - BaseFormWidth;
        if (targetLeft < screen.Left)
            targetLeft = screen.Left;
        this.Left = targetLeft;

        _btnToggleSidePanel.Text = _currentLang switch { "zh" => "◀ 手动翻译", "en" => "◀ Manual Translate", _ => "◀ Ручной перевод" };
        _btnToggleSidePanel.BackColor = Color.FromArgb(55, 60, 68);

        this.ResumeLayout(true);

        // 4. Clean up memory and working set
        try
        {
            GC.Collect(1, GCCollectionMode.Forced, false);
            SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
        }
        catch { }
    }

    private void UpdateSidePanelTexts()
    {
        if (_pnlSideTranslator == null) return;
        bool ru = _currentLang == "ru";
        bool zh = _currentLang == "zh";

        _btnToggleSidePanel.Text = _isSidePanelOpen ?
            (ru ? "▶ Скрыть переводчик" : zh ? "▶ 隐藏面板" : "▶ Hide Manual") :
            (ru ? "◀ Ручной перевод" : zh ? "◀ 手动翻译" : "◀ Manual Translate");

        _lblSideTitle.Text = ru ? "📝 Ручной перевод" : zh ? "📝 手动翻译" : "📝 Manual Translate";
        _btnSidePaste.Text = ru ? "📋 Вставить" : zh ? "📋 粘贴" : "📋 Paste";
        _btnSideClear.Text = ru ? "✕ Очистить" : zh ? "✕ 清空" : "✕ Clear";
        _btnSideTranslate.Text = ru ? "⚡ Перевести (Ctrl+Enter)" : zh ? "⚡ 翻译 (Ctrl+Enter)" : "⚡ Translate (Ctrl+Enter)";
        _lblTargetLang.Text = ru ? "На язык:" : zh ? "目标语言:" : "Target:";
        _btnSideCopy.Text = ru ? "📋 Скопировать" : zh ? "📋 复制" : "📋 Copy";
        _lblSideHint.Text = ru ? "💡 Термины Starsector, сленг и фракции" : zh ? "💡 支持远行星号游戏术语、俚语和派系设定" : "💡 Starsector lore terms, slang & factions";

        PopulateTranslateLanguages();
        UpdateAutoTranslateButtonStyle();
        UpdateWarhammerButtonStyle();
    }

    private async Task PerformQuickTranslationAsync()
    {
        string input = _txtSideInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(input))
        {
            _txtSideOutput.Text = "";
            _lblSideStatus.Text = _currentLang == "zh" ? "⚠️ 请先输入要翻译的文本！" : _currentLang == "en" ? "⚠️ Please enter text to translate first!" : "⚠️ Сначала введите текст для перевода!";
            _lblSideStatus.ForeColor = Color.FromArgb(239, 68, 68);
            return;
        }

        try
        {
            _quickTransCancelSource?.Cancel();
            _quickTransCancelSource?.Dispose();
        }
        catch { }
        _quickTransCancelSource = new CancellationTokenSource();
        var ct = _quickTransCancelSource.Token;

        _btnSideTranslate.Enabled = false;
        _lblSideStatus.Text = _currentLang == "zh" ? "⏳ 正在翻译..." : _currentLang == "en" ? "⏳ Translating..." : "⏳ Перевод...";
        _lblSideStatus.ForeColor = Color.FromArgb(96, 165, 250);

        string src = GetSelectedSourceLangCode();
        string tgt = GetSelectedTargetLangCode();
        string direction = $"{src}->{tgt}";

        bool isSameLanguage = (src == tgt) || (src.StartsWith("ru") && tgt.StartsWith("ru")) || (src.StartsWith("en") && tgt.StartsWith("en")) || (src.StartsWith("zh") && tgt.StartsWith("zh"));
        if (!_isWarhammerModeEnabled && isSameLanguage)
        {
            _txtSideOutput.Text = input;
            _lblSideStatus.Text = _currentLang switch { "zh" => "源语言与目标语言相同", "en" => "Source and target languages match", _ => "Языки совпадают" };
            _lblSideStatus.ForeColor = Color.FromArgb(156, 163, 175);
            _btnSideTranslate.Enabled = true;
            return;
        }

        if (_isWarhammerModeEnabled && !_isServerHealthy)
        {
            _lblSideStatus.Text = _currentLang switch
            {
                "zh" => "⚠️ 战锤40K模式需要启动本地AI模型！",
                "en" => "⚠️ Warhammer 40k mode requires local AI model to be started!",
                _ => "⚠️ Режим Warhammer 40k требует запущенной локальной нейросети!"
            };
            _lblSideStatus.ForeColor = Color.FromArgb(239, 68, 68);
            _btnSideTranslate.Enabled = true;
            return;
        }

        try
        {
            string result = "";
            bool usedAi = false;

            // 1. Try local AI if healthy
            if (_isServerHealthy)
            {
                try
                {
                    result = await TranslateViaLocalAiAsync(input, direction, _isWarhammerModeEnabled, ct);
                    usedAi = !string.IsNullOrWhiteSpace(result);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    Program.Log($"QuickTranslate AI exception: {ex.Message}");
                }
            }

            // 2. Fallback to Google Translate if local AI was offline or returned empty (disabled in Warhammer mode)
            if (string.IsNullOrWhiteSpace(result) && !_isWarhammerModeEnabled)
            {
                result = await TranslateViaGoogleAsync(input, direction, ct);
            }

            if (ct.IsCancellationRequested) return;

            if (!string.IsNullOrWhiteSpace(result))
            {
                _picSideOutput.Visible = false;
                _txtSideOutput.Visible = true;
                _btnSideCopy.Text = _currentLang switch { "zh" => "📋 复制", "en" => "📋 Copy", _ => "📋 Скопировать" };
                if (_lastTranslatedImage != null)
                {
                    _btnToggleOutputMode.Text = "📝";
                    _btnToggleOutputMode.BackColor = Color.FromArgb(45, 49, 58);
                }
                _txtSideOutput.Text = result;
                _lastTranslatedText = input; // Mark this text as translated to avoid duplicate re-translations!

                string currentModel = Path.GetFileName(GetCurrentModelPath());
                bool isLight = currentModel.Equals(LightModelFilename, StringComparison.OrdinalIgnoreCase);
                string modelBase = usedAi ? (isLight ? "Index 2B" : "Qwen 7B") : "Google";
                string modelTag = _isWarhammerModeEnabled ? $"Warhammer 40k / {modelBase}" : modelBase;
                _lblSideStatus.Text = $"✓ {_currentLang switch { "zh" => "已完成", "en" => "Done", _ => "Готово" }} ({modelTag})";
                _lblSideStatus.ForeColor = Color.FromArgb(34, 197, 94);
            }
            else
            {
                _lblSideStatus.Text = _currentLang == "zh" ? "⚠️ 翻译失败" : _currentLang == "en" ? "⚠️ Translation failed" : "⚠️ Ошибка перевода";
                _lblSideStatus.ForeColor = Color.FromArgb(239, 68, 68);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
            {
                _lblSideStatus.Text = $"⚠️ {ex.Message}";
                _lblSideStatus.ForeColor = Color.FromArgb(239, 68, 68);
            }
        }
        finally
        {
            _btnSideTranslate.Enabled = true;
        }
    }

    private async Task ProcessSideOcrImageAsync(Bitmap bmp)
    {
        try
        {
            _btnSideTranslate.Enabled = false;
            _lblSideStatus.Text = _currentLang switch
            {
                "zh" => "🔍 正在识别并翻译图片中的文字...",
                "en" => "🔍 Recognizing and translating image...",
                _ => "🔍 Распознавание и перевод картинки..."
            };
            _lblSideStatus.ForeColor = Color.FromArgb(147, 197, 253);

            string prefLang = _cbSourceLanguage.SelectedIndex == 2 ? "ru" : "en";

            Func<string, Task<string>> transFunc = async (textToTranslate) =>
            {
                string src = GetSelectedSourceLangCode();
                string tgt = GetSelectedTargetLangCode();
                string direction = $"{src}->{tgt}";
                string res = "";

                if (_isServerHealthy)
                {
                    try
                    {
                        res = await TranslateViaLocalAiAsync(textToTranslate, direction, _isWarhammerModeEnabled, CancellationToken.None);
                    }
                    catch { }
                }

                if (string.IsNullOrWhiteSpace(res) && !_isWarhammerModeEnabled)
                {
                    res = await TranslateViaGoogleAsync(textToTranslate, direction, CancellationToken.None);
                }

                return string.IsNullOrWhiteSpace(res) ? textToTranslate : res;
            };

            var (translatedBmp, origText, transText) = await OcrHelper.TranslateImageOverlayAsync(bmp, prefLang, transFunc);

            if (translatedBmp == null || string.IsNullOrWhiteSpace(origText))
            {
                _lblSideStatus.Text = _currentLang switch
                {
                    "zh" => "⚠️ 未在图片中检测到文字",
                    "en" => "⚠️ No text detected on image",
                    _ => "⚠️ Текст на скриншоте не обнаружен"
                };
                _lblSideStatus.ForeColor = Color.FromArgb(239, 68, 68);
                return;
            }

            _lastTranslatedImage?.Dispose();
            _lastTranslatedImage = translatedBmp;
            _picSideOutput.Image = _lastTranslatedImage;
            _picSideOutput.Visible = true;
            _txtSideOutput.Visible = false;

            _lastTranslatedText = origText;
            _txtSideInput.Text = origText;
            _txtSideOutput.Text = transText;

            _btnToggleOutputMode.Visible = true;
            _btnToggleOutputMode.Text = "🖼️";
            _btnToggleOutputMode.BackColor = Color.FromArgb(74, 108, 247);
            _btnSideCopy.Text = _currentLang switch { "zh" => "📋 复制图片", "en" => "📋 Copy Image", _ => "📋 Копировать картинку" };

            string currentModel = Path.GetFileName(GetCurrentModelPath());
            bool isLight = currentModel.Equals(LightModelFilename, StringComparison.OrdinalIgnoreCase);
            string modelBase = _isServerHealthy ? (isLight ? "Index 2B" : "Qwen 7B") : "Google";
            string modelTag = _isWarhammerModeEnabled ? $"Warhammer 40k / {modelBase}" : modelBase;

            _lblSideStatus.Text = $"✓ {_currentLang switch { "zh" => "图片已翻译", "en" => "Image translated", _ => "Картинка переведена" }} ({modelTag})";
            _lblSideStatus.ForeColor = Color.FromArgb(52, 211, 153);

            ShowNotification(_currentLang switch
            {
                "zh" => "图片已翻译！点击图片或‘复制’即可直接粘贴",
                "en" => "Image translated! Click image or 'Copy' to paste",
                _ => "Картинка переведена! Нажмите на неё или 'Скопировать'"
            });
        }
        catch (Exception ex)
        {
            _lblSideStatus.Text = $"⚠️ OCR: {ex.Message}";
            _lblSideStatus.ForeColor = Color.FromArgb(239, 68, 68);
        }
        finally
        {
            _btnSideTranslate.Enabled = true;
        }
    }

    private static async Task<string> TranslateViaLocalAiAsync(string text, string direction, bool isWarhammer, CancellationToken ct)
    {
        string[] parts = direction.Split("->");
        string src = parts[0].ToLowerInvariant();
        string tgt = parts[1].ToLowerInvariant();
        bool toRu = tgt.StartsWith("ru");
        bool toZh = tgt.StartsWith("zh");
        bool toEn = tgt.StartsWith("en");

        bool hasCyrillic = System.Text.RegularExpressions.Regex.IsMatch(text, @"[\u0400-\u04FF]");
        bool hasChinese = System.Text.RegularExpressions.Regex.IsMatch(text, @"[\u4e00-\u9fa5]");
        bool sameLang = (src == tgt) ||
                        (src.StartsWith("ru") && toRu) ||
                        (src.StartsWith("en") && toEn) ||
                        (src.StartsWith("zh") && toZh) ||
                        (src == "auto" && ((hasCyrillic && toRu) || (hasChinese && toZh) || (!hasCyrillic && !hasChinese && toEn)));

        string targetLangName = tgt switch
        {
            "de" => "German",
            "fr" => "French",
            "ja" => "Japanese",
            "es" => "Spanish",
            "it" => "Italian",
            "pl" => "Polish",
            "uk" => "Ukrainian",
            "ko" => "Korean",
            "tr" => "Turkish",
            "pt" => "Portuguese",
            _ => tgt.ToUpperInvariant()
        };

        string systemPrompt;
        var fewShots = new List<(string user, string assistant)>();
        Func<string, string> wrapUser = t => t;
        if (isWarhammer)
        {
            if (toRu)
            {
                wrapUser = t => $"Стилизуй реплику от имени автора:\n<<<{t}>>>";
                string taskDesc = sameLang
                    ? "переписать исходную реплику автора на русском языке в торжественном техно-религиозном стиле Культа Машины, сохранив точный смысл, грамматическое лицо (я/ты/мы) и тип фразы (вопрос обязательно остаётся вопросом с «?»)."
                    : "перевести и переписать исходную реплику автора на русский язык в торжественном техно-религиозном стиле Культа Машины, сохранив точный смысл, грамматическое лицо (я/ты/мы) и тип фразы (вопрос обязательно остаётся вопросом с «?»).";

                systemPrompt = $@"Ты — стилизатор речи в стиле Адептус Механикус (Warhammer 40,000).
Задача: {taskDesc}
Правила:
1. НИКОГДА не отвечай на вопросы из текста и не вступай в диалог — только перефразируй саму реплику от имени её автора.
2. Сохраняй точное лицо: «я не уверен» остаётся от 1-го лица («не ведаю наверняка»), обращение «ты...» остаётся обращением к собеседнику на «ты».
3. Преображай бытовые слова в лор Механикус (ПК/комп -> когитатор, программа/система -> машинный дух/скрижаль, баг -> скверна, фишка -> дар/функция, день -> цикл, играть -> нести боевую вахту), сохраняя естественную русскую грамматику, системные команды и URL.
4. Короткая реплика остаётся 1–2 предложениями. Выводи ТОЛЬКО итоговую фразу на чистом русском, без кавычек, «<<<>>>» и примечаний.";

                fewShots.Add((wrapUser("Я вроде всё починил, можно проверять новую фишку"), "Кажется, я изгнал скверну — можно испытывать новую функцию."));
                fewShots.Add((wrapUser("Брат, ты чем весь день за компом занимался?"), "Брат, какими трудами у когитатора был занят твой сегодняшний цикл?"));
                fewShots.Add((wrapUser("Ты будешь сегодня играть вечером?"), "Выступишь ли ты сегодня вечером на боевую вахту?"));
            }
            else if (toZh)
            {
                wrapUser = t => $"请以原作者口吻改写以下消息（不要回答问题）：\n<<<{t}>>>";
                systemPrompt = @"你是战锤40K机械修会（Adeptus Mechanicus）的语言重塑者。请将用户消息翻译或重塑为简洁庄重的机械教圣言体简体中文，严格保留原作者人称视角与句式（疑问句必须保留为疑问句）。
规则：
1. 绝不回答消息中的问题，绝不与作者对话。
2. 保持与原文相近的长度，不要凭空扩写。
3. 将计算机/错误/修复替换为沉思者/机魂/亚空间污秽/净化仪式，保留原意、命令与 URL。
4. 仅输出最终简体中文文本，不要加引号、<<<>>>或解释。";
                fewShots.Add((wrapUser("好像有bug，我去修一下"), "似乎有亚空间代码污秽潜伏其中，我这就前往主持净化仪式。"));
                fewShots.Add((wrapUser("兄弟你今天在电脑前忙什么呢？"), "兄弟，你今日在沉思者前忙碌于何等圣工？"));
            }
            else if (toEn)
            {
                wrapUser = t => $"Rephrase the speaker's message from their own perspective (do NOT answer questions):\n<<<{t}>>>";
                systemPrompt = @"You are a Tech-Priest style-rewriter of the Adeptus Mechanicus (Warhammer 40,000). Translate and rephrase the speaker's message into clear, solemn High Gothic English while preserving exact meaning, grammatical person (I/you/we), and sentence type (questions MUST remain questions).
Rules:
1. NEVER answer questions in the message or chat with the speaker — only rephrase the message itself.
2. Keep length proportional; do not invent extra sentences or mention instructions.
3. Map tech terms naturally (PC/app -> cogitator/machine spirit/litany, bug -> corruption/entropy, fix -> rite of purging) while keeping commands and URLs intact.
4. Output ONLY the final English text with no quotes, <<<>>>, or notes.";
                fewShots.Add((wrapUser("Я вроде всё починил, можно проверять новую фишку"), "It seems I have purged the corruption — the new function is ready to be tested."));
                fewShots.Add((wrapUser("Брат, ты чем весь день за компом занимался?"), "Brother, what labors occupied thy cycle at the cogitator today?"));
            }
            else
            {
                wrapUser = t => $"Rephrase the speaker's message from their own perspective (do NOT answer questions):\n<<<{t}>>>";
                systemPrompt = $@"You are a Tech-Priest translator of the Adeptus Mechanicus (Warhammer 40,000).
Translate and rephrase the speaker's message into {targetLangName} in the solemn techno-religious style of the Machine Cult.
NEVER answer questions in the message. Keep length proportional, preserve grammatical person, core meaning, URLs, and system commands. Output ONLY the final text in {targetLangName}, with no notes or <think> tags.";
            }
        }
        else
        {
            if (toRu)
            {
                systemPrompt = "Translate the following message into natural, clear Russian chat speech.\nSTRICT RULES:\n1. Output ONLY the direct Russian translation. Never explain, never converse, never add quotes, notes, or <think> tags.\n2. Output strictly in Russian Cyrillic. Keep words separated by normal spaces.\n3. RARE & ARCHAIC TITLES: Translate English scholarly, administrative, and factional titles accurately (provost -> ректор/прево/декан, lector -> преподаватель/лектор, magister -> магистр, legate -> легат, archon -> архонт, preceptor -> наставник).\n4. MIXED CHAT & SLANG: If message mixes Russian slang with English words (e.g. 'Тип provost' -> 'Типа ректор' or 'Вроде ректора'), translate smoothly into natural Russian.\n5. Starsector terms: d-mod -> д-моды, s-mod -> с-моды, hullmod -> халлмоды, cruiser -> крейсер, flux -> флакс, vent -> сброс, core worlds -> основные миры, domain -> домен.\n6. NO LITERAL IDIOM TRANSLATIONS: Translate actual direct meaning.\n7. Translate simple words simply (Yes -> Да, No -> Нет, Yeah -> Да/Ага).";
            }
            else if (toZh)
            {
                systemPrompt = "请将以下文本翻译为流畅自然的简体中文。\n规则：\n1. 直接输出翻译结果，绝不要包含任何解释、说明、对话、引用或 <think> 思考过程。\n2. 准确传达原文核心意思，避免生硬直译外语俚语或比喻。\n3. 保持游戏用语和 Discord 聊天口语自然流畅。";
            }
            else if (toEn)
            {
                systemPrompt = "You are a bilingual translator.\nTranslate the user's message into natural, clear, conversational English.\nSTRICT RULES:\n1. SENSE OVER WORDS: Translate the communicative meaning and intent, never literal word-by-word syntax.\n2. CLEAR INTERNATIONAL ENGLISH: Use natural, straightforward conversational English that is easily understood by everyone, including people using machine translators. Avoid obscure idioms, complex metaphors, or cryptic hyper-slang.\n3. RUSSIAN IMPERSONAL & CONVERSATIONAL FORMS:\n   - 'не страшно / это не страшно' -> 'no worries / that's fine / no problem' (NEVER 'scary')\n   - 'если что' -> 'by the way / FYI / just so you know' (NEVER 'if needed')\n   - 'пишет [где-то / кто-то]' -> 'it says / it shows [who/where]' (NEVER imperative 'write')\n   - 'может быть / это может быть' -> 'maybe / could be / that's possible' (NEVER unfinished 'this may be')\n   - 'я благодарен / спасибо' -> 'thank you for / thanks for' (NEVER stiff 'I thank you')\n   - 'катка' -> 'game / match'\n4. Output ONLY the direct English translation. Never explain, never converse, never add quotes, notes, or <think> tags.\n5. Keep gaming and Starsector terms natural (d-mods, s-mods, hullmods, flux, vent, provost, lector).";
            }
            else
            {
                systemPrompt = $"You are a bilingual translator.\nTranslate the user's message into natural, clear {targetLangName}.\nSTRICT RULES:\n1. Output ONLY the direct translation in {targetLangName}. Never explain, never converse, never add quotes, notes, or <think> tags.\n2. Preserve communicative meaning, gaming slang, and natural chat tone.";
            }
        }

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var messages = new JsonArray();
        if (!string.IsNullOrEmpty(systemPrompt))
        {
            messages.Add(new JsonObject
            {
                ["role"] = "system",
                ["content"] = systemPrompt
            });
        }
        foreach (var (exUser, exAssistant) in fewShots)
        {
            messages.Add(new JsonObject { ["role"] = "user", ["content"] = exUser });
            messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = exAssistant });
        }
        messages.Add(new JsonObject
        {
            ["role"] = "user",
            ["content"] = wrapUser(text)
        });

        int maxTok = isWarhammer
            ? Math.Min(1024, Math.Max(96, text.Length * 3 + 64))
            : Math.Min(2048, Math.Max(256, text.Length * 4));

        var payload = new JsonObject
        {
            ["messages"] = messages,
            ["temperature"] = isWarhammer ? 0.25 : 0.1,
            ["frequency_penalty"] = isWarhammer ? 0.15 : 0.1,
            ["presence_penalty"] = 0.0,
            ["max_tokens"] = maxTok
        };

        var content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        var response = await client.PostAsync("http://127.0.0.1:11434/v1/chat/completions", content, ct);
        response.EnsureSuccessStatusCode();

        string jsonStr = await response.Content.ReadAsStringAsync(ct);
        var doc = JsonNode.Parse(jsonStr);
        string? raw = doc?["choices"]?[0]?["message"]?["content"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(raw)) return "";

        string cleaned = raw.Trim();
        if (cleaned.Contains("</think>"))
            cleaned = cleaned.Substring(cleaned.LastIndexOf("</think>") + 8).Trim();
        else if (cleaned.Contains("<think>"))
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"<think>[\s\S]*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();

        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"^(?:Translation|Russian|English|Chinese|Simplified Chinese|Result|Output|Перевод|Русский перевод|中文翻译|翻译结果)\s*[:：]\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"^<<<|>>>$", "").Trim();
        cleaned = cleaned.Trim('"', '\'', '`', '«', '»', '“', '”').Trim();

        if (toRu && System.Text.RegularExpressions.Regex.IsMatch(cleaned, @"[а-яёА-ЯЁ]"))
        {
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"[（\(][^）\)]*[\u4e00-\u9fa5]+[^）\)]*[）\)]?", "");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"[\u4e00-\u9fa5\u3000-\u303f\uff00-\uffef]+", "");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s*,\s*(?:,\s*)+", ", ");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @",\s*([.!?…])", "$1");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"^[\s,;]+|[\s,]+$", "");
            cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"[ \t]{2,}", " ").Trim();
        }

        return cleaned;
    }

    private static async Task<string> TranslateViaGoogleAsync(string text, string direction, CancellationToken ct)
    {
        string src = direction.Split("->")[0];
        string tgt = direction.Split("->")[1];
        if (tgt == "en-us" || tgt == "en-gb") tgt = "en";

        string url = "https://translate-pa.googleapis.com/v1/translate?params.client=gtx&dataTypes=TRANSLATION&key=AIzaSyDLEeFI5OtFBwYBIoK_jj5m32rZK5CkCXA&query.sourceLanguage="
            + Uri.EscapeDataString(src) + "&query.targetLanguage=" + Uri.EscapeDataString(tgt) + "&query.text=" + Uri.EscapeDataString(text);

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
        var response = await client.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();

        string jsonStr = await response.Content.ReadAsStringAsync(ct);
        var doc = JsonNode.Parse(jsonStr);
        string? translation = doc?["translation"]?.GetValue<string>();
        return translation ?? "";
    }

}
