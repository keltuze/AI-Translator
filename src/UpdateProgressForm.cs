using System;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace control_center;

/// <summary>
/// Small non-modal window that shows real download progress for an app update,
/// so the user can see what is happening and cancel a stalled download.
/// </summary>
internal sealed class UpdateProgressForm : Form
{
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    private const int FormWidth = 520;
    private const int FormHeight = 252;
    private const int PadX = 24;
    private const int FooterHeight = 68;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly string _lang;
    private readonly LineProgress _bar = new();
    private readonly Label _percent = new();
    private readonly Label _detail = new();
    private readonly Label _hint = new();
    private readonly Button _cancel;
    private bool _allowClose;
    private bool _finished;
    private bool _cancelRequested;

    public event Action? CancelRequested;

    public UpdateProgressForm(string lang, string version)
    {
        _lang = lang;

        Text = L("Загрузка обновления", "Downloading update", "正在下载更新");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Pal.Bg;
        ForeColor = Pal.Text;
        Font = UiFonts.Get(9.5f);
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(FormWidth, FormHeight);
        ShowInTaskbar = false;
        ShowIcon = false;
        ControlBox = false;
        DoubleBuffered = true;
        Padding = new Padding(1);

        var header = new Panel
        {
            BackColor = Pal.Bg,
            Bounds = new Rectangle(0, 0, FormWidth, 50)
        };
        header.MouseDown += DragWindow;
        Controls.Add(header);

        var title = new Label
        {
            Text = L("Загрузка обновления", "Downloading update", "正在下载更新"),
            Font = UiFonts.Get(9.5f, FontStyle.Bold),
            ForeColor = Pal.Muted,
            AutoSize = true,
            Location = new Point(PadX, 17)
        };
        title.MouseDown += DragWindow;
        header.Controls.Add(title);

        var versionLabel = new Label
        {
            Text = version,
            Font = UiFonts.Get(9.5f, FontStyle.Bold),
            ForeColor = Pal.Accent,
            AutoSize = true,
            Location = new Point(FormWidth - PadX - 60, 17),
            TextAlign = ContentAlignment.MiddleRight
        };
        versionLabel.MouseDown += DragWindow;
        header.Controls.Add(versionLabel);

        _percent.Text = "0%";
        _percent.Font = UiFonts.Get(30f, FontStyle.Bold);
        _percent.ForeColor = Pal.Text;
        _percent.AutoSize = true;
        _percent.Location = new Point(PadX, 54);
        _percent.MouseDown += DragWindow;
        Controls.Add(_percent);

        _bar.SetBounds(PadX, 112, FormWidth - PadX * 2, 8);
        _bar.Maximum = 100;
        _bar.Value = 0;
        Controls.Add(_bar);

        _detail.Font = UiFonts.Get(9.2f);
        _detail.ForeColor = Pal.Body;
        _detail.AutoSize = false;
        _detail.Bounds = new Rectangle(PadX, 130, FormWidth - PadX * 2, 20);
        _detail.Text = L("Подключение к GitHub…", "Connecting to GitHub…", "正在连接 GitHub…");
        Controls.Add(_detail);

        _hint.Font = UiFonts.Get(8.6f);
        _hint.ForeColor = Pal.Dim;
        _hint.AutoSize = false;
        _hint.Bounds = new Rectangle(PadX, 154, FormWidth - PadX * 2, 18);
        _hint.Text = L(
            "Загрузку можно отменить — установка начнётся только после скачивания.",
            "You can cancel the download — installation starts only when it finishes.",
            "可以取消下载，安装只会在下载完成后开始。");
        Controls.Add(_hint);

        _cancel = new Button
        {
            Text = L("Отмена", "Cancel", "取消"),
            Font = UiFonts.Get(9.5f, FontStyle.Bold),
            BackColor = Pal.Card,
            ForeColor = Pal.Body,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(120, 36),
            Location = new Point(FormWidth - PadX - 120, FormHeight - FooterHeight + 16),
            Cursor = Cursors.Hand
        };
        _cancel.FlatAppearance.BorderSize = 0;
        _cancel.FlatAppearance.MouseOverBackColor = Pal.Hover;
        _cancel.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(Pal.Hover, 0.05f);
        _cancel.Click += (_, _) => RequestCancel();
        Controls.Add(_cancel);

        CancelButton = _cancel;
    }

