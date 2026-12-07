using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace control_center;

internal static class Pal
{
    public static readonly Color Bg = Color.FromArgb(24, 25, 29);
    public static readonly Color Card = Color.FromArgb(38, 40, 45);
    public static readonly Color CardAlt = Color.FromArgb(31, 33, 38);
    public static readonly Color Hover = Color.FromArgb(48, 51, 58);
    public static readonly Color Border = Color.FromArgb(55, 58, 66);
    public static readonly Color Text = Color.FromArgb(236, 238, 242);
    public static readonly Color Body = Color.FromArgb(206, 211, 220);
    public static readonly Color Muted = Color.FromArgb(150, 156, 168);
    public static readonly Color Dim = Color.FromArgb(112, 118, 130);
    public static readonly Color Accent = Color.FromArgb(88, 101, 242);
    public static readonly Color AccentHover = Color.FromArgb(108, 120, 255);
    public static readonly Color Success = Color.FromArgb(87, 199, 133);
    public static readonly Color Warning = Color.FromArgb(245, 176, 65);
    public static readonly Color Danger = Color.FromArgb(237, 66, 69);
    public static readonly Color AccentSoft = Color.FromArgb(37, 48, 92);
    public static readonly Color SuccessSoft = Color.FromArgb(33, 61, 47);
    public static readonly Color WarningSoft = Color.FromArgb(70, 53, 28);
}

internal static class UiFonts
{
    private static readonly Dictionary<(float Size, FontStyle Style), Font> Cache = new();

    public static Font Get(float size, FontStyle style = FontStyle.Regular)
    {
        var key = (size, style);
        lock (Cache)
        {
            if (!Cache.TryGetValue(key, out var font))
            {
                font = new Font("Segoe UI", size, style);
                Cache[key] = font;
            }
            return font;
        }
    }
}

internal static class Draw
{
    public static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, Rectangle r, int radius, Color color)
    {
        using var path = RoundRect(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void StrokeRound(Graphics g, Rectangle r, int radius, Color color)
    {
        using var path = RoundRect(r, radius);
        using var pen = new Pen(color);
        g.DrawPath(pen, path);
    }
}

internal class PillButton : Control
{
    public int Radius { get; set; } = 9;
    public Color Fill { get; set; } = Color.Transparent;
    public Color HoverFill { get; set; } = Pal.Hover;
    public Color Stroke { get; set; } = Color.Transparent;
    public Color? HoverForeColor { get; set; }
    public bool Bold { get; set; }
    public bool LeftAlign { get; set; }
    public bool Chevron { get; set; }
    public bool IsOn { get; set; }

    private bool _hover;
    private bool _down;

    public PillButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        ForeColor = Pal.Text;
        Cursor = Cursors.Hand;
        TabStop = false;
        Font = new Font("Segoe UI", 9f);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var fill = _down ? ControlPaint.Dark(HoverFill, 0.08f) : (_hover ? HoverFill : Fill);
        if (fill.A > 0)
            Draw.FillRound(g, rect, Radius, fill);
        if (Stroke.A > 0)
            Draw.StrokeRound(g, rect, Radius, Stroke);

        var color = _hover && HoverForeColor.HasValue ? HoverForeColor.Value : ForeColor;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        flags |= LeftAlign ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
        var textRect = LeftAlign ? new Rectangle(11, 0, Width - 15, Height) : rect;
        if (Chevron)
            textRect.Width -= 18;
        TextRenderer.DrawText(g, Text, Font, textRect, color, flags);

        if (Chevron)
        {
            var chevronRect = new Rectangle(Width - 22, 0, 14, Height);
            TextRenderer.DrawText(g, "▾", Font, chevronRect, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }
}

internal class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        DoubleBuffered = true;
    }
}

internal static class Surface
{
    public static Color Of(Control? parent) =>
        parent is Card card ? card.FillColor : (parent?.BackColor ?? Pal.Bg);
}

