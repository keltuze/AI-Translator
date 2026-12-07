using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace control_center;

public partial class Form1
{
    // ---------------------------------------------------------------- constants

    private const int MHeaderH = 56;
    private const int MPadX = 18;
    private const int MSideW = 380;
    private const int MBottomH = 62;
    private const int MClosedW = 920;
    private const int MStatusH = 232;
    private const int MMinH = 640;
    private const int MMinClosedW = 820;
    private const int MSideMinW = 340;
    private const int MSideMaxW = 1200;
    private const int MSideMinH = 520;

    private int _sideW = MSideW;
    private ManualTranslateForm? _manualForm;

    // Cached once: recreating fonts on every splitter move caused stutter and GDI churn.
    private readonly Font _fSideTitle = new("Segoe UI", 10.5f, FontStyle.Bold);
    private readonly Font _fSideTranslate = new("Segoe UI", 9.2f, FontStyle.Bold);
    private readonly Font _fSideCopy = new("Segoe UI", 8.3f);
    private readonly List<(int Ht, Panel Panel)> _mResizeGrips = new();

    private bool _isGoogleMode;
    private bool _wizardPending;
    private bool _modernReady;
    private bool _engineProbeResult;
    private long _engineProbeAt = -10000;

    // ---------------------------------------------------------------- controls

    private readonly Panel _mHeader = new();
    private readonly Panel _mMain = new();
    private readonly BufferedPanel _mBottom = new();
    private readonly Panel _mWelcome = new();

    private readonly Card _mStatus = new();
    private readonly Card _mUsage = new();
    private readonly Card _mAdv = new();
    private readonly Card _mWelcomeCard = new();
    private readonly Card _mToast = new();

    private readonly LogoBox _mLogo = new();

    private readonly Label _mTitle = new();
    private readonly Label _mVersion = new();
    private readonly Label _mStatusTitle = new();
    private readonly Label _mModeLabel = new();
    private readonly Label _mModeHint = new();

    private readonly Label _mModelMain = new();
    private readonly Label _mModelDetail = new();
    private readonly Label _mEngineMain = new();
    private readonly Label _mEngineDetail = new();
    private readonly Label _mDiscordMain = new();
    private readonly Label _mDiscordDetail = new();

    private readonly Label _mUsageTitle = new();
    private readonly Label _mUsageChevron = new();
    private readonly Label _mAdvTitle = new();
    private readonly Label _mAdvChevron = new();
    private readonly Label _mGuide = new();
    private readonly Label _mAdvPathTitle = new();
    private readonly Label _mAdvPath = new();
    private readonly Label _mAdvPathHint = new();
    private readonly Label _mAdvProfileTitle = new();
    private readonly Label _mAdvProfileHint = new();
    private readonly Label _mAdvVersion = new();
    private readonly PillButton _mBtnUpdates = new();
    private readonly Label _mToastText = new();
    private readonly Label _mTip = new();

    private readonly StatusDot _mDotModel = new();
    private readonly StatusDot _mDotEngine = new();
    private readonly StatusDot _mDotDiscord = new();

    private readonly Segmented _mSegLang = new();
    private readonly Segmented _mSegMode = new();

    private readonly PillButton _mBtnManual = new();
    private readonly PillButton _mBtnGear = new();
    private readonly PillButton _mBtnMin = new();
    private readonly PillButton _mBtnClose = new();
    private readonly PillButton _mBtnModelPrimary = new();
    private readonly PillButton _mBtnModelMore = new();
    private readonly PillButton _mBtnEngine = new();
    private readonly PillButton _mBtnCheck = new();
    private readonly PillButton _mBtnDiscordMore = new();
    private readonly PillButton _mBtnAbout = new();
    private readonly PillButton _mBtnTray = new();
    private readonly PillButton _mBtnExit = new();
    private readonly PillButton _mBtnChangePath = new();
    private readonly PillButton _mBtnProfile = new();
    private readonly PillButton _mBtnActivate = new();

    private readonly CheckControl _mChkStart = new();

    private readonly Label _mWelcomeTitle = new();
    private readonly Label _mWelcomeSub = new();
    private readonly Label _mWelcomeLang = new();
    private readonly Label _mWelcomeWar = new();
    private readonly ModeCard _mCardPc = new();
    private readonly ModeCard _mCardGoogle = new();
    private readonly PillButton _mWelcomeStart = new();
    private readonly PillButton _mWelcomeLater = new();
    private readonly PillButton _mWSrc = new();
    private readonly PillButton _mWSwap = new();
    private readonly PillButton _mWDst = new();

    private readonly LineProgress _mProgress = new();
    private readonly System.Windows.Forms.Timer _mSyncTimer = new() { Interval = 400 };
    private System.Windows.Forms.Timer? _mToastTimer;

    private readonly FlowLayoutPanel _mModelFlow = new();
    private readonly FlowLayoutPanel _mEngineFlow = new();
    private readonly FlowLayoutPanel _mDiscordFlow = new();

    private readonly System.Collections.Generic.List<Control> _mUsageItems = new();
    private readonly System.Collections.Generic.List<Control> _mAdvItems = new();
    private readonly System.Collections.Generic.List<Control> _mSeparators = new();

    private bool _mUsageOpen;
    private bool _mAdvOpen;
    private bool _mToastShown;

    private string T(string ru, string en, string zh) =>
        _currentLang == "zh" ? zh : _currentLang == "en" ? en : ru;

    // ---------------------------------------------------------------- build

