using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace control_center;

internal enum UpdateDialogMode
{
    Available,
    UpToDate
}

/// <summary>
/// Compact update dialog: version transition, short digest of the GitHub release
/// notes and explicit "update / later" buttons (yes/no) in the same window.
/// </summary>
internal sealed class UpdateForm : Form
{
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    private const int FormWidth = 600;
    private const int PadX = 24;
    private const int FooterHeight = 74;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly string _lang;
    private readonly UpdateDialogMode _mode;

    private UpdateForm(string lang, UpdateDialogMode mode)
    {
        _lang = lang;
        _mode = mode;

        Text = L("Обновление", "Update", "更新");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Pal.Bg;
        ForeColor = Pal.Text;
        Font = UiFonts.Get(9.5f);
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        Padding = new Padding(1);
    }

    public static UpdateForm ForAvailable(
        string lang, string currentVersion, string newVersion, string releaseTitle, IReadOnlyList<string> bullets)
        => Build(lang, UpdateDialogMode.Available, currentVersion, newVersion, releaseTitle, bullets);

    public static UpdateForm ForUpToDate(
        string lang, string currentVersion, string newVersion, string releaseTitle)
        => Build(lang, UpdateDialogMode.UpToDate, currentVersion, newVersion, releaseTitle, Array.Empty<string>());

    private static UpdateForm Build(
        string lang, UpdateDialogMode mode, string currentVersion, string newVersion,
        string releaseTitle, IReadOnlyList<string> bullets)
    {
        var form = new UpdateForm(lang, mode);
        form.BuildUi(currentVersion, newVersion, releaseTitle, bullets);
        return form;
    }

    private string L(string ru, string en, string zh)
        => _lang == "zh" ? zh : _lang == "en" ? en : ru;