    private string L(string ru, string en, string zh)
        => _lang == "zh" ? zh : _lang == "en" ? en : ru;

    public void SetConnecting(string? message = null)
    {
        Ui(() =>
        {
            _percent.Text = "…";
            _detail.Text = message ?? L("Подключение к GitHub…", "Connecting to GitHub…", "正在连接 GitHub…");
        });
    }

    public void SetStatus(string message)
    {
        Ui(() => _detail.Text = message);
    }

    public void SetProgress(long done, long total, double megabytesPerSecond)
    {
        Ui(() =>
        {
            double doneMb = done / (1024.0 * 1024.0);
            double totalMb = total > 0 ? total / (1024.0 * 1024.0) : 0;
            int percent = total > 0 ? (int)Math.Clamp(done * 100 / total, 0, 100) : 0;

            if (total > 0)
            {
                _percent.Text = percent + "%";
                _bar.Value = percent;
            }
            else
            {
                _percent.Text = doneMb.ToString("F1", CultureInfo.CurrentCulture) + " " + L("МБ", "MB", "MB");
                _bar.Value = 0;
            }

            string speed = megabytesPerSecond.ToString("F1", CultureInfo.CurrentCulture);
            string sizeText = total > 0
                ? $"{doneMb.ToString("F1", CultureInfo.CurrentCulture)} / {totalMb.ToString("F1", CultureInfo.CurrentCulture)} {L("МБ", "MB", "MB")} · {speed} {L("МБ/с", "MB/s", "MB/s")}"
                : $"{doneMb.ToString("F1", CultureInfo.CurrentCulture)} {L("МБ", "MB", "MB")} · {speed} {L("МБ/с", "MB/s", "MB/s")}";

            if (total > done && megabytesPerSecond > 0.15)
            {
                double seconds = (total - done) / (megabytesPerSecond * 1024.0 * 1024.0);
                if (seconds < 3600)
                {
                    string eta = seconds >= 60
                        ? $"{(int)(seconds / 60)} {L("мин", "min", "分钟")} {(int)(seconds % 60)} {L("с", "s", "秒")}"
                        : $"{Math.Max(1, (int)seconds)} {L("с", "s", "秒")}";
                    sizeText += " · ~" + eta;
                }
            }

            _detail.Text = sizeText;
        });
    }

    public void MarkInstalling()
    {
        Ui(() =>
        {
            _finished = true;
            _percent.Text = "100%";
            _bar.Value = 100;
            _detail.Text = L("Загрузка завершена. Перезапуск…", "Download complete. Restarting…", "下载完成，正在重启…");
            _hint.Text = L("Не закрывайте окно — приложение перезапустится автоматически.",
                "Keep this window open — the app will restart automatically.",
                "请保持窗口打开，应用将自动重启。");
            _cancel.Visible = false;
        });
    }

    private void MarkCancelling()
    {
        _cancel.Enabled = false;
        _cancel.Text = L("Отмена…", "Cancelling…", "正在取消…");
        _detail.Text = L("Останавливаем загрузку…", "Stopping the download…", "正在停止下载…");
    }

    public void FinishAndClose()
    {
        Ui(() =>
        {
            _finished = true;
            _allowClose = true;
            Close();
        });
    }

    private void RequestCancel()
    {
        if (_finished || _cancelRequested) return;
        _cancelRequested = true;
        MarkCancelling();
        CancelRequested?.Invoke();
    }

    private void Ui(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(action); } catch (InvalidOperationException) { }
            return;
        }
        action();
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            RequestCancel();
            return;
        }
        base.OnFormClosing(e);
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