    private void BuildModernUi()
    {
        Text = "AI Translator";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Pal.Bg;
        ForeColor = Pal.Text;
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.None;
        MaximumSize = Size.Empty;
        var savedCfg = ReadConfig();
        var work = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        int sideCap = Math.Max(MSideMinW, Math.Min(MSideMaxW, work.Width - 80));
        _sideW = Math.Clamp(ReadConfigInt(savedCfg, "side_width", MSideW), MSideMinW, sideCap);
        int winW = Math.Clamp(ReadConfigInt(savedCfg, "window_w", MClosedW), MMinClosedW, work.Width);
        int winH = Math.Clamp(ReadConfigInt(savedCfg, "window_h", 660), MMinH, work.Height);
        MinimumSize = new Size(MMinClosedW, MMinH);
        ClientSize = new Size(winW, winH);
        MaximizeBox = false;
        MinimizeBox = false;
        DoubleBuffered = true;
        KeyPreview = true;
        Padding = Padding.Empty;

        BuildMHeader();
        BuildMStatus();
        BuildMUsage();
        BuildMAdvanced();
        BuildMBottom();
        BuildMToast();
        BuildMWelcome();

        Controls.Add(_mMain);
        Controls.Add(_mBottom);
        Controls.Add(_mHeader);
        Controls.Add(_mToast);
        Controls.Add(_mWelcome);

        BuildMChrome();

        _mTip.Font = new Font("Segoe UI", 8.4f);
        _mTip.ForeColor = Pal.Dim;
        _mTip.BackColor = Pal.Bg;
        _mTip.AutoSize = false;
        _mTip.TextAlign = ContentAlignment.MiddleLeft;
        _mTip.Text = T("Совет: правый клик по значку 文A в Discord открывает выбор провайдера и языков.",
            "Tip: right-click the 文A icon in Discord to pick the provider and languages.",
            "提示：右键点击 Discord 中的 文A 图标可选择服务与语言。");
        _mMain.Controls.Add(_mTip);

        _mSyncTimer.Tick += (_, _) => RefreshModernState();
        _mSyncTimer.Start();

        KeyDown += (_, e) =>
        {
            if (_mWelcome.Visible)
            {
                if (e.KeyCode == Keys.Escape) { HideMWelcome(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter) { ApplyMWelcomeMode(); e.SuppressKeyPress = true; }
                return;
            }
            if (e.KeyCode == Keys.Escape && _isSidePanelOpen)
            {
                CloseSidePanel();
                e.SuppressKeyPress = true;
            }
        };

        _modernReady = true;
        Resize += (_, _) => { if (_modernReady) LayoutModern(); };
        ResizeEnd += (_, _) =>
        {
            ForceRedraw();
            SaveModernWindowState();
        };
        ApplyMAccordions();
        LayoutModern();
        ApplyModeUi();
        RefreshModernState();

        _wizardPending = !HasConfigFlag("wizard_done");
        ApplyDebugArgs();
    }

    private void ApplyDebugArgs()
    {
        foreach (var a in Environment.GetCommandLineArgs())
        {
            switch (a)
            {
                case "--google": SetMode(true, announce: false); break;
                case "--side": BeginInvoke(new Action(() => { if (!_isSidePanelOpen) ToggleSidePanel(); })); break;
                case "--usage": _mUsageOpen = true; _mAdvOpen = false; ApplyMAccordions(); break;
                case "--adv": _mAdvOpen = true; _mUsageOpen = false; ApplyMAccordions(); break;
                case "--menu": BeginInvoke(new Action(ShowMModelMenu)); break;
                case "--wizard": _wizardPending = false; BeginInvoke(new Action(ShowMWelcome)); break;
            }
        }
    }

    private void BuildMHeader()
    {
        _mHeader.BackColor = Pal.Bg;
        _mHeader.MouseDown += MDragWindow;

        _mLogo.Bounds = new Rectangle(18, 13, 30, 30);
        _mLogo.MouseDown += MDragWindow;
        _mHeader.Controls.Add(_mLogo);

        _mTitle.Text = "AI Translator";
        _mTitle.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        _mTitle.ForeColor = Pal.Text;
        _mTitle.BackColor = Pal.Bg;
        _mTitle.AutoSize = true;
        _mTitle.Location = new Point(56, 15);
        _mTitle.MouseDown += MDragWindow;
        _mHeader.Controls.Add(_mTitle);

        _mVersion.Text = AppVersion;
        _mVersion.Font = new Font("Segoe UI", 8.4f);
        _mVersion.ForeColor = Pal.Dim;
        _mVersion.BackColor = Pal.Bg;
        _mVersion.AutoSize = true;
        _mVersion.Location = new Point(178, 20);
        _mVersion.MouseDown += MDragWindow;
        _mHeader.Controls.Add(_mVersion);

        _mBtnManual.Font = new Font("Segoe UI", 9f);
        _mBtnManual.Fill = Color.Transparent;
        _mBtnManual.HoverFill = Pal.Hover;
        _mBtnManual.ForeColor = Pal.Body;
        _mBtnManual.Click += (_, _) => ToggleSidePanel();
        _mHeader.Controls.Add(_mBtnManual);

        _mSegLang.Items = new[] { "RU", "EN", "中文" };
        _mSegLang.SelectedIndex = _currentLang == "en" ? 1 : _currentLang == "zh" ? 2 : 0;
        _mSegLang.SelectionChanged += (_, _) =>
        {
            SwitchLanguage(_mSegLang.SelectedIndex == 1 ? "en" : _mSegLang.SelectedIndex == 2 ? "zh" : "ru");
        };
        _mHeader.Controls.Add(_mSegLang);

        _mBtnGear.Text = "⚙";
        _mBtnGear.Font = new Font("Segoe UI Symbol", 12f);
        _mBtnGear.Fill = Color.Transparent;
        _mBtnGear.HoverFill = Pal.Hover;
        _mBtnGear.ForeColor = Pal.Muted;
        _mBtnGear.HoverForeColor = Pal.Text;
        _mBtnGear.Click += (_, _) => ShowMGearMenu();
        _mHeader.Controls.Add(_mBtnGear);

        _mBtnMin.Text = "—";
        _mBtnMin.Font = new Font("Segoe UI", 9.5f);
        _mBtnMin.Fill = Color.Transparent;
        _mBtnMin.HoverFill = Pal.Hover;
        _mBtnMin.ForeColor = Pal.Muted;
        _mBtnMin.HoverForeColor = Pal.Text;
        _mBtnMin.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _mHeader.Controls.Add(_mBtnMin);

        _mBtnClose.Text = "✕";
        _mBtnClose.Font = new Font("Segoe UI", 9f);
        _mBtnClose.Fill = Color.Transparent;
        _mBtnClose.HoverFill = Color.FromArgb(150, 49, 54);
        _mBtnClose.ForeColor = Pal.Muted;
        _mBtnClose.HoverForeColor = Color.White;
        _mBtnClose.Click += (_, _) => HideWindow();
        _mHeader.Controls.Add(_mBtnClose);

        var tips = new ToolTip();
        tips.SetToolTip(_mBtnGear, T("Настройки, обновления, о программе", "Settings, updates, about", "设置、更新、关于"));
        tips.SetToolTip(_mBtnClose, T("Свернуть в трей", "Minimize to tray", "最小化到托盘"));
    }

    private void BuildMStatus()
    {
        _mStatus.Radius = 14;
        _mMain.Controls.Add(_mStatus);

        _mStatusTitle.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        _mStatusTitle.ForeColor = Pal.Text;
        _mStatusTitle.BackColor = Pal.Card;
        _mStatusTitle.AutoSize = true;
        _mStatusTitle.Location = new Point(18, 13);
        _mStatus.Controls.Add(_mStatusTitle);

        _mSegMode.Items = new[] { T("На ПК", "On PC", "本机"), "Google" };
        _mSegMode.SelectedIndex = _isGoogleMode ? 1 : 0;
        _mSegMode.SelectionChanged += (_, _) =>
        {
            bool google = _mSegMode.SelectedIndex == 1;
            if (google != _isGoogleMode)
                SetMode(google);
        };
        _mStatus.Controls.Add(_mSegMode);

        _mModeLabel.Font = new Font("Segoe UI", 8.4f);
        _mModeLabel.ForeColor = Pal.Dim;
        _mModeLabel.BackColor = Pal.Card;
        _mModeLabel.AutoSize = false;
        _mModeLabel.TextAlign = ContentAlignment.MiddleRight;
        _mStatus.Controls.Add(_mModeLabel);

        _mModeHint.Font = new Font("Segoe UI", 8.6f);
        _mModeHint.ForeColor = Pal.Muted;
        _mModeHint.BackColor = Pal.Card;
        _mModeHint.AutoSize = false;
        _mModeHint.TextAlign = ContentAlignment.MiddleLeft;
        _mStatus.Controls.Add(_mModeHint);

        for (int i = 0; i < 3; i++)
        {
            var sep = new Panel
            {
                BackColor = Pal.Border,
                Bounds = new Rectangle(18, 62 + i * 56, 100, 1)
            };
            _mSeparators.Add(sep);
            _mStatus.Controls.Add(sep);
        }

        AddMRow(62, _mDotModel, _mModelFlow, _mModelMain, _mModelDetail);
        AddMRow(118, _mDotEngine, _mEngineFlow, _mEngineMain, _mEngineDetail);
        AddMRow(174, _mDotDiscord, _mDiscordFlow, _mDiscordMain, _mDiscordDetail);

        _mBtnModelPrimary.Font = new Font("Segoe UI", 8.8f);
        _mBtnModelPrimary.Click += (_, _) => MModelPrimaryClick();
        _mStatus.Controls.Add(_mBtnModelPrimary);

        _mBtnModelMore.Text = "⋯";
        _mBtnModelMore.Font = new Font("Segoe UI", 11f);
        _mBtnModelMore.Fill = Color.Transparent;
        _mBtnModelMore.HoverFill = Pal.Hover;
        _mBtnModelMore.ForeColor = Pal.Muted;
        _mBtnModelMore.HoverForeColor = Pal.Text;
        _mBtnModelMore.Click += (_, _) => ShowMModelMenu();
        _mStatus.Controls.Add(_mBtnModelMore);

        _mBtnEngine.Font = new Font("Segoe UI", 9f);
        _mBtnEngine.Click += (_, _) =>
        {
            if (_isGoogleMode) { ToastM(T("В режиме Google движок не нужен", "Google mode needs no local engine", "Google 模式无需本地引擎")); return; }

            bool starting = !_isServerHealthy && EngineProcessRunning();
            if (starting) { StopServer(); return; }

            ToggleServer();
        };
        _mStatus.Controls.Add(_mBtnEngine);

        _mProgress.Visible = false;
        _mStatus.Controls.Add(_mProgress);

        _mBtnCheck.Font = new Font("Segoe UI", 8.8f);
        StyleMSecondary(_mBtnCheck);
        _mBtnCheck.Click += (_, _) => CheckOrInstallDiscord();
        _mStatus.Controls.Add(_mBtnCheck);

        _mBtnDiscordMore.Text = "⋯";
        _mBtnDiscordMore.Font = new Font("Segoe UI", 11f);
        _mBtnDiscordMore.Fill = Color.Transparent;
        _mBtnDiscordMore.HoverFill = Pal.Hover;
        _mBtnDiscordMore.ForeColor = Pal.Muted;
        _mBtnDiscordMore.HoverForeColor = Pal.Text;
        _mBtnDiscordMore.Click += (_, _) => ShowMDiscordMenu();
        _mStatus.Controls.Add(_mBtnDiscordMore);
    }

    private void AddMRow(int y, StatusDot dot, FlowLayoutPanel flow, Label main, Label detail)
    {
        dot.Bounds = new Rectangle(18, y + 18, 20, 20);
        _mStatus.Controls.Add(dot);

        main.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        main.ForeColor = Pal.Text;
        main.BackColor = Pal.Card;
        main.AutoSize = true;
        main.Margin = new Padding(0, 0, 5, 0);

        detail.Font = new Font("Segoe UI", 9.2f);
        detail.ForeColor = Pal.Muted;
        detail.BackColor = Pal.Card;
        detail.AutoSize = true;
        detail.Margin = Padding.Empty;

        flow.Location = new Point(50, y + 15);
        flow.AutoSize = true;
        flow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        flow.WrapContents = false;
        flow.BackColor = Pal.Card;
        flow.Margin = Padding.Empty;
        flow.Padding = Padding.Empty;
        flow.Controls.Add(main);
        flow.Controls.Add(detail);
        _mStatus.Controls.Add(flow);
    }

    private void BuildMUsage()
    {
        _mUsage.Radius = 14;
        _mMain.Controls.Add(_mUsage);

        _mUsageTitle.Text = T("Как пользоваться", "How to use", "如何使用");
        _mUsageTitle.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        _mUsageTitle.ForeColor = Pal.Text;
        _mUsageTitle.BackColor = Pal.Card;
        _mUsageTitle.AutoSize = true;
        _mUsageTitle.Text = T("Как пользоваться", "How to use", "如何使用");
        _mUsageTitle.Location = new Point(18, 14);
        _mUsageTitle.Cursor = Cursors.Hand;
        _mUsageTitle.Click += (_, _) => ToggleMUsage();
        _mUsage.Controls.Add(_mUsageTitle);

        _mUsageChevron.Text = "▾";
        _mUsageChevron.Font = new Font("Segoe UI", 10.5f);
        _mUsageChevron.ForeColor = Pal.Muted;
        _mUsageChevron.BackColor = Pal.Card;
        _mUsageChevron.AutoSize = false;
        _mUsageChevron.TextAlign = ContentAlignment.MiddleCenter;
        _mUsageChevron.Cursor = Cursors.Hand;
        _mUsageChevron.Click += (_, _) => ToggleMUsage();
        _mUsage.Controls.Add(_mUsageChevron);

        _mUsage.Click += (_, _) => ToggleMUsage();

        for (int i = 0; i < 3; i++)
        {
            var badge = new StepBadge { Number = (i + 1).ToString() };
            var title = new Label
            {
                Font = new Font("Segoe UI", 9.3f, FontStyle.Bold),
                ForeColor = Pal.Text,
                BackColor = Pal.Card,
                AutoSize = true
            };
            var body = new Label
            {
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Pal.Muted,
                BackColor = Pal.Card,
                AutoSize = false
            };
            _mUsageItems.Add(badge);
            _mUsageItems.Add(title);
            _mUsageItems.Add(body);
            _mUsage.Controls.Add(badge);
            _mUsage.Controls.Add(title);
            _mUsage.Controls.Add(body);
        }

        _mGuide.Font = new Font("Segoe UI", 8.5f);
        _mGuide.ForeColor = Pal.Accent;
        _mGuide.BackColor = Pal.Card;
        _mGuide.AutoSize = false;
        _mGuide.TextAlign = ContentAlignment.MiddleRight;
        _mGuide.Cursor = Cursors.Hand;
        _mGuide.Click += (_, _) => OpenGuide();
        _mUsage.Controls.Add(_mGuide);
        _mUsageItems.Add(_mGuide);
    }

    private void BuildMAdvanced()
    {
        _mAdv.Radius = 14;
        _mMain.Controls.Add(_mAdv);

        _mAdvTitle.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        _mAdvTitle.ForeColor = Pal.Text;
        _mAdvTitle.BackColor = Pal.Card;
        _mAdvTitle.AutoSize = true;
        _mAdvTitle.Location = new Point(18, 14);
        _mAdvTitle.Cursor = Cursors.Hand;
        _mAdvTitle.Click += (_, _) => ToggleMAdvanced();
        _mAdv.Controls.Add(_mAdvTitle);

        _mAdvChevron.Text = "▸";
        _mAdvChevron.Font = new Font("Segoe UI", 10.5f);
        _mAdvChevron.ForeColor = Pal.Muted;
        _mAdvChevron.BackColor = Pal.Card;
        _mAdvChevron.AutoSize = false;
        _mAdvChevron.TextAlign = ContentAlignment.MiddleCenter;
        _mAdvChevron.Cursor = Cursors.Hand;
        _mAdvChevron.Click += (_, _) => ToggleMAdvanced();
        _mAdv.Controls.Add(_mAdvChevron);

        _mAdv.Click += (_, _) => ToggleMAdvanced();

        _mAdvPathTitle.Font = new Font("Segoe UI", 8.6f);
        _mAdvPathTitle.ForeColor = Pal.Muted;
        _mAdvPathTitle.BackColor = Pal.Card;
        _mAdvPathTitle.AutoSize = true;
        _mAdv.Controls.Add(_mAdvPathTitle);

        _mAdvPath.Font = new Font("Segoe UI", 8.7f);
        _mAdvPath.ForeColor = Pal.Body;
        _mAdvPath.BackColor = Pal.Card;
        _mAdvPath.AutoSize = false;
        _mAdvPath.AutoEllipsis = true;
        _mAdvPath.TextAlign = ContentAlignment.MiddleLeft;
        _mAdv.Controls.Add(_mAdvPath);

        _mBtnChangePath.Font = new Font("Segoe UI", 8.6f);
        StyleMOutline(_mBtnChangePath);
        _mBtnChangePath.Click += (_, _) => BrowseModelFile();
        _mAdv.Controls.Add(_mBtnChangePath);

        _mAdvPathHint.Font = new Font("Segoe UI", 8.3f);
        _mAdvPathHint.ForeColor = Pal.Dim;
        _mAdvPathHint.BackColor = Pal.Card;
        _mAdvPathHint.AutoSize = false;
        _mAdv.Controls.Add(_mAdvPathHint);

        _mAdvProfileTitle.Font = new Font("Segoe UI", 8.6f);
        _mAdvProfileTitle.ForeColor = Pal.Muted;
        _mAdvProfileTitle.BackColor = Pal.Card;
        _mAdvProfileTitle.AutoSize = true;
        _mAdv.Controls.Add(_mAdvProfileTitle);

        _mBtnProfile.Font = new Font("Segoe UI", 8.8f);
        _mBtnProfile.LeftAlign = true;
        _mBtnProfile.Chevron = true;
        StyleMSecondary(_mBtnProfile);
        _mBtnProfile.Click += (_, _) => ShowMProfileMenu();
        _mAdv.Controls.Add(_mBtnProfile);

        _mBtnActivate.Font = new Font("Segoe UI", 8.6f);
        StyleMOutline(_mBtnActivate);
        _mBtnActivate.Click += (_, _) =>
        {
            SwitchToSelectedDiscordProfile();
            ToastM(T("Профиль Translate AI активен", "Translate AI profile is active", "Translate AI 配置已启用"));
        };
        _mAdv.Controls.Add(_mBtnActivate);

        _mAdvProfileHint.Font = new Font("Segoe UI", 8.3f);
        _mAdvProfileHint.ForeColor = Pal.Dim;
        _mAdvProfileHint.BackColor = Pal.Card;
        _mAdvProfileHint.AutoSize = false;
        _mAdv.Controls.Add(_mAdvProfileHint);

        var divider = new Panel { BackColor = Pal.Border };
        _mAdv.Controls.Add(divider);

        _mAdvVersion.Font = new Font("Segoe UI", 8.5f);
        _mAdvVersion.ForeColor = Pal.Muted;
        _mAdvVersion.BackColor = Pal.Card;
        _mAdvVersion.AutoSize = true;
        _mAdv.Controls.Add(_mAdvVersion);

        foreach (var item in new Control[]
                 {
                     _mAdvPathTitle, _mAdvPath, _mBtnChangePath, _mAdvPathHint,
                     _mAdvProfileTitle, _mBtnProfile, _mBtnActivate, _mAdvProfileHint,
                     divider, _mAdvVersion
                 })
        {
            _mAdvItems.Add(item);
        }
    }

    private void BuildMBottom()
    {
        _mBottom.BackColor = Pal.Bg;

        _mChkStart.Text = T("Запускать свёрнутым в трей", "Start minimized to tray", "启动时最小化到托盘");
        _mChkStart.Checked = IsAutostartEnabled();
        _mChkStart.CheckedChanged += (_, _) => SetAutostart(_mChkStart.Checked);
        _mBottom.Controls.Add(_mChkStart);

        _mBtnUpdates.Text = T("Проверить обновления", "Check for updates", "检查更新");
        _mBtnUpdates.Font = new Font("Segoe UI", 8.8f);
        _mBtnUpdates.Fill = Color.Transparent;
        _mBtnUpdates.HoverFill = Pal.Hover;
        _mBtnUpdates.ForeColor = Pal.Accent;
        _mBtnUpdates.HoverForeColor = Pal.Text;
        _mBtnUpdates.Bold = false;
        _mBtnUpdates.Click += (_, _) => CheckForUpdates(isManualClick: true);
        _mBottom.Controls.Add(_mBtnUpdates);

        _mBtnAbout.Text = T("О программе", "About", "关于");
        _mBtnAbout.Font = new Font("Segoe UI", 8.8f);
        StyleMGhost(_mBtnAbout);
        _mBtnAbout.Click += (_, _) => ShowAbout();
        _mBottom.Controls.Add(_mBtnAbout);

        _mBtnTray.Text = T("Свернуть в трей", "Minimize to tray", "最小化到托盘");
        _mBtnTray.Font = new Font("Segoe UI", 8.8f);
        StyleMGhost(_mBtnTray);
        _mBtnTray.Click += (_, _) => Hide();
        _mBottom.Controls.Add(_mBtnTray);

        _mBtnExit.Text = T("Выход", "Exit", "退出");
        _mBtnExit.Font = new Font("Segoe UI", 8.8f);
        StyleMGhost(_mBtnExit);
        _mBtnExit.Click += (_, _) => FullExit();
        _mBottom.Controls.Add(_mBtnExit);
    }

    private void BuildMToast()
    {
        _mToast.Radius = 12;
        _mToast.FillColor = Color.FromArgb(20, 21, 24);
        _mToast.StrokeColor = Pal.Border;
        _mToast.Size = new Size(420, 44);
        _mToast.Visible = false;
        _mToast.BackColor = Pal.Bg;

        _mToastText.Font = new Font("Segoe UI", 8.9f);
        _mToastText.ForeColor = Pal.Body;
        _mToastText.BackColor = _mToast.FillColor;
        _mToastText.AutoSize = false;
        _mToastText.TextAlign = ContentAlignment.MiddleCenter;
        _mToast.Controls.Add(_mToastText);
        _mToastText.SetBounds(14, 0, 392, 44);
    }

    private void BuildMWelcome()
    {
        _mWelcome.BackColor = Pal.Bg;
        _mWelcome.Visible = false;

        _mWelcomeCard.Radius = 18;
        _mWelcomeCard.FillColor = Pal.Card;
        _mWelcome.Controls.Add(_mWelcomeCard);

        _mWelcomeTitle.Font = new Font("Segoe UI", 17f, FontStyle.Bold);
        _mWelcomeTitle.ForeColor = Pal.Text;
        _mWelcomeTitle.BackColor = Pal.Card;
        _mWelcomeTitle.AutoSize = false;
        _mWelcomeCard.Controls.Add(_mWelcomeTitle);

        _mWelcomeSub.Font = new Font("Segoe UI", 9f);
        _mWelcomeSub.ForeColor = Pal.Muted;
        _mWelcomeSub.BackColor = Pal.Card;
        _mWelcomeSub.AutoSize = false;
        _mWelcomeCard.Controls.Add(_mWelcomeSub);

        _mCardPc.Chosen += (_, _) => MSelectWelcomeMode(false);
        _mWelcomeCard.Controls.Add(_mCardPc);

        _mCardGoogle.Chosen += (_, _) => MSelectWelcomeMode(true);
        _mWelcomeCard.Controls.Add(_mCardGoogle);

        _mWelcomeWar.Font = new Font("Segoe UI", 8.4f);
        _mWelcomeWar.ForeColor = Pal.Dim;
        _mWelcomeWar.BackColor = Pal.Card;
        _mWelcomeWar.AutoSize = false;
        _mWelcomeCard.Controls.Add(_mWelcomeWar);

        _mWelcomeLang.Font = new Font("Segoe UI", 8.6f);
        _mWelcomeLang.ForeColor = Pal.Muted;
        _mWelcomeLang.BackColor = Pal.Card;
        _mWelcomeLang.AutoSize = false;
        _mWelcomeLang.TextAlign = ContentAlignment.MiddleLeft;
        _mWelcomeCard.Controls.Add(_mWelcomeLang);

        _mWSrc.Font = new Font("Segoe UI", 8.8f);
        _mWSrc.LeftAlign = true;
        _mWSrc.Chevron = true;
        StyleMSecondary(_mWSrc);
        _mWSrc.Click += (_, _) => ShowMLangMenu(_mWSrc, true);
        _mWelcomeCard.Controls.Add(_mWSrc);

        _mWSwap.Text = "⇄";
        _mWSwap.Font = new Font("Segoe UI", 10.5f);
        _mWSwap.Fill = Color.Transparent;
        _mWSwap.HoverFill = Pal.Hover;
        _mWSwap.ForeColor = Pal.Muted;
        _mWSwap.HoverForeColor = Pal.Text;
        _mWSwap.Click += (_, _) =>
        {
            int s = _cbSourceLanguage?.SelectedIndex ?? 1;
            int d = _cbTargetLanguage?.SelectedIndex ?? 0;
            if (_cbTargetLanguage != null) _cbTargetLanguage.SelectedIndex = s <= 0 ? 1 : Math.Min(s - 1, _cbTargetLanguage.Items.Count - 1);
            if (_cbSourceLanguage != null) _cbSourceLanguage.SelectedIndex = d + 1 <= 6 ? d + 1 : 1;
            SyncMWelcomeLanguages();
        };
        _mWelcomeCard.Controls.Add(_mWSwap);

        _mWDst.Font = new Font("Segoe UI", 8.8f);
        _mWDst.LeftAlign = true;
        _mWDst.Chevron = true;
        StyleMSecondary(_mWDst);
        _mWDst.Click += (_, _) => ShowMLangMenu(_mWDst, false);
        _mWelcomeCard.Controls.Add(_mWDst);

        _mWelcomeStart.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        StyleMPrimary(_mWelcomeStart);
        _mWelcomeStart.Click += (_, _) => ApplyMWelcomeMode();
        _mWelcomeCard.Controls.Add(_mWelcomeStart);

        _mWelcomeLater.Font = new Font("Segoe UI", 9f);
        _mWelcomeLater.Fill = Color.Transparent;
        _mWelcomeLater.HoverFill = Pal.Hover;
        _mWelcomeLater.ForeColor = Pal.Muted;
        _mWelcomeLater.HoverForeColor = Pal.Text;
        _mWelcomeLater.Click += (_, _) => HideMWelcome();
        _mWelcomeCard.Controls.Add(_mWelcomeLater);
    }

    // ---------------------------------------------------------------- layout

    private void LayoutModern()
    {
        if (_mHeader == null) return;

        int w = ClientSize.Width;
        int h = ClientSize.Height;

        _mHeader.SetBounds(0, 0, w, MHeaderH);

        int right = w - MPadX;
        _mBtnClose.SetBounds(right - 34, 12, 34, 32);
        right -= 34 + 2;
        _mBtnMin.SetBounds(right - 34, 12, 34, 32);
        right -= 34 + 10;
        _mBtnGear.SetBounds(right - 32, 12, 32, 32);
        right -= 32 + 10;
        _mSegLang.SetBounds(right - 132, 13, 132, 30);
        right -= 132 + 12;
        _mBtnManual.SetBounds(right - 158, 12, 158, 32);

        int contentH = h - MHeaderH - MBottomH - 8;

        int mainX = MPadX;
        int mainW = w - mainX - MPadX;

        _mMain.SetBounds(mainX, MHeaderH + 6, mainW, contentH);

        int minW = MMinClosedW;
        var workArea = Screen.FromControl(this).WorkingArea;
        minW = Math.Min(minW, workArea.Width);
        int minH = Math.Min(MMinH, workArea.Height);
        var minSize = new Size(minW, minH);
        if (MinimumSize != minSize) MinimumSize = minSize;

        _mStatus.SetBounds(0, 0, mainW, MStatusH);

        for (int i = 0; i < _mSeparators.Count; i++)
            _mSeparators[i].SetBounds(18, 62 + i * 56, mainW - 36, 1);

        const int usageY = 244;
        int usageH = _mUsageOpen ? 180 : 48;
        _mUsage.SetBounds(0, usageY, mainW, usageH);

        int advY = usageY + usageH + 12;
        int advH = _mAdvOpen ? 184 : 48;
        _mAdv.SetBounds(0, advY, mainW, advH);

        // header strip inside status
        _mSegMode.SetBounds(mainW - 18 - 236, 9, 236, 28);
        _mModeLabel.SetBounds(mainW - 18 - 236 - 54, 9, 48, 28);
        _mModeHint.SetBounds(18, 38, mainW - 36, 18);

        int rowsRight = mainW - 18;
        _mBtnModelMore.SetBounds(rowsRight - 32, 74, 32, 32);
        _mBtnModelPrimary.SetBounds(rowsRight - 32 - 8 - _mBtnModelPrimary.Width, 74, _mBtnModelPrimary.Width, 32);
        _mBtnEngine.SetBounds(rowsRight - _mBtnEngine.Width, 130, _mBtnEngine.Width, 32);
        _mBtnDiscordMore.SetBounds(rowsRight - 32, 186, 32, 32);
        _mBtnCheck.SetBounds(rowsRight - 32 - 8 - _mBtnCheck.Width, 186, _mBtnCheck.Width, 32);

        _mProgress.SetBounds(50, 102, Math.Max(80, mainW - 50 - 18 - 260), 4);

        _mUsageChevron.SetBounds(mainW - 48, 3, 34, 42);
        _mAdvChevron.SetBounds(mainW - 48, 3, 34, 42);
        LayoutMUsage(mainW);
        LayoutMAdvanced(mainW);

        _mBottom.SetBounds(0, h - MBottomH, w, MBottomH);

        FitMPill(_mBtnUpdates, 30);
        FitMPill(_mBtnAbout, 40);
        FitMPill(_mBtnTray, 40);
        FitMPill(_mBtnExit, 40);

        const int bottomGap = 6;
        int bx = w - MPadX;
        _mBtnExit.SetBounds(bx - _mBtnExit.Width, 14, _mBtnExit.Width, 34);
        bx -= _mBtnExit.Width + bottomGap;
        _mBtnTray.SetBounds(bx - _mBtnTray.Width, 14, _mBtnTray.Width, 34);
        bx -= _mBtnTray.Width + bottomGap;
        _mBtnAbout.SetBounds(bx - _mBtnAbout.Width, 14, _mBtnAbout.Width, 34);
        bx -= _mBtnAbout.Width + bottomGap;
        _mBtnUpdates.SetBounds(bx - _mBtnUpdates.Width, 14, _mBtnUpdates.Width, 34);

        int checkW = bx - _mBtnUpdates.Width - (MPadX + 2) - 10;
        if (checkW >= 150)
        {
            _mChkStart.Visible = true;
            _mChkStart.SetBounds(MPadX + 2, 18, Math.Min(260, checkW), 28);
        }
        else
        {
            _mChkStart.Visible = false;
        }

        _mBottom.Invalidate(true);

        _mTip.SetBounds(0, contentH - 22, mainW, 20);

        _mToast.SetBounds((w - _mToast.Width) / 2, h - MBottomH - 20 - _mToast.Height, _mToast.Width, _mToast.Height);

        int g = 5, c = 9;
        foreach (var grip in _mResizeGrips)
        {
            grip.Panel.Bounds = grip.Ht switch
            {
                13 => new Rectangle(0, 0, c, c),
                12 => new Rectangle(c, 0, w - c * 2, g),
                14 => new Rectangle(w - c, 0, c, c),
                10 => new Rectangle(0, c, g, h - c * 2),
                11 => new Rectangle(w - g, c, g, h - c * 2),
                16 => new Rectangle(0, h - c, c, c),
                15 => new Rectangle(c, h - g, w - c * 2, g),
                _  => new Rectangle(w - c, h - c, c, c)
            };
        }

        if (_mWelcome.Visible)
            LayoutMWelcome();

        Invalidate(true);
    }

    private void ForceRedraw()
    {
        if (!IsHandleCreated) return;
        NativeMethods.RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0185);
    }

