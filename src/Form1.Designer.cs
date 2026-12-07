namespace control_center;

partial class Form1
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        if (disposing)
        {
            _iconIdle?.Dispose();
            _iconActive?.Dispose();
            _sideTip?.Dispose();
        }
        base.Dispose(disposing);
    }
}
