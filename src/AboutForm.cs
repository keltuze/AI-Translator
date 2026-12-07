using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace control_center;

/// <summary>
/// Compact "About" dialog: version, author, license and third-party credits.
/// Credits are intentionally kept out of the main window.
/// </summary>
public sealed class AboutForm : Form
{
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private static readonly Color Bg = Color.FromArgb(28, 29, 33);
    private static readonly Color Card = Color.FromArgb(43, 45, 49);
    private static readonly Color Border = Color.FromArgb(58, 62, 70);
    private static readonly Color TextMain = Color.FromArgb(235, 238, 242);
    private static readonly Color TextBody = Color.FromArgb(205, 210, 220);
    private static readonly Color TextDim = Color.FromArgb(150, 156, 168);
    private static readonly Color Accent = Color.FromArgb(96, 165, 250);
    private static readonly Color AccentStrong = Color.FromArgb(88, 101, 242);
    private static readonly Color Warm = Color.FromArgb(249, 115, 22);
    private static readonly Color Good = Color.FromArgb(120, 200, 160);

    private readonly string _lang;
    private readonly string _version;
    private readonly string _repo;
    private readonly ToolTip _tips = new();
    private Image? _appIcon;

    private TableLayoutPanel _content = null!;
    private int _row;

    public AboutForm(string lang, string version, string repo)
    {
        _lang = lang;
        _version = version;
        _repo = repo;

        Text = L("О программе", "About", "关于");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(600, 760);
        MinimumSize = new Size(560, 560);
        BackColor = Bg;
        ForeColor = TextMain;
        Font = UiFonts.Get(9.5f);
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        Padding = new Padding(1);

        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                Close();
        };