    private void LayoutMUsage(int width)
    {
        _mUsageTitle.Text = T("Как пользоваться", "How to use", "如何使用");
        _mUsageTitle.Location = new Point(18, 14);

        var titles = new[]
        {
            T("Выберите режим", "Pick a mode", "选择模式"),
            T("Установите в Discord", "Install into Discord", "安装到 Discord"),
            T("Пишите в чат", "Chat as usual", "正常聊天")
        };
        var bodies = new[]
        {
            T("ИИ на компьютере — или Google без установки.", "Local AI — or Google with no setup.", "本机 AI — 或免安装的 Google。"),
            T("Один клик. Ваш Vencord, плагины и темы остаются на месте.", "One click. Your Vencord, plugins and themes stay intact.", "一键完成，保留您的 Vencord、插件和主题。"),
            T("Входящие переводятся сами, исходящие уходят на английском.", "Incoming is translated, outgoing goes out in English.", "收到的消息自动翻译，发出的消息以英文发送。")
        };

        int stepW = (width - 36 - 24) / 3;
        int idx = 0;
        for (int i = 0; i < 3; i++)
        {
            int x = 18 + i * (stepW + 12);
            var badge = (StepBadge)_mUsageItems[idx++];
            var title = (Label)_mUsageItems[idx++];
            var body = (Label)_mUsageItems[idx++];
            badge.SetBounds(x, 56, 24, 24);
            title.Text = titles[i];
            title.Location = new Point(x + 34, 53);
            body.Text = bodies[i];
            body.SetBounds(x + 34, 76, stepW - 36, 42);
        }

        _mGuide.Text = T("Открыть подробную инструкцию  →", "Open the full guide  →", "打开详细说明  →");
        _mGuide.SetBounds(width - 18 - 260, 152, 260, 18);
    }