    private void BuildUi(string currentVersion, string newVersion, string releaseTitle, IReadOnlyList<string> bullets)
    {
        int contentW = FormWidth - PadX * 2;

        var header = new Panel
        {
            BackColor = Pal.Bg,
            Bounds = new Rectangle(0, 0, FormWidth, 52)
        };
        header.MouseDown += DragWindow;
        Controls.Add(header);

        var headerTitle = new Label
        {
            Text = _mode == UpdateDialogMode.Available
                ? L("Доступно обновление", "Update available", "有可用更新")
                : L("Обновлений нет", "You are up to date", "已是最新版本"),
            Font = UiFonts.Get(9.5f, FontStyle.Bold),
            ForeColor = Pal.Muted,
            AutoSize = true,
            Location = new Point(PadX, 18)
        };
        headerTitle.MouseDown += DragWindow;
        header.Controls.Add(headerTitle);

        var close = new Button
        {
            Text = "✕",
            Font = UiFonts.Get(10f, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            BackColor = Pal.Bg,
            ForeColor = Pal.Dim,
            Size = new Size(38, 28),
            Location = new Point(FormWidth - 46, 12),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        close.FlatAppearance.BorderSize = 0;
        close.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 38, 40);
        close.Click += (_, _) =>
        {
            DialogResult = DialogResult.No;
            Close();
        };
        header.Controls.Add(close);

        int y = 62;

        var headFont = UiFonts.Get(19f, FontStyle.Bold);
        var current = new Label
        {
            Text = currentVersion,
            Font = headFont,
            ForeColor = _mode == UpdateDialogMode.Available ? Pal.Dim : Pal.Text,
            AutoSize = true,
            Location = new Point(PadX, y)
        };
        Controls.Add(current);

        int x = PadX + TextRenderer.MeasureText(currentVersion, headFont).Width + 12;

        if (_mode == UpdateDialogMode.Available && !string.IsNullOrWhiteSpace(newVersion))
        {
            var arrow = new Label
            {
                Text = "→",
                Font = UiFonts.Get(15f),
                ForeColor = Pal.Dim,
                AutoSize = true,
                Location = new Point(x, y + 5)
            };
            Controls.Add(arrow);
            x += TextRenderer.MeasureText("→", arrow.Font).Width + 12;

            var next = new Label
            {
                Text = newVersion,
                Font = headFont,
                ForeColor = Pal.Accent,
                AutoSize = true,
                Location = new Point(x, y)
            };
            Controls.Add(next);
        }
        else if (_mode == UpdateDialogMode.UpToDate)
        {
            var check = new Label
            {
                Text = "✓",
                Font = UiFonts.Get(15f, FontStyle.Bold),
                ForeColor = Pal.Success,
                AutoSize = true,
                Location = new Point(x, y + 5)
            };
            Controls.Add(check);
        }

        y += 40;

        var subFont = UiFonts.Get(9.5f);
        string subtitle = _mode == UpdateDialogMode.Available
            ? StripAppPrefix(releaseTitle)
            : L(
                "У вас уже установлена последняя версия. Могу перекачать свежую сборку с GitHub и переустановить её.",
                "You already have the latest version. I can re-download the latest build from GitHub and reinstall it.",
                "您已安装最新版本。可以从 GitHub 重新下载最新构建并覆盖安装。");

        if (string.IsNullOrWhiteSpace(subtitle))
            subtitle = L("Подробности доступны на странице релиза.", "See the release page for details.", "详情请见发布页面。");

        int subH = Math.Max(20, Math.Min(46, Measure(subtitle, subFont, contentW)));
        Controls.Add(new Label
        {
            Text = ClampText(subtitle, subFont, contentW, 46),
            Font = subFont,
            ForeColor = Pal.Body,
            AutoSize = false,
            Bounds = new Rectangle(PadX, y, contentW, subH)
        });

        y += subH + 16;

        if (_mode == UpdateDialogMode.Available)
        {
            Controls.Add(new Label
            {
                Text = L("Что нового", "What's new", "更新内容"),
                Font = UiFonts.Get(9f, FontStyle.Bold),
                ForeColor = Pal.Accent,
                AutoSize = true,
                Location = new Point(PadX, y)
            });
            y += 27;

            var bulletFont = UiFonts.Get(9.2f);
            int textX = PadX + 16;
            int textW = contentW - 16;

            if (bullets.Count == 0)
            {
                Controls.Add(new Label
                {
                    Text = L("Список изменений доступен на странице релиза.", "The changelog is available on the release page.", "更新日志请见发布页面。"),
                    Font = bulletFont,
                    ForeColor = Pal.Muted,
                    AutoSize = false,
                    Bounds = new Rectangle(textX, y, textW, 22)
                });
                y += 30;
            }
            else
            {
                foreach (string bullet in bullets)
                {
                    int h = Math.Max(20, Measure(bullet, bulletFont, textW) + 2);

                    Controls.Add(new Label
                    {
                        Text = "•",
                        Font = UiFonts.Get(9.5f, FontStyle.Bold),
                        ForeColor = Pal.Accent,
                        AutoSize = true,
                        Location = new Point(PadX, y - 1)
                    });

                    Controls.Add(new Label
                    {
                        Text = bullet,
                        Font = bulletFont,
                        ForeColor = Pal.Body,
                        AutoSize = false,
                        Bounds = new Rectangle(textX, y, textW, h)
                    });

                    y += h + 9;
                }
            }
        }

        int height = y + 18 + FooterHeight;
        ClientSize = new Size(FormWidth, height);

        int footerY = height - FooterHeight + 18;

        var later = MakeButton(
            _mode == UpdateDialogMode.Available
                ? L("Позже", "Later", "稍后")
                : L("Отмена", "Cancel", "取消"),
            110, Pal.Card, Pal.Body, Pal.Hover);
        later.DialogResult = DialogResult.No;
        later.Location = new Point(FormWidth - PadX - 150 - 10 - 110, footerY);
        Controls.Add(later);

        var primary = MakeButton(
            _mode == UpdateDialogMode.Available
                ? L("Обновить", "Update", "更新")
                : L("Перекачать", "Re-download", "重新下载"),
            150, Pal.Accent, Color.White, Pal.AccentHover);
        primary.DialogResult = DialogResult.Yes;
        primary.Location = new Point(FormWidth - PadX - 150, footerY);
        Controls.Add(primary);

        AcceptButton = primary;
        CancelButton = later;
    }

    private static Button MakeButton(string text, int width, Color back, Color fore, Color hover)
    {
        var button = new Button
        {
            Text = text,
            Font = UiFonts.Get(9.5f, FontStyle.Bold),
            BackColor = back,
            ForeColor = fore,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(width, 36),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = hover;
        button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(hover, 0.05f);
        return button;
    }

    private static string StripAppPrefix(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return string.Empty;
        const string prefix = "AI Translator ";
        if (title.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return title.Substring(prefix.Length).Trim();
        return title.Trim();
    }

    private static int Measure(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var size = TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        return size.Height;
    }

    private static string ClampText(string text, Font font, int width, int maxHeight)
    {
        if (Measure(text, font, width) <= maxHeight) return text;

        string trimmed = text.TrimEnd();
        while (trimmed.Length > 4 && Measure(trimmed + "…", font, width) > maxHeight)
        {
            int cut = trimmed.LastIndexOf(' ');
            trimmed = cut > 0 ? trimmed[..cut] : trimmed[..^1];
        }
        return trimmed + "…";
    }

    /// <summary>
    /// Turns a GitHub release body (markdown) into a short list of key changes:
    /// bullet lines only, markdown stripped, update/install instructions ignored.
    /// </summary>
    public static List<string> Summarize(string body, int maxBullets = 6)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(body)) return result;

        bool inHowTo = false;

        foreach (string rawLine in body.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;

            if (line.StartsWith("#", StringComparison.Ordinal))
            {
                string heading = CleanMarkdown(line.TrimStart('#').Trim()).ToLowerInvariant();
                if (heading.Contains("как обнов") || heading.Contains("how to update") ||
                    heading.Contains("установ") || heading.Contains("如何更新") || heading.Contains("安装"))
                {
                    inHowTo = true;
                }
                continue;
            }

            if (inHowTo) continue;

            bool isBullet = line.StartsWith("- ", StringComparison.Ordinal) ||
                            line.StartsWith("* ", StringComparison.Ordinal) ||
                            line.StartsWith("• ", StringComparison.Ordinal) ||
                            Regex.IsMatch(line, @"^\d+[.)]\s+");
            if (!isBullet) continue;

            string text = CleanMarkdown(Regex.Replace(line, @"^([-*•]|\d+[.)])\s+", ""));
            if (text.Length == 0) continue;

            result.Add(Shorten(text, 170));
            if (result.Count >= maxBullets) break;
        }

        if (result.Count == 0)
        {
            foreach (string rawLine in body.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;

                string text = CleanMarkdown(line);
                if (text.Length == 0) continue;

                result.Add(Shorten(text, 230));
                break;
            }
        }

        return result;
    }

    private static string CleanMarkdown(string text)
    {
        text = Regex.Replace(text, @"!\[([^\]]*)\]\([^)]*\)", "$1");
        text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]*\)", "$1");
        text = Regex.Replace(text, @"\*\*(.+?)\*\*", "$1");
        text = Regex.Replace(text, @"__(.+?)__", "$1");
        text = Regex.Replace(text, @"\*(.+?)\*", "$1");
        text = Regex.Replace(text, @"`([^`]*)`", "$1");
        text = Regex.Replace(text, @"<[^>]+>", "");
        text = text.Replace("\\", "");
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    private static string Shorten(string text, int maxLength)
    {
        if (text.Length <= maxLength) return text;

        string cut = text.Substring(0, maxLength);
        int lastSpace = cut.LastIndexOf(' ');
        if (lastSpace > maxLength / 2)
            cut = cut[..lastSpace];

        return cut.TrimEnd(' ', ',', '.', ';', ':', '—', '-') + "…";
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        using var pen = new Pen(Pal.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        e.Graphics.DrawLine(pen, 1, Height - FooterHeight, Width - 2, Height - FooterHeight);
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
}