        BuildUi();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int pref = DWMWCP_ROUND;
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
        }
        catch { }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tips.Dispose();
            _appIcon?.Dispose();
        }
        base.Dispose(disposing);
    }

    private string L(string ru, string en, string zh)
        => _lang == "zh" ? zh : _lang == "en" ? en : ru;

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Bg
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        Controls.Add(root);

        root.Controls.Add(BuildHeader(), 0, 0);

        _content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            AutoScroll = true,
            BackColor = Bg,
            Padding = new Padding(22, 6, 22, 6),
            Margin = Padding.Empty
        };
        _content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(_content, 0, 1);

        root.Controls.Add(BuildFooter(), 0, 2);

        AddRow(BuildHero());
        AddRow(BuildAuthorCard());
        AddRow(BuildLicenseCard());
        AddRow(BuildCreditsCard());
        AddRow(BuildLinksCard());

        DisableMnemonics(this);
    }

    private static void DisableMnemonics(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (child is Label label)
                label.UseMnemonic = false;
            if (child.HasChildren)
                DisableMnemonics(child);
        }
    }

    private void AddRow(Control control)
    {
        _content.RowCount = _row + 1;
        _content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        control.Dock = DockStyle.Top;
        control.Margin = new Padding(0, 0, 0, 8);
        _content.Controls.Add(control, 0, _row);
        _row++;
    }

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Bg };
        header.MouseDown += DragWindow;

        var title = new Label
        {
            Text = "AI Translator  ·  " + L("о программе", "about", "关于"),
            Font = UiFonts.Get(9.5f, FontStyle.Bold),
            ForeColor = TextDim,
            AutoSize = true,
            Location = new Point(22, 14)
        };
        title.MouseDown += DragWindow;

        var close = new Button
        {
            Text = "✕",
            Font = UiFonts.Get(10f, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            BackColor = Bg,
            ForeColor = TextDim,
            Size = new Size(40, 30),
            Location = new Point(Width - 48, 8),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        close.FlatAppearance.BorderSize = 0;
        close.FlatAppearance.MouseOverBackColor = Color.FromArgb(120, 45, 45);
        close.Click += (s, e) => Close();

        header.Controls.Add(title);
        header.Controls.Add(close);
        header.Resize += (s, e) => close.Location = new Point(header.Width - close.Width - 8, 8);
        return header;
    }

    private Control BuildHero()
    {
        var hero = new Panel
        {
            Height = 86,
            BackColor = Bg,
            Dock = DockStyle.Top
        };

        Image? image = LoadAppIcon();
        _appIcon = image;
        if (image != null)
        {
            hero.Controls.Add(new PictureBox
            {
                Image = image,
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(64, 64),
                Location = new Point(0, 4)
            });
        }

        hero.Controls.Add(new Label
        {
            Text = "AI Translator",
            Font = UiFonts.Get(20f, FontStyle.Bold),
            ForeColor = TextMain,
            AutoSize = true,
            Location = new Point(80, 2)
        });

        hero.Controls.Add(new Label
        {
            Text = _version + "   ·   " + L(
                "Локальный переводчик для Discord и ПК",
                "Local translator for Discord & PC",
                "Discord 与 PC 本地翻译器"),
            Font = UiFonts.Get(9.5f),
            ForeColor = TextDim,
            AutoSize = true,
            Location = new Point(82, 44)
        });

        hero.Controls.Add(new Label
        {
            Text = L(
                "100% локально  ·  без облака  ·  без подписок",
                "100% local  ·  no cloud  ·  no subscriptions",
                "100% 本地  ·  无云端  ·  无订阅"),
            Font = UiFonts.Get(8.5f),
            ForeColor = Good,
            AutoSize = true,
            Location = new Point(82, 68)
        });

        return hero;
    }

    private Control BuildAuthorCard()
    {
        var card = Section(L("Автор", "Author", "作者"));

        card.Controls.Add(new Label
        {
            Text = "KelTuze",
            Font = UiFonts.Get(13f, FontStyle.Bold),
            ForeColor = TextMain,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        });

        string discordText = L(
            "Discord: @keltuze  —  нажмите, чтобы скопировать",
            "Discord: @keltuze  —  click to copy",
            "Discord: @keltuze  —  点击复制");
        LinkLabel? discord = null;
        discord = Link(discordText, () =>
        {
            if (discord == null) return;
            CopyToClipboard("keltuze", discord, discordText);
        }, Accent);
        card.Controls.Add(discord);

        card.Controls.Add(Link(
            L("♥  Поддержать на Boosty", "♥  Support on Boosty", "♥  在 Boosty 上支持"),
            () => OpenUrl("https://boosty.to/keltuze"),
            Warm));

        return card;
    }

    private Control BuildLicenseCard()
    {
        var card = Section(L("Лицензия", "License", "许可证"));

        card.Controls.Add(new Label
        {
            Text = "Apache License 2.0",
            Font = UiFonts.Get(11.5f, FontStyle.Bold),
            ForeColor = TextMain,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        });

        card.Controls.Add(WrapLabel(L(
            "Код открыт: можно использовать, изменять и распространять, сохраняя уведомление об авторстве. Программа бесплатна; донаты — добровольные.",
            "Open source: you may use, modify and redistribute it while keeping the copyright notice. The app is free; donations are voluntary.",
            "开源：在保留版权声明的前提下，可自由使用、修改和分发。软件免费，捐赠自愿。")));

        card.Controls.Add(Link(
            L("Открыть текст лицензии", "Open license text", "打开许可证文本"),
            OpenLicense,
            Accent));

        return card;
    }

    private Control BuildCreditsCard()
    {
        var card = Section(L("Благодарности", "Credits", "致谢"));

        card.Controls.Add(WrapLabel(L(
            "Проект использует открытые технологии:",
            "Built with open-source technology:",
            "本项目使用以下开源技术：")));

        AddCredit(card, "Vencord", "GPL-3.0", "https://github.com/Vendicated/Vencord");
        AddCredit(card, "llama.cpp", "MIT", "https://github.com/ggml-org/llama.cpp");
        AddCredit(card, "Qwen 2.5 7B Instruct", "Apache-2.0", "https://huggingface.co/Qwen/Qwen2.5-7B-Instruct");
        AddCredit(card, "Index-Translate-2B", "Apache-2.0", "https://huggingface.co/IndexTeam/Index-Translate-2B-GGUF");

        card.Controls.Add(WrapLabel(L(
            "Vencord поставляется отдельным компонентом под GPL-3.0; его исходники доступны по ссылке выше.",
            "Vencord is shipped as a separate GPL-3.0 component; its source is available at the link above.",
            "Vencord 作为独立的 GPL-3.0 组件分发，源码见上方链接。"), dim: true));

        return card;
    }

    private Control BuildLinksCard()
    {
        var card = Section(L("Ссылки", "Links", "链接"));

        card.Controls.Add(Link(
            "GitHub  ·  " + _repo,
            () => OpenUrl("https://github.com/" + _repo),
            Accent));

        card.Controls.Add(Link(
            L("Последние релизы", "Latest releases", "最新版本"),
            () => OpenUrl("https://github.com/" + _repo + "/releases"),
            Accent));

        return card;
    }

    private Control BuildFooter()
    {
        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Bg };

        footer.Controls.Add(new Label
        {
            Text = "© 2026 KelTuze  ·  Apache-2.0",
            Font = UiFonts.Get(8.5f),
            ForeColor = TextDim,
            AutoSize = true,
            Location = new Point(22, 22)
        });

        var close = new Button
        {
            Text = L("Закрыть", "Close", "关闭"),
            Font = UiFonts.Get(9.5f, FontStyle.Bold),
            BackColor = AccentStrong,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(120, 34),
            Location = new Point(Width - 142, 14),
            Cursor = Cursors.Hand
        };
        close.FlatAppearance.BorderSize = 0;
        close.FlatAppearance.MouseOverBackColor = Color.FromArgb(110, 124, 255);
        close.Click += (s, e) => Close();

        footer.Controls.Add(close);
        footer.Resize += (s, e) => close.Location = new Point(footer.Width - close.Width - 22, 14);
        return footer;
    }

    private FlowLayoutPanel Section(string title)
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Card,
            Padding = new Padding(16, 10, 16, 10),
            Margin = new Padding(0, 0, 0, 8),
            Dock = DockStyle.Top
        };

        panel.Controls.Add(new Label
        {
            Text = title,
            Font = UiFonts.Get(10f, FontStyle.Bold),
            ForeColor = Accent,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        });

        return panel;
    }

    private Label WrapLabel(string text, bool dim = false)
    {
        return new Label
        {
            Text = text,
            Font = UiFonts.Get(9f),
            ForeColor = dim ? TextDim : TextBody,
            AutoSize = true,
            MaximumSize = new Size(500, 0),
            Margin = new Padding(0, 2, 0, 6)
        };
    }

    private LinkLabel Link(string text, Action onClick, Color color)
    {
        var link = new LinkLabel
        {
            Text = text,
            Font = UiFonts.Get(9f),
            LinkColor = color,
            ActiveLinkColor = Color.White,
            VisitedLinkColor = color,
            AutoSize = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 2, 0, 2)
        };
        link.LinkClicked += (s, e) =>
        {
            try { onClick(); } catch { }
        };
        return link;
    }

    private void AddCredit(FlowLayoutPanel card, string name, string license, string url)
    {
        var link = Link($"{name}  —  {license}", () => OpenUrl(url), Accent);
        _tips.SetToolTip(link, url);
        card.Controls.Add(link);
    }

    private void CopyToClipboard(string value, LinkLabel link, string original)
    {
        try
        {
            Clipboard.SetText(value);
        }
        catch
        {
            return;
        }

        link.Text = L("Скопировано ✓", "Copied ✓", "已复制 ✓");
        var timer = new System.Windows.Forms.Timer { Interval = 1500 };
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            timer.Dispose();
            if (!link.IsDisposed)
                link.Text = original;
        };
        timer.Start();
    }

    private void OpenLicense()
    {
        string local = Path.Combine(AppContext.BaseDirectory, "LICENSE");
        if (File.Exists(local))
        {
            OpenUrl(local);
            return;
        }
        OpenUrl("https://www.apache.org/licenses/LICENSE-2.0");
    }

    private static void OpenUrl(string url)
    {
        Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true })?.Dispose();
    }

    private static Image? LoadAppIcon()
    {
        try
        {
            using Icon? icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (icon != null)
                return icon.ToBitmap();
        }
        catch { }

        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "ai_translator.ico");
            if (File.Exists(path))
            {
                using var icon = new Icon(path);
                return icon.ToBitmap();
            }
        }
        catch { }

        return null;
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }
}