    private void LayoutMAdvanced(int width)
    {
        _mAdvTitle.Text = T("Дополнительно", "Advanced", "高级");
        _mAdvTitle.Location = new Point(18, 14);

        _mAdvPathTitle.Text = T("Путь к модели", "Model path", "模型路径");
        _mAdvPathTitle.Location = new Point(18, 54);
        _mAdvPath.SetBounds(18, 72, 388, 18);
        _mBtnChangePath.Text = T("Изменить", "Change", "更改");
        _mBtnChangePath.SetBounds(414, 66, 86, 28);
        _mAdvPathHint.Text = T("Можно подключить любой .gguf", "Any .gguf file works", "支持任意 .gguf 文件");
        _mAdvPathHint.SetBounds(18, 100, 400, 18);

        _mAdvProfileTitle.Text = T("Профиль Discord", "Discord profile", "Discord 配置");
        _mAdvProfileTitle.Location = new Point(520, 54);
        _mBtnProfile.SetBounds(520, 72, 164, 28);
        _mBtnActivate.Text = T("Сделать активным", "Make active", "设为当前");
        _mBtnActivate.SetBounds(696, 72, 148, 28);
        _mAdvProfileHint.Text = T("Ваш текущий Vencord, плагины и темы остаются на месте.",
            "Your current Vencord, plugins and themes stay in place.",
            "您现有的 Vencord、插件和主题都会保留。");
        _mAdvProfileHint.SetBounds(520, 106, Math.Max(200, width - 538), 18);

        var divider = _mAdvItems.Count >= 9 ? _mAdvItems[8] : null;
        divider?.SetBounds(18, 132, width - 36, 1);

        _mAdvVersion.Text = T($"Версия {AppVersion}", $"Version {AppVersion}", $"版本 {AppVersion}");
        _mAdvVersion.Location = new Point(18, 148);
    }