internal class Card : Panel
{
    public int Radius { get; set; } = 14;
    public Color FillColor { get; set; } = Pal.Card;
    public Color StrokeColor { get; set; } = Pal.Border;

    public Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Pal.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Draw.FillRound(g, rect, Radius, FillColor);
        Draw.StrokeRound(g, rect, Radius, StrokeColor);
    }
}

internal enum DotMode { Ok, Off, Warn }

internal class StatusDot : Control
{
    public DotMode Mode { get; set; } = DotMode.Off;
    public Color DotColor { get; set; } = Pal.Dim;

    public StatusDot()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(20, 20);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);

        var rect = new Rectangle(1, 1, 17, 17);
        if (Mode == DotMode.Ok)
        {
            using var brush = new SolidBrush(DotColor);
            g.FillEllipse(brush, rect);
            using var pen = new Pen(Color.FromArgb(24, 25, 29), 2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(pen, new[]
            {
                new PointF(5.5f, 10f),
                new PointF(8.5f, 13f),
                new PointF(14f, 6.5f)
            });
        }
        else if (Mode == DotMode.Warn)
        {
            using var brush = new SolidBrush(DotColor);
            g.FillEllipse(brush, rect);
            using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            TextRenderer.DrawText(g, "!", font, rect, Color.FromArgb(28, 22, 12),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        else
        {
            using var pen = new Pen(DotColor, 1.4f);
            g.DrawEllipse(pen, rect);
        }
    }
}

internal class StepBadge : Control
{
    public string Number { get; set; } = "1";

    public StepBadge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(24, 24);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);
        Draw.FillRound(g, new Rectangle(0, 0, 23, 23), 12, Pal.AccentSoft);
        using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        TextRenderer.DrawText(g, Number, font, new Rectangle(0, 0, 23, 23), Pal.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal class Segmented : Control
{
    public string[] Items { get; set; } = Array.Empty<string>();
    public int SelectedIndex { get; set; }
    public event EventHandler? SelectionChanged;

    public Segmented()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Draw.FillRound(g, rect, 9, Pal.CardAlt);
        Draw.StrokeRound(g, rect, 9, Pal.Border);

        int count = Math.Max(1, Items.Length);
        int cell = (Width - 4) / count;
        for (int i = 0; i < count; i++)
        {
            var cellRect = new Rectangle(2 + i * cell, 2, cell, Height - 4);
            if (i == SelectedIndex)
                Draw.FillRound(g, cellRect, 7, Color.FromArgb(60, 64, 74));
            var color = i == SelectedIndex ? Pal.Text : Pal.Muted;
            TextRenderer.DrawText(g, i < Items.Length ? Items[i] : "", Font, cellRect, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && Items.Length > 0)
        {
            int cell = Math.Max(1, (Width - 4) / Items.Length);
            int index = Math.Clamp((e.X - 2) / cell, 0, Items.Length - 1);
            if (index != SelectedIndex)
            {
                SelectedIndex = index;
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        base.OnMouseDown(e);
    }
}

internal class CheckControl : Control
{
    public bool Checked { get; set; }
    public event EventHandler? CheckedChanged;

    public CheckControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        ForeColor = Pal.Body;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9f);
        Height = 26;
    }

    protected override void OnClick(EventArgs e)
    {
        Checked = !Checked;
        Invalidate();
        CheckedChanged?.Invoke(this, EventArgs.Empty);
        base.OnClick(e);
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);

        var box = new Rectangle(0, (Height - 18) / 2, 18, 18);
        if (Checked)
        {
            Draw.FillRound(g, box, 5, Pal.Accent);
            using var pen = new Pen(Color.White, 1.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(pen, new[]
            {
                new PointF(box.X + 4.5f, box.Y + 9.5f),
                new PointF(box.X + 7.6f, box.Y + 12.5f),
                new PointF(box.X + 13.2f, box.Y + 5.8f)
            });
        }
        else
        {
            Draw.FillRound(g, box, 5, Pal.CardAlt);
            Draw.StrokeRound(g, box, 5, Pal.Border);
        }

        var textRect = new Rectangle(26, 0, Width - 26, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding |
            TextFormatFlags.EndEllipsis);
    }
}

internal class LogoBox : Control
{
    public LogoBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(30, 30);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);

        var rect = new Rectangle(0, 0, 29, 29);
        using var path = Draw.RoundRect(rect, 8);
        using var brush = new LinearGradientBrush(rect,
            Color.FromArgb(45, 196, 220), Color.FromArgb(88, 101, 242), 45f);
        g.FillPath(brush, path);

        using var font = new Font("Segoe UI", 12f, FontStyle.Bold);
        TextRenderer.DrawText(g, "A", font, rect, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

internal class ModeCard : Control
{
    public string Title { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string[] Pros { get; set; } = Array.Empty<string>();
    public string[] Cons { get; set; } = Array.Empty<string>();
    public bool Selected { get; set; }
    public event EventHandler? Chosen;

    private bool _hover;

    public ModeCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnClick(EventArgs e)
    {
        Chosen?.Invoke(this, EventArgs.Empty);
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Surface.Of(Parent)))
            g.FillRectangle(bg, ClientRectangle);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var fill = Selected ? Color.FromArgb(34, 39, 56) : (_hover ? Pal.Hover : Pal.CardAlt);
        Draw.FillRound(g, rect, 12, fill);
        if (Selected)
        {
            Draw.StrokeRound(g, rect, 12, Pal.Accent);
            Draw.StrokeRound(g, Rectangle.Inflate(rect, -1, -1), 11, Pal.Accent);
        }
        else
        {
            Draw.StrokeRound(g, rect, 12, Pal.Border);
        }

        var radio = new Rectangle(16, 16, 20, 20);
        using (var pen = new Pen(Selected ? Pal.Accent : Pal.Dim, 1.6f))
            g.DrawEllipse(pen, radio);
        if (Selected)
        {
            using var dotBrush = new SolidBrush(Pal.Accent);
            g.FillEllipse(dotBrush, new Rectangle(radio.X + 6, radio.Y + 6, 9, 9));
        }

        using (var titleFont = new Font("Segoe UI", 11f, FontStyle.Bold))
            TextRenderer.DrawText(g, Title, titleFont, new Rectangle(44, 12, Width - 60, 26),
                Pal.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

        using (var body = new Font("Segoe UI", 8.6f))
        {
            TextRenderer.DrawText(g, Tagline, body, new Rectangle(16, 44, Width - 32, 38),
                Pal.Muted, TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

            int y = 88;
            foreach (var line in Pros)
                DrawBullet(g, body, line, ref y, true);
            foreach (var line in Cons)
                DrawBullet(g, body, line, ref y, false);
        }
    }

    private void DrawBullet(Graphics g, Font font, string text, ref int y, bool positive)
    {
        using (var brush = new SolidBrush(positive ? Pal.Success : Pal.Dim))
            g.FillEllipse(brush, new Rectangle(18, y + 7, 6, 6));

        TextRenderer.DrawText(g, text, font, new Rectangle(32, y, Width - 46, 20),
            positive ? Pal.Body : Pal.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        y += 22;
    }
}

internal sealed class DarkMenuColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Pal.Card;
    public override Color ImageMarginGradientBegin => Pal.Card;
    public override Color ImageMarginGradientMiddle => Pal.Card;
    public override Color ImageMarginGradientEnd => Pal.Card;
    public override Color MenuBorder => Pal.Border;
    public override Color MenuItemBorder => Pal.Card;
    public override Color MenuItemSelected => Pal.Hover;
    public override Color MenuItemSelectedGradientBegin => Pal.Hover;
    public override Color MenuItemSelectedGradientEnd => Pal.Hover;
    public override Color SeparatorDark => Pal.Border;
    public override Color SeparatorLight => Pal.Border;
}
