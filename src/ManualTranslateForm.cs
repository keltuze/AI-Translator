using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace control_center;

internal sealed class ManualTranslateForm : Form
{
    private readonly Form1 _owner;
    private readonly Panel _content;
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 500 };
    private readonly List<(int Ht, Panel Panel)> _resizeGrips = new();
    private bool _allowClose;

    public ManualTranslateForm(Form1 owner, Panel content)
    {
        _owner = owner;
        _content = content;

        Text = "AI Translator — Manual translation";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = Pal.Bg;
        ForeColor = Pal.Text;
        Font = UiFonts.Get(9f);
        AutoScaleMode = AutoScaleMode.None;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = true;
        KeyPreview = true;
        DoubleBuffered = true;
        MinimumSize = new Size(340, 520);
        MaximumSize = new Size(1200, 10000);

        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        content.Dock = DockStyle.Fill;
        content.Visible = true;
        Controls.Add(content);

        AddResizeGrip(13, Cursors.SizeNWSE);
        AddResizeGrip(12, Cursors.SizeNS);
        AddResizeGrip(14, Cursors.SizeNESW);
        AddResizeGrip(10, Cursors.SizeWE);
        AddResizeGrip(11, Cursors.SizeWE);
        AddResizeGrip(16, Cursors.SizeNESW);
        AddResizeGrip(15, Cursors.SizeNS);
        AddResizeGrip(17, Cursors.SizeNWSE);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                Hide();
            }
        };

        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _owner.SaveManualWindowState(this);
        };

        Move += (_, _) => QueueSave();
        Resize += (_, _) =>
        {
            LayoutResizeGrips();
            _owner.LayoutManualPanel();
            QueueSave();
        };
        ResizeEnd += (_, _) => _owner.SaveManualWindowState(this);

        Shown += (_, _) =>
        {
            LayoutResizeGrips();
            _owner.LayoutManualPanel();
        };
    }

    public void ShowManual()
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        _owner.ApplyManualPlacement();
        Show();
        BringToFront();
        Activate();
        _owner.LayoutManualPanel();
        _owner.SaveManualWindowState(this);
    }

    public void AttachDrag(Control control)
    {
        control.MouseDown += DragWindow;
    }

    public void AttachHeaderDrag(Panel panel)
    {
        panel.MouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Left && e.Y < 44)
                DragWindow(s, e);
        };
    }

    public void CloseForExit()
    {
        if (IsDisposed) return;
        _allowClose = true;
        Close();
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        NativeMethods.ReleaseCapture();
        NativeMethods.SendMessage(Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero);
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
        _resizeGrips.Add((ht, p));
        Controls.Add(p);
        p.BringToFront();
    }

    private void LayoutResizeGrips()
    {
        int w = ClientSize.Width;
        int h = ClientSize.Height;
        const int g = 5, c = 9;
        foreach (var grip in _resizeGrips)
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
    }

    private void QueueSave()
    {
        if (!Visible) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0216) // WM_MOVING
        {
            var rect = Marshal.PtrToStructure<NativeRect>(m.LParam);
            if (_owner.SnapManualMovingRect(ref rect))
            {
                Marshal.StructureToPtr(rect, m.LParam, false);
                m.Result = (IntPtr)1;
                return;
            }
        }
        base.WndProc(ref m);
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

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            _saveTimer.Stop();
            _owner.SaveManualWindowState(this);
        }
        _owner.OnManualVisibilityChanged(Visible);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _saveTimer.Stop();
        _owner.SaveManualWindowState(this);
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _saveTimer.Dispose();
        base.Dispose(disposing);
    }
}