    private void LayoutMWelcome()
    {
        int w = ClientSize.Width;
        int h = ClientSize.Height;

        SyncMWelcomeCards();
        SyncMWelcomeLanguages();

        int areaH = h - MHeaderH;
        _mWelcome.SetBounds(0, MHeaderH, w, areaH);

        const int cw = 600;
        const int ch = 462;
        int cx = (w - cw) / 2;
        int cy = (areaH - ch) / 2;

        _mWelcomeCard.SetBounds(cx, cy, cw, ch);

        _mWelcomeTitle.Text = T("Как переводить?", "How should it translate?", "如何翻译？");
        _mWelcomeTitle.SetBounds(32, 24, cw - 64, 30);
        _mWelcomeSub.Text = T("Выберите один раз — потом можно поменять в разделе «Состояние».",
            "Choose once — you can change it later under Status.",
            "选择一次即可，之后可在“状态”中修改。");
        _mWelcomeSub.SetBounds(32, 58, cw - 64, 20);

        var pc = (ModeCard)_mCardPc;
        pc.SetBounds(32, 92, 260, 210);
        _mCardGoogle.SetBounds(308, 92, 260, 210);

        _mWelcomeWar.Text = T("Warhammer и речевой фильтр работают только с ИИ на компьютере.",
            "Warhammer and the speech filter work only with local AI.",
            "Warhammer 和语音过滤仅在本机 AI 下可用。");
        _mWelcomeWar.SetBounds(32, 312, cw - 64, 18);

        _mWelcomeLang.Text = T("Языки перевода", "Languages", "翻译语言");
        _mWelcomeLang.SetBounds(32, 340, 110, 30);
        _mWSrc.SetBounds(150, 340, 160, 30);
        _mWSwap.SetBounds(316, 340, 30, 30);
        _mWDst.SetBounds(352, 340, 150, 30);

        _mWelcomeStart.Text = T("Продолжить", "Continue", "继续");
        _mWelcomeStart.SetBounds(cw - 32 - 160, 390, 160, 40);
        _mWelcomeLater.Text = T("Настрою позже", "I'll set it up later", "稍后设置");
        _mWelcomeLater.SetBounds(32, 396, 180, 28);
    }

    // ---------------------------------------------------------------- welcome

    private void ShowMWelcome()
    {
        if (_isSidePanelOpen)
            CloseSidePanel();

        SyncMWelcomeCards();

        MSelectWelcomeMode(_isGoogleMode);
        SyncMWelcomeLanguages();
        _mWelcome.Visible = true;
        _mWelcome.BringToFront();
        _mBtnManual.Visible = false;
        LayoutMWelcome();
    }

    private void HideMWelcome()
    {
        _mWelcome.Visible = false;
        _mBtnManual.Visible = true;
        var node = ReadConfig();
        node["wizard_done"] = true;
        WriteConfig(node);
    }

    private void MSelectWelcomeMode(bool google)
    {
        _mCardPc.Selected = !google;
        _mCardGoogle.Selected = google;
        _mCardPc.Invalidate();
        _mCardGoogle.Invalidate();
    }

    private void ApplyMWelcomeMode()
    {
        bool google = _mCardGoogle.Selected;
        SetMode(google, announce: false);
        HideMWelcome();
        ToastM(google
            ? T("Готово: перевод через Google", "Done: translating with Google", "完成：使用 Google 翻译")
            : T("Готово: ИИ будет работать на вашем компьютере", "Done: AI will run on your PC", "完成：AI 将在本机运行"));
        RefreshModernState();
    }

    private void SyncMWelcomeCards()
    {
        _mCardPc.Title = T("На компьютере", "On this PC", "本机运行");
        _mCardPc.Tagline = T("Перевод на вашем ПК. Текст не уходит в интернет.",
            "Translation runs on your PC. Text never leaves the machine.",
            "在您的电脑上翻译，文本不会离开本机。");
        _mCardPc.Pros = new[]
        {
            T("Работает без интернета", "Works without internet", "无需联网"),
            T("Данные остаются у вас", "Your data stays local", "数据留在本地")
        };
        _mCardPc.Cons = new[]
        {
            T("Скачать модель ~4,4 ГБ", "Download a ~4.4 GB model", "需下载约 4.4 GB 模型"),
            T("Видеокарта от 6 ГБ видеопамяти", "A GPU with 6+ GB of VRAM", "需要 6 GB 以上显存的显卡")
        };

        _mCardGoogle.Title = "Google";
        _mCardGoogle.Tagline = T("Перевод в облаке Google. Ничего устанавливать не нужно.",
            "Cloud translation by Google. Nothing to install.",
            "由 Google 云端翻译，无需安装任何东西。");
        _mCardGoogle.Pros = new[]
        {
            T("Работает сразу", "Works right away", "立即可用"),
            T("Не занимает место", "Takes no disk space", "不占磁盘空间")
        };
        _mCardGoogle.Cons = new[]
        {
            T("Нужен интернет", "Needs internet", "需要联网"),
            T("Текст уходит на сервер", "Text is sent to a server", "文本会发送到服务器")
        };

        _mCardPc.Invalidate();
        _mCardGoogle.Invalidate();
    }

    private void SyncMWelcomeLanguages()
    {
        if (_cbSourceLanguage != null && _cbSourceLanguage.Items.Count > 0)
            _mWSrc.Text = LangShort(_cbSourceLanguage.Items[_cbSourceLanguage.SelectedIndex].ToString() ?? "");
        if (_cbTargetLanguage != null && _cbTargetLanguage.Items.Count > 0)
            _mWDst.Text = LangShort(_cbTargetLanguage.Items[_cbTargetLanguage.SelectedIndex].ToString() ?? "");
    }

    private string LangShort(string text)
    {
        int i = 0;
        while (i < text.Length && !char.IsLetter(text[i]) && !char.IsDigit(text[i]))
            i++;
        string t = text.Substring(i).Trim();
        if (t.StartsWith("Автоопределение")) t = T("Авто", "Auto", "自动");
        return t;
    }

    private void ShowMLangMenu(PillButton anchor, bool source)
    {
        var combo = source ? _cbSourceLanguage : _cbTargetLanguage;
        if (combo == null) return;
        var menu = NewMMenu();
        for (int i = 0; i < combo.Items.Count; i++)
        {
            int index = i;
            string text = combo.Items[i].ToString() ?? "";
            MAddItem(menu, text, () =>
            {
                combo.SelectedIndex = index;
                SyncMWelcomeLanguages();
            });
        }
        ShowMMenu(menu, anchor, new Point(0, anchor.Height + 4));
    }

    // ---------------------------------------------------------------- mode

    private void SetMode(bool google, bool announce = true)
    {
        _isGoogleMode = google;

        if (google && _isServerHealthy)
        {
            try { StopServer(); } catch { }
        }

        var node = ReadConfig();
        node["google_mode"] = google;
        WriteConfig(node);

        if (google && _isWarhammerModeEnabled)
            _isWarhammerModeEnabled = false;
        try { UpdateWarhammerButtonStyle(); } catch { }

        _mSegMode.SelectedIndex = google ? 1 : 0;
        ApplyModeUi();
        RefreshModernState();

        if (announce)
        {
            ToastM(google
                ? T("Google: перевод в облаке, ничего устанавливать не нужно", "Google: cloud translation, nothing to install", "Google：云端翻译，无需安装")
                : T("ИИ на компьютере: нужна модель и запуск движка", "Local AI: needs a model and a running engine", "本机 AI：需要模型并启动引擎"));
        }
    }

    private void ApplyModeUi()
    {
        _mModeLabel.Text = T("Режим", "Mode", "模式");
        _mModeHint.Text = _isGoogleMode
            ? T("Перевод через Google: ничего скачивать и запускать не нужно. Нужен интернет.",
                "Google: nothing to download or launch. Internet required.",
                "Google：无需下载或启动，需要联网。")
            : T("ИИ работает на вашем ПК: приватно, без интернета. Нужна модель.",
                "AI runs on your PC: private, offline. A model is required.",
                "AI 在本机运行：私密、离线，需要模型。");

        if (_mSegMode.Items.Length >= 2)
            _mSegMode.Items[0] = T("На ПК", "On PC", "本机");
        _mSegMode.Invalidate();
    }

    // ---------------------------------------------------------------- refresh

    // Enumerating processes is expensive; the 400 ms UI sync only needs a fresh
    // answer every couple of seconds.
    private bool EngineProcessRunning()
    {
        long now = Environment.TickCount64;
        if (now - _engineProbeAt < 2000) return _engineProbeResult;
        _engineProbeAt = now;
        _engineProbeResult = IsProcessRunning("llama-server");
        return _engineProbeResult;
    }

