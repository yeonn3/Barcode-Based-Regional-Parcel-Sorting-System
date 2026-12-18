using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace BC_RPS.Controls;

public sealed class RoundedPanel : Panel
{
    private int _cornerRadius = 14;
    private Color _borderColor = ColorTranslator.FromHtml("#E4E7F0");
    private int _borderThickness = 1;

    public RoundedPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        Padding = new Padding(16);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set
        {
            _cornerRadius = Math.Max(0, value);
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor
    {
        get => _borderColor;
        set
        {
            _borderColor = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int BorderThickness
    {
        get => _borderThickness;
        set
        {
            _borderThickness = Math.Max(0, value);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = CreateRoundedRectangle(rect, _cornerRadius);

        // Clear outer corners using parent's background color
        var parentColor = Parent?.BackColor ?? ColorTranslator.FromHtml("#F5F6FA");
        using (var clearBrush = new SolidBrush(parentColor))
        {
            e.Graphics.FillRectangle(clearBrush, ClientRectangle);
        }

        using (var fillBrush = new SolidBrush(BackColor))
        {
            e.Graphics.FillPath(fillBrush, path);
        }

        if (_borderThickness > 0)
        {
            using var pen = new Pen(_borderColor, _borderThickness);
            e.Graphics.DrawPath(pen, path);
        }
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        Invalidate();
    }

    private static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}
