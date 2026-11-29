using GostCheck.Setup.Actions;

namespace GostCheck.App.Controls;

/// <summary>Кнопка действия с простой пиктограммой и фиксированной высотой.</summary>
internal sealed class ActionButton : Button
{
    private readonly string _displayText;

    public ActionButton(string text, SetupIcon icon, bool primary)
    {
        // Базовый Button сам рисует Text по центру — он «просвечивал» под
        // нашей собственной надписью с иконкой. Отдаём доступное имя через
        // AccessibleName, а текст рисуем только в OnPaint.
        _displayText = text;
        Text = string.Empty;
        AccessibleName = text;
        Icon = icon;
        Primary = primary;
        AutoSize = false;
        Height = 32;
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        Font = Theme.Button;
        TextAlign = ContentAlignment.MiddleLeft;
        FlatAppearance.BorderSize = 0;
        ApplyColors();
    }

    public SetupIcon Icon { get; }

    public bool Primary
    {
        get => _primary;
        set
        {
            if (_primary == value) return;
            _primary = value;
            ApplyColors();
            Invalidate();
        }
    }

    private bool _primary;

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        ApplyColors();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (Enabled)
            BackColor = Primary ? Theme.OrangeHover : Theme.IndigoLight;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        ApplyColors();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Color ink = Enabled ? Color.White : Theme.Blend(Color.White, BackColor, 0.45f);
        using var pen = new Pen(ink, 1.5f);

        int cx = 12;
        int cy = Height / 2;
        switch (Icon)
        {
            case SetupIcon.Browser:
                g.DrawEllipse(pen, cx - 7, cy - 7, 14, 14);
                g.DrawLine(pen, cx - 7, cy, cx + 7, cy);
                g.DrawArc(pen, cx - 4, cy - 7, 8, 14, 270, 180);
                break;
            case SetupIcon.Settings:
                g.DrawEllipse(pen, cx - 5, cy - 5, 10, 10);
                g.DrawLine(pen, cx - 8, cy, cx + 8, cy);
                g.DrawLine(pen, cx, cy - 8, cx, cy + 8);
                break;
            case SetupIcon.Shield:
                g.DrawLine(pen, cx - 6, cy - 7, cx + 6, cy - 7);
                g.DrawLine(pen, cx + 6, cy - 7, cx + 5, cy + 3);
                g.DrawLine(pen, cx + 5, cy + 3, cx, cy + 8);
                g.DrawLine(pen, cx, cy + 8, cx - 5, cy + 3);
                g.DrawLine(pen, cx - 5, cy + 3, cx - 6, cy - 7);
                break;
            case SetupIcon.Driver:
                g.DrawRectangle(pen, cx - 6, cy - 5, 12, 10);
                for (int i = -4; i <= 4; i += 4)
                {
                    g.DrawLine(pen, cx + i, cy - 7, cx + i, cy - 5);
                    g.DrawLine(pen, cx + i, cy + 5, cx + i, cy + 7);
                }
                break;
            case SetupIcon.Plugin:
                g.DrawRectangle(pen, cx - 6, cy - 5, 8, 10);
                g.DrawRectangle(pen, cx + 2, cy - 5, 4, 4);
                g.DrawRectangle(pen, cx + 2, cy + 1, 4, 4);
                break;
            case SetupIcon.Extension:
                g.DrawRectangle(pen, cx - 6, cy - 6, 12, 12);
                g.DrawLine(pen, cx - 3, cy, cx + 3, cy);
                g.DrawLine(pen, cx, cy - 3, cx, cy + 3);
                break;
            case SetupIcon.Certificate:
                g.DrawRectangle(pen, cx - 6, cy - 7, 12, 14);
                g.DrawEllipse(pen, cx - 3, cy - 3, 6, 6);
                g.DrawLine(pen, cx - 4, cy + 6, cx + 4, cy + 6);
                break;
            case SetupIcon.Crl:
                for (int i = 0; i < 3; i++)
                    g.DrawLine(pen, cx - 6, cy - 5 + i * 5, cx + 6, cy - 5 + i * 5);
                break;
        }

        var textRect = new Rectangle(28, 0, Width - 32, Height);
        TextRenderer.DrawText(g, _displayText, Font, textRect,
            Enabled ? Color.White : Theme.Blend(Color.White, BackColor, 0.45f),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    private void ApplyColors()
    {
        if (!Enabled)
        {
            BackColor = Primary
                ? Theme.Blend(Theme.Orange, Theme.ButtonBarBackground, 0.55f)
                : Theme.Blend(Theme.Indigo, Theme.ButtonBarBackground, 0.55f);
            return;
        }
        BackColor = Primary ? Theme.Orange : Theme.Indigo;
    }
}