    private void RefreshModernState()
    {
        if (!_modernReady || _mStatus == null || _mStatus.IsDisposed || !IsHandleCreated)
            return;

        bool downloading = _downloadCts != null;
        string modelPath = GetCurrentModelPath();
        bool modelReady = false;
        double modelGb = 0;
        try
        {
            if (File.Exists(modelPath))
            {
                var fi = new FileInfo(modelPath);
                modelGb = fi.Length / (1024.0 * 1024.0 * 1024.0);
                modelReady = fi.Length > 50 * 1024 * 1024;
            }
        }
        catch { }

        // model row
        if (_isGoogleMode)
        {
            _mDotModel.Mode = DotMode.Off;
            _mDotModel.DotColor = Pal.Dim;
            _mModelMain.Text = T("Модель не нужна", "No model needed", "无需模型");
            _mModelDetail.Text = T("Google переводит в облаке", "Google translates in the cloud", "Google 在云端翻译");
            _mBtnModelPrimary.Visible = false;
            _mBtnModelMore.Visible = false;
            _mProgress.Visible = false;
        }
        else if (downloading)
        {
            _mDotModel.Mode = DotMode.Warn;
            _mDotModel.DotColor = Pal.Warning;
            _mModelMain.Text = T("Модель скачивается", "Downloading the model", "正在下载模型");
            string progress = _lblDownloadProgress?.Text ?? "";
            _mModelDetail.Text = progress.Length > 0 ? progress : T("подготовка…", "preparing…", "准备中…");
            _mBtnModelPrimary.Text = T("Отмена", "Cancel", "取消");
            StyleMSecondary(_mBtnModelPrimary);
            _mBtnModelPrimary.Visible = true;
            _mBtnModelMore.Visible = false;
            _mProgress.Visible = true;
            if (_pbDownload != null)
            {
                _mProgress.Maximum = Math.Max(1, _pbDownload.Maximum);
                _mProgress.Value = _pbDownload.Value;
            }
        }
        else if (modelReady)
        {
            _mDotModel.Mode = DotMode.Ok;
            _mDotModel.DotColor = Pal.Success;
            string name = Path.GetFileNameWithoutExtension(modelPath);
            _mModelMain.Text = T("Модель готова", "Model ready", "模型就绪");
            string gbText = modelGb.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            if (_currentLang == "ru") gbText = gbText.Replace('.', ',');
            _mModelDetail.Text = T($"файл ИИ · {gbText} ГБ · {ShortModelName(name)}",
                $"AI file · {gbText} GB · {ShortModelName(name)}",
                $"AI 文件 · {gbText} GB · {ShortModelName(name)}");
            _mBtnModelPrimary.Text = T("Открыть папку", "Open folder", "打开文件夹");
            StyleMSecondary(_mBtnModelPrimary);
            _mBtnModelPrimary.Visible = true;
            _mBtnModelMore.Visible = true;
            _mProgress.Visible = false;
        }
        else
        {
            _mDotModel.Mode = DotMode.Off;
            _mDotModel.DotColor = Pal.Dim;
            _mModelMain.Text = T("Модель не найдена", "Model not found", "未找到模型");
            _mModelDetail.Text = T("скачать ~4,4 ГБ · или выберите Google", "download ~4.4 GB · or choose Google", "需下载约 4.4 GB · 或选择 Google");
            _mBtnModelPrimary.Text = T("Скачать модель", "Download model", "下载模型");
            StyleMPrimary(_mBtnModelPrimary);
            _mBtnModelPrimary.Visible = true;
            _mBtnModelMore.Visible = true;
            _mProgress.Visible = false;
        }

        // engine row
        bool engineStarting = !_isServerHealthy && EngineProcessRunning();

        if (_isGoogleMode)
        {
            _mDotEngine.Mode = DotMode.Off;
            _mDotEngine.DotColor = Pal.Dim;
            _mEngineMain.Text = T("Движок не нужен", "No engine needed", "无需引擎");
            _mEngineDetail.Text = T("ничего запускать не нужно", "nothing to launch", "无需启动任何程序");
            _mBtnEngine.Visible = false;
        }
        else if (_isServerHealthy)
        {
            _mDotEngine.Mode = DotMode.Ok;
            _mDotEngine.DotColor = Pal.Success;
            _mEngineMain.Text = T("Движок работает", "Engine running", "引擎运行中");
            _mEngineDetail.Text = T("Vulkan · видеопамять занята", "Vulkan · VRAM in use", "Vulkan · 显存已占用");
            _mBtnEngine.Text = T("Остановить", "Stop", "停止");
            _mBtnEngine.Enabled = true;
            _mBtnEngine.Visible = true;
            StyleMSecondary(_mBtnEngine);
        }
        else if (engineStarting)
        {
            _mDotEngine.Mode = DotMode.Warn;
            _mDotEngine.DotColor = Pal.Warning;
            _mEngineMain.Text = T("Движок запускается", "Engine starting", "引擎启动中");
            _mEngineDetail.Text = T("модель загружается в видеопамять", "loading the model into VRAM", "正在将模型载入显存");
            _mBtnEngine.Text = T("Остановить", "Stop", "停止");
            _mBtnEngine.Enabled = true;
            _mBtnEngine.Visible = true;
            StyleMSecondary(_mBtnEngine);
        }
        else
        {
            _mDotEngine.Mode = DotMode.Off;
            _mDotEngine.DotColor = Pal.Dim;
            if (modelReady)
            {
                _mEngineMain.Text = T("Движок выключен", "Engine off", "引擎已停止");
                _mEngineDetail.Text = T("запускает модель · видеопамять свободна", "runs the model · VRAM free", "运行模型 · 显存空闲");
                _mBtnEngine.Text = T("Запустить", "Start", "启动");
                _mBtnEngine.Enabled = true;
                _mBtnEngine.Fill = Pal.Accent;
                _mBtnEngine.HoverFill = Pal.AccentHover;
                _mBtnEngine.ForeColor = Color.White;
                _mBtnEngine.Bold = true;
            }
            else
            {
                _mEngineMain.Text = T("Движок выключен", "Engine off", "引擎已停止");
                _mEngineDetail.Text = T("сначала скачайте модель", "download a model first", "请先下载模型");
                _mBtnEngine.Text = T("Нужна модель", "Model required", "需要模型");
                _mBtnEngine.Enabled = false;
                _mBtnEngine.Fill = Color.FromArgb(49, 52, 59);
                _mBtnEngine.HoverFill = Color.FromArgb(49, 52, 59);
                _mBtnEngine.ForeColor = Pal.Dim;
                _mBtnEngine.Bold = false;
            }
            _mBtnEngine.Visible = true;
        }
        _mBtnEngine.Width = _mBtnEngine.Text.Length > 10 ? 132 : 112;

        // discord row
        bool discordInstalled = _btnUninstallDiscord != null && _btnUninstallDiscord.Visible;
        _mDiscordMain.Text = discordInstalled
            ? T("Discord · Translate AI", "Discord · Translate AI", "Discord · Translate AI")
            : "Discord";

        string discordText = _lblDiscordStatus?.Text ?? "";
        _mDiscordDetail.Text = StripStatusIcon(discordText);
        _mDiscordDetail.ForeColor = Pal.Muted;
        Color dc = _lblDiscordStatus?.ForeColor ?? Pal.Dim;
        _mDotDiscord.DotColor = dc;
        _mDotDiscord.Mode = dc == Color.FromArgb(34, 197, 94) ? DotMode.Ok
            : dc == Color.FromArgb(156, 163, 175) ? DotMode.Off
            : DotMode.Warn;

        string checkText = _btnInstallDiscord?.Text ?? "";
        _mBtnCheck.Text = StripStatusIcon(checkText);
        _mBtnCheck.Width = 110;
        _mBtnCheck.Visible = true;
        _mBtnDiscordMore.Visible = true;

        FitMPill(_mBtnModelPrimary, 32);
        FitMPill(_mBtnEngine, 34);
        FitMPill(_mBtnCheck, 34);
        FitMPill(_mBtnProfile, 34);
        FitMPill(_mBtnTray, 40);
        FitMPill(_mBtnExit, 40);
        FitMPill(_mBtnAbout, 40);

        // bottom bar labels can change language while the window is open
        _mChkStart.Text = T("Запускать свёрнутым в трей", "Start minimized to tray", "启动时最小化到托盘");
        _mBtnUpdates.Text = T("Проверить обновления", "Check for updates", "检查更新");

        // header
        _mBtnManual.Text = _isSidePanelOpen ? T("▤  Скрыть панель", "▤  Hide panel", "▤  隐藏面板")
                                            : T("▤  Ручной перевод", "▤  Manual translate", "▤  手动翻译");

        // advanced
        _mAdvPath.Text = modelPath;
        _mAdvProfileHint.Text = T("Ваш текущий Vencord, плагины и темы остаются на месте.",
            "Your current Vencord, plugins and themes stay in place.",
            "您现有的 Vencord、插件和主题都会保留。");
        if (_cbDiscordProfile != null)
        {
            string profile = _cbDiscordProfile.SelectedItem?.ToString() ?? "Translate AI";
            _mBtnProfile.Text = StripStatusIcon(profile);
        }

        // usage/advanced collapsed rows must reposition visible pieces
        LayoutModernShortcuts();
    }

    private void FitMPill(PillButton b, int extra)
    {
        if (string.IsNullOrEmpty(b.Text)) { b.Width = 0; return; }
        var size = TextRenderer.MeasureText(b.Text, b.Font);
        b.Width = size.Width + extra;
    }

    private static string ShortModelName(string name)
    {
        if (name.Contains("qwen", StringComparison.OrdinalIgnoreCase)) return "Qwen 2.5 7B";
        if (name.Contains("index", StringComparison.OrdinalIgnoreCase)) return "Index 2B";
        return name.Length > 22 ? name[..22] : name;
    }

    private static string StripStatusIcon(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        int i = 0;
        while (i < text.Length && (char.IsSurrogate(text[i]) || text[i] == ' ' ||
               char.GetUnicodeCategory(text[i]) == System.Globalization.UnicodeCategory.OtherSymbol ||
               char.GetUnicodeCategory(text[i]) == System.Globalization.UnicodeCategory.OtherNotAssigned))
        {
            i++;
        }
        // drop emoji variation selectors / ZWJ leftovers
        var s = text.Substring(i).TrimStart('️', ' ', '·');
        return s.Length > 0 ? s : text;
    }

    private void RestyleModernSide(int w, int h)
    {
        if (_pnlSideTranslator == null || _btnSideTranslate == null) return;

        w = Math.Max(MSideMinW, w);
        h = Math.Max(MSideMinH, h);
        int extra = h - 540;
        int dy = (int)Math.Round(extra * 0.35);
        int translateY = 250 + dy;
        int autoY = 293 + dy;
        int statusY = 322 + dy;
        int targetY = 348 + dy;
        int outputY = 384 + dy;
        int hintY = h - 34;
        int inputH = Math.Max(110, translateY - 8 - 76);
        int outputH = Math.Max(64, hintY - 4 - outputY);

        int clearX = w - 14 - 86;
        int pasteX = clearX - 6 - 92;
        int sourceComboW = Math.Max(110, pasteX - 6 - 14);
        int comboW = Math.Max(88, w - 250);
        int swapX = 80 + comboW + 6;

        _pnlSideTranslator.BackColor = Pal.Bg;
        _pnlSideTranslator.Padding = new Padding(14);

        _lblSideTitle.Font = _fSideTitle;
        _lblSideTitle.ForeColor = Pal.Text;
        _lblSideTitle.SetBounds(14, 8, w - 96, 26);

        _btnShowMain.SetBounds(w - 76, 6, 28, 28);
        _btnShowMain.BackColor = Color.FromArgb(38, 40, 45);
        _btnShowMain.ForeColor = Pal.Muted;
        _btnCloseSide.SetBounds(w - 42, 6, 28, 28);
        _btnCloseSide.BackColor = Color.FromArgb(38, 40, 45);
        _btnCloseSide.ForeColor = Pal.Muted;

        _cbSourceLanguage.SetBounds(14, 40, sourceComboW, 28);
        _cbSourceLanguage.BackColor = Color.FromArgb(31, 33, 38);
        _cbSourceLanguage.ForeColor = Pal.Text;
        _cbSourceLanguage.FlatStyle = FlatStyle.Flat;

        _btnSidePaste.SetBounds(pasteX, 40, 92, 28);
        _btnSideClear.SetBounds(clearX, 40, 86, 28);

        _txtSideInput.SetBounds(14, 76, w - 28, inputH);
        _txtSideInput.BackColor = Color.FromArgb(31, 33, 38);
        _txtSideInput.ForeColor = Pal.Text;

        _btnSideTranslate.SetBounds(14, translateY, w - 28, 36);
        _btnSideTranslate.BackColor = Pal.Accent;
        _btnSideTranslate.ForeColor = Color.White;
        _btnSideTranslate.Font = _fSideTranslate;

        _btnAutoTranslate.SetBounds(14, autoY, 166, 28);
        _btnWarhammerMode.SetBounds(186, autoY, w - 200, 28);

        _lblSideStatus.SetBounds(14, statusY, w - 28 - 28, 22);

        _lblTargetLang.SetBounds(14, targetY, 64, 26);
        _cbTargetLanguage.SetBounds(80, targetY, comboW, 28);
        _cbTargetLanguage.BackColor = Color.FromArgb(31, 33, 38);
        _cbTargetLanguage.ForeColor = Pal.Text;
        _cbTargetLanguage.FlatStyle = FlatStyle.Flat;

        _btnSwapLanguages.SetBounds(swapX, targetY, 30, 28);
        _btnToggleOutputMode.SetBounds(w - 14 - 22, statusY, 22, 22);
        _btnToggleOutputMode.FlatAppearance.BorderSize = 0;

        _btnSideCopy.SetBounds(w - 14 - 114, targetY, 114, 28);
        _btnSideCopy.BackColor = Color.FromArgb(49, 52, 59);
        _btnSideCopy.ForeColor = Pal.Body;
        _btnSideCopy.Font = _fSideCopy;

        _txtSideOutput.SetBounds(14, outputY, w - 28, outputH);
        _txtSideOutput.BackColor = Color.FromArgb(31, 33, 38);
        _txtSideOutput.ForeColor = Pal.Text;

        if (_picSideOutput != null)
        {
            _picSideOutput.SetBounds(14, outputY, w - 28, outputH);
            _picSideOutput.BackColor = Color.FromArgb(31, 33, 38);
        }

        _lblSideHint.SetBounds(14, hintY, w - 28, 18);
    }

    private void LayoutModernShortcuts()
    {
        int w = _mStatus.Width;
        if (w <= 0) return;
        int rowsRight = w - 18;
        _mBtnModelPrimary.SetBounds(rowsRight - 32 - 8 - _mBtnModelPrimary.Width, 74, _mBtnModelPrimary.Width, 32);
        _mBtnEngine.SetBounds(rowsRight - _mBtnEngine.Width, 130, _mBtnEngine.Width, 32);
        _mBtnCheck.SetBounds(rowsRight - 32 - 8 - _mBtnCheck.Width, 186, _mBtnCheck.Width, 32);
    }

    // ---------------------------------------------------------------- actions

    private void MModelPrimaryClick()
    {
        if (_downloadCts != null)
        {
            CancelDownload();
            return;
        }

        string path = GetCurrentModelPath();
        bool ready = File.Exists(path) && new FileInfo(path).Length > 50 * 1024 * 1024;
        if (ready)
            OpenModelFolder();
        else
            StartDownload(false);
    }

    private void ToggleMUsage()
    {
        _mUsageOpen = !_mUsageOpen;
        if (_mUsageOpen) _mAdvOpen = false;
        ApplyMAccordions();
    }

    private void ToggleMAdvanced()
    {
        _mAdvOpen = !_mAdvOpen;
        if (_mAdvOpen) _mUsageOpen = false;
        ApplyMAccordions();
    }

    private void ApplyMAccordions()
    {
        foreach (var item in _mUsageItems)
            item.Visible = _mUsageOpen;
        foreach (var item in _mAdvItems)
            item.Visible = _mAdvOpen;

        _mUsageChevron.Text = _mUsageOpen ? "▾" : "▸";
        _mAdvChevron.Text = _mAdvOpen ? "▾" : "▸";

        LayoutModern();
    }

    private void BeginModernAppUpdate()
    {
        if (!_modernReady || _mBtnUpdates.IsDisposed) return;

        _mBtnUpdates.Text = "⏳ 0%";
        _mBtnUpdates.ForeColor = Pal.Warning;
        _mBtnUpdates.HoverForeColor = Pal.Warning;
        FitMPill(_mBtnUpdates, 30);
        LayoutModern();
    }

    private void SetModernAppUpdateProgress(int percent)
    {
        if (!_modernReady || _mBtnUpdates.IsDisposed) return;

        string text = $"⏳ {Math.Clamp(percent, 0, 100)}%";
        if (_mBtnUpdates.Text == text) return;

        _mBtnUpdates.Text = text;
        FitMPill(_mBtnUpdates, 30);
        LayoutModern();
    }

    private void EndModernAppUpdate()
    {
        if (!_modernReady || _mBtnUpdates.IsDisposed) return;

        _mBtnUpdates.Text = T("Проверить обновления", "Check for updates", "检查更新");
        _mBtnUpdates.ForeColor = Pal.Accent;
        _mBtnUpdates.HoverForeColor = Pal.Text;
        FitMPill(_mBtnUpdates, 30);
        LayoutModern();
    }

    private void ToastM(string message)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => ToastM(message))); return; }
        _mToastText.Text = message;
        _mToast.Visible = true;
        _mToast.BringToFront();
        _mToastShown = true;
        if (_mToastTimer == null)
        {
            _mToastTimer = new System.Windows.Forms.Timer { Interval = 2400 };
            _mToastTimer.Tick += (_, _) =>
            {
                _mToastTimer!.Stop();
                _mToastShown = false;
                _mToast.Visible = false;
            };
        }
        _mToastTimer.Stop();
        _mToastTimer.Start();
    }

    private void OpenGuide()
    {
        try
        {
            string path = Path.Combine(_baseDir, "README.txt");
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
            else
                ShowAbout();
        }
        catch { }
    }

    // ---------------------------------------------------------------- menus

    private ContextMenuStrip NewMMenu()
    {
        return new ContextMenuStrip
        {
            BackColor = Pal.Card,
            ForeColor = Pal.Text,
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Font = UiFonts.Get(9.2f),
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()) { RoundedEdges = false },
            Padding = new Padding(4),
            MinimumSize = new Size(210, 0)
        };
    }

    private void ShowMMenu(ContextMenuStrip menu, Control anchor, Point offset)
    {
        // ContextMenuStrip owns a native window; without disposal every open
        // leaves USER handles behind until the GC eventually finalizes it.
        menu.Closed += (_, _) =>
        {
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!menu.IsDisposed) menu.Dispose();
                }));
            }
            catch
            {
                menu.Dispose();
            }
        };
        menu.Show(anchor, offset);
    }

    private static void MAddItem(ContextMenuStrip menu, string text, Action action, bool danger = false)
    {
        var item = new ToolStripMenuItem(text)
        {
            ForeColor = danger ? Pal.Danger : Pal.Text,
            BackColor = Pal.Card,
            Padding = new Padding(4, 5, 4, 5)
        };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    private static void MAddSeparator(ContextMenuStrip menu) => menu.Items.Add(new ToolStripSeparator());

    private void ShowMGearMenu()
    {
        var menu = NewMMenu();
        MAddItem(menu, T("Проверить обновления", "Check for updates", "检查更新"), () => CheckForUpdates(isManualClick: true));
        MAddItem(menu, T("Открыть папку программы", "Open program folder", "打开程序文件夹"), () =>
        {
            try { Process.Start(new ProcessStartInfo(_baseDir) { UseShellExecute = true })?.Dispose(); } catch { }
        });
        MAddItem(menu, T("Мастер первого запуска", "First-run wizard", "首次启动向导"), ShowMWelcome);
        MAddItem(menu, T("О программе", "About", "关于"), ShowAbout);
        MAddSeparator(menu);
        MAddItem(menu, T("Выход", "Exit", "退出"), FullExit);
        ShowMMenu(menu, _mBtnGear, new Point(-140, _mBtnGear.Height + 6));
    }

    private void ShowMModelMenu()
    {
        var menu = NewMMenu();
        bool downloading = _downloadCts != null;

        if (!downloading)
        {
            MAddItem(menu, T("Указать свой .gguf…", "Use a custom .gguf…", "选择自定义 .gguf…"), BrowseModelFile);
            MAddItem(menu, T("Скачать лёгкую · 2 ГБ", "Download light · 2 GB", "下载轻量版 · 2 GB"), () => StartDownload(true));
            MAddItem(menu, T("Скачать умную · 4,4 ГБ", "Download smart · 4.4 GB", "下载智能版 · 4.4 GB"), () => StartDownload(false));
            MAddItem(menu, T("Открыть папку с моделями", "Open models folder", "打开模型文件夹"), OpenModelFolder);
            MAddSeparator(menu);
            MAddItem(menu, T("Удалить модель…", "Delete model…", "删除模型…"), DeleteModelFile, danger: true);
        }
        else
        {
            MAddItem(menu, T("Приостановить загрузку", "Pause download", "暂停下载"), CancelDownload);
        }

        ShowMMenu(menu, _mBtnModelMore, new Point(-170, _mBtnModelMore.Height + 4));
    }

    private void ShowMDiscordMenu()
    {
        var menu = NewMMenu();
        MAddItem(menu, T("Обновить статус", "Refresh status", "刷新状态"), UpdateDiscordStatus);

        var profiles = VencordProfiles.Scan();
        if (profiles.Count >= 2)
        {
            MAddSeparator(menu);
            foreach (var profile in profiles)
            {
                string id = profile.Id;
                string label = (id == VencordProfiles.AiId ? "Translate AI" : T("Текущий Vencord", "Current Vencord", "当前 Vencord"))
                    + (id == VencordProfiles.GetActive() ? "  ✓" : "");
                MAddItem(menu, label, () => SwitchToDiscordProfile(id));
            }
        }

        if (_btnUninstallDiscord != null && _btnUninstallDiscord.Visible)
        {
            MAddSeparator(menu);
            MAddItem(menu, T("Удалить из Discord…", "Remove from Discord…", "从 Discord 移除…"), DeleteSelectedDiscordProfile, danger: true);
        }

        ShowMMenu(menu, _mBtnDiscordMore, new Point(-170, _mBtnDiscordMore.Height + 4));
    }

    private void ShowMProfileMenu()
    {
        var menu = NewMMenu();
        foreach (var profile in VencordProfiles.Scan())
        {
            string id = profile.Id;
            string label = (id == VencordProfiles.AiId ? "Translate AI" : T("Текущий Vencord", "Current Vencord", "当前 Vencord"))
                + (id == VencordProfiles.GetActive() ? "  ✓" : "");
            MAddItem(menu, label, () =>
            {
                SwitchToDiscordProfile(id);
                RefreshModernState();
            });
        }
        ShowMMenu(menu, _mBtnProfile, new Point(0, _mBtnProfile.Height + 4));
    }

    // ---------------------------------------------------------------- styling helpers

    private static void StyleMPrimary(PillButton b)
    {
        b.Fill = Pal.Accent;
        b.HoverFill = Pal.AccentHover;
        b.ForeColor = Color.White;
        b.Bold = true;
    }

    private static void StyleMSecondary(PillButton b)
    {
        b.Fill = Color.FromArgb(49, 52, 59);
        b.HoverFill = Color.FromArgb(58, 62, 70);
        b.ForeColor = Pal.Body;
        b.Bold = false;
    }

    private static void StyleMOutline(PillButton b)
    {
        b.Fill = Color.Transparent;
        b.HoverFill = Pal.Hover;
        b.ForeColor = Pal.Body;
        b.Stroke = Pal.Border;
        b.Bold = false;
    }

    private static void StyleMGhost(PillButton b)
    {
        b.Fill = Color.Transparent;
        b.HoverFill = Pal.Hover;
        b.ForeColor = Pal.Body;
        b.Bold = false;
    }

    // ---------------------------------------------------------------- window chrome

    private void MDragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        NativeMethods.ReleaseCapture();
        NativeMethods.SendMessage(Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero);
    }

    private void BuildMChrome()
    {
        AddResizeGrip(13, Cursors.SizeNWSE);
        AddResizeGrip(12, Cursors.SizeNS);
        AddResizeGrip(14, Cursors.SizeNESW);
        AddResizeGrip(10, Cursors.SizeWE);
        AddResizeGrip(11, Cursors.SizeWE);
        AddResizeGrip(16, Cursors.SizeNESW);
        AddResizeGrip(15, Cursors.SizeNS);
        AddResizeGrip(17, Cursors.SizeNWSE);
    }

    private void AddResizeGrip(int ht, Cursor cursor)
    {
        var p = new Panel { BackColor = Pal.Bg, Cursor = cursor, TabStop = false };
        p.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, 0xA1, (IntPtr)ht, IntPtr.Zero);
        };
        _mResizeGrips.Add((ht, p));
        Controls.Add(p);
        p.BringToFront();
    }

    internal void LayoutManualPanel()
    {
        if (_manualForm == null || _pnlSideTranslator == null) return;
        var size = _pnlSideTranslator.ClientSize;
        RestyleModernSide(size.Width, size.Height);
    }

    private void EnsureManualForm()
    {
        if (_manualForm != null && !_manualForm.IsDisposed) return;
        if (_pnlSideTranslator == null) return;

        _manualForm = new ManualTranslateForm(this, _pnlSideTranslator);
        _manualForm.AttachDrag(_lblSideTitle);
        _manualForm.AttachHeaderDrag(_pnlSideTranslator);
        ApplyManualPlacement();
    }

    internal void ApplyManualPlacement()
    {
        if (_manualForm == null) return;

        var cfg = ReadConfig();
        var anchor = Visible ? Screen.FromControl(this) : Screen.PrimaryScreen;
        var area = (anchor ?? Screen.PrimaryScreen)?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);

        int maxW = Math.Max(MSideMinW, Math.Min(MSideMaxW, area.Width));
        int minH = Math.Min(MSideMinH, area.Height);
        int w = Math.Clamp(ReadConfigInt(cfg, "manual_w", Math.Max(MSideMinW, _sideW)), MSideMinW, maxW);
        int h = Math.Clamp(ReadConfigInt(cfg, "manual_h", Math.Min(720, area.Height - 80)), minH, area.Height);

        int x = ReadConfigInt(cfg, "manual_x", int.MinValue);
        int y = ReadConfigInt(cfg, "manual_y", int.MinValue);
        if (x == int.MinValue || y == int.MinValue)
        {
            if (Visible && WindowState != FormWindowState.Minimized)
            {
                x = Right + 12;
                y = Top;
            }
            else
            {
                x = area.Left + (area.Width - w) / 2;
                y = area.Top + (area.Height - h) / 2;
            }
        }

        var target = Screen.FromRectangle(new Rectangle(x, y, w, h)).WorkingArea;
        x = Math.Clamp(x, target.Left, Math.Max(target.Left, target.Right - w));
        y = Math.Clamp(y, target.Top, Math.Max(target.Top, target.Bottom - h));
        _manualForm.Bounds = new Rectangle(x, y, w, h);
    }

    internal bool SnapManualMovingRect(ref NativeRect rect)
    {
        if (_manualForm == null || !_manualForm.Visible || !Visible) return false;
        return SnapRectToPartner(ref rect, Bounds);
    }

    internal bool SnapMainMovingRect(ref NativeRect rect)
    {
        if (_manualForm == null || !_manualForm.Visible || !Visible) return false;
        return SnapRectToPartner(ref rect, _manualForm.Bounds);
    }

    private static bool SnapRectToPartner(ref NativeRect rect, Rectangle partner)
    {
        const int magnet = 10;

        int w = rect.Right - rect.Left;
        int h = rect.Bottom - rect.Top;
        int ml = rect.Left, mt = rect.Top;
        int mr = rect.Right, mb = rect.Bottom;
        int pl = partner.Left, pt = partner.Top;
        int pr = partner.Right, pb = partner.Bottom;

        int bestLeft = ml, bestTop = mt;
        int bestDx = magnet + 1, bestDy = magnet + 1;

        void ConsiderX(int target)
        {
            int d = Math.Abs(ml - target);
            if (d > 0 && d <= magnet && d < bestDx) { bestDx = d; bestLeft = target; }
        }

        void ConsiderY(int target)
        {
            int d = Math.Abs(mt - target);
            if (d > 0 && d <= magnet && d < bestDy) { bestDy = d; bestTop = target; }
        }

        bool verticalOverlap = mt < pb && mb > pt;
        bool horizontalOverlap = ml < pr && mr > pl;

        if (verticalOverlap)
        {
            ConsiderX(pr);
            ConsiderX(pl - w);
        }
        if (horizontalOverlap)
        {
            ConsiderY(pb);
            ConsiderY(pt - h);
        }
        if (!verticalOverlap)
        {
            ConsiderX(pl);
            ConsiderX(pr - w);
        }
        if (!horizontalOverlap)
        {
            ConsiderY(pt);
            ConsiderY(pb - h);
        }

        if (bestDx > magnet && bestDy > magnet) return false;

        rect.Left = bestLeft;
        rect.Top = bestTop;
        rect.Right = bestLeft + w;
        rect.Bottom = bestTop + h;
        return true;
    }

    internal void SaveManualWindowState(ManualTranslateForm form)
    {
        try
        {
            var cfg = ReadConfig();
            if (form.WindowState == FormWindowState.Normal)
            {
                cfg["manual_x"] = form.Left;
                cfg["manual_y"] = form.Top;
                cfg["manual_w"] = form.Width;
                cfg["manual_h"] = form.Height;
                _sideW = form.Width;
            }
            cfg["side_width"] = _sideW;
            WriteConfig(cfg);
        }
        catch { }
    }

    private void SaveModernWindowState()
    {
        try
        {
            var cfg = ReadConfig();
            cfg["window_w"] = Math.Max(MMinClosedW, ClientSize.Width);
            cfg["window_h"] = ClientSize.Height;
            cfg["side_width"] = _sideW;
            WriteConfig(cfg);
        }
        catch { }
    }

    private static int ReadConfigInt(JsonObject node, string key, int fallback)
    {
        try
        {
            if (node[key] is JsonValue v && v.TryGetValue<int>(out int value))
                return value;
        }
        catch { }
        return fallback;
    }

    // ---------------------------------------------------------------- config helpers

    private JsonObject ReadConfig()
    {
        try
        {
            string path = Path.Combine(_baseDir, "config.json");
            if (File.Exists(path))
                return JsonNode.Parse(File.ReadAllText(path))?.AsObject() ?? new JsonObject();
        }
        catch { }
        return new JsonObject();
    }

    private void WriteConfig(JsonObject node)
    {
        try
        {
            File.WriteAllText(Path.Combine(_baseDir, "config.json"),
                node.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private bool HasConfigFlag(string key)
    {
        try
        {
            var node = ReadConfig();
            return node[key] is JsonValue v && v.TryGetValue<bool>(out bool b) && b;
        }
        catch { }
        return false;
    }
}

[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal struct NativeRect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

internal static class NativeMethods
{
    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}

internal class LineProgress : Control
{
    private int _maximum = 100;
    private int _value;

    public int Maximum
    {
        get => _maximum;
        set { _maximum = Math.Max(1, value); Invalidate(); }
    }

    public int Value
    {
        get => _value;
        set { _value = value; Invalidate(); }
    }

    public LineProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 4;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);
        Draw.FillRound(g, new Rectangle(0, 0, Width, Height), 2, Pal.Border);
        int w = Maximum <= 0 ? 0 : (int)(Width * Math.Clamp((double)Value / Maximum, 0, 1));
        if (w > 2)
            Draw.FillRound(g, new Rectangle(0, 0, w, Height), 2, Pal.Accent);
    }
}
