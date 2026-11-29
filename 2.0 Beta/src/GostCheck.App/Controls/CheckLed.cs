namespace GostCheck.App.Controls;

/// <summary>Состояние индикатора проверки.</summary>
internal enum LedState
{
    /// <summary>Проверка ещё не выполнялась.</summary>
    Gray,

    /// <summary>Проверка выполняется (мигающий жёлтый).</summary>
    Running,

    /// <summary>Проверка пройдена.</summary>
    Green,

    /// <summary>Проверка не пройдена.</summary>
    Red,
}

/// <summary>
/// Диод с подписью проверки. Мигание включено только в состоянии
/// <see cref="LedState.Running"/> (во время тестирования).
/// </summary>
internal sealed class CheckLed : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 450 };
    private LedState _state = LedState.Gray;
    private bool _blinkOn = true;

    public CheckLed(string label)
    {
        Text = label;
        Dock = DockStyle.Fill;
        BackColor = Theme.CardBackground;
        ForeColor = Theme.TextMain;
        Font = Theme.Body;
        Margin = new Padding(4, 2, 4, 2);
        AutoSize = false;

        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        _timer.Tick += (_, _) =>
        {
            _blinkOn = !_blinkOn;
            Invalidate();
        };
    }

    public LedState State
    {
        get => _state;
        set
        {
            if (_state == value) return;
            _state = value;
            _blinkOn = true;
            _timer.Enabled = value == LedState.Running;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Theme.CardBackground);

        int size = LogicalToDeviceUnits(12);
        var led = new Rectangle(LogicalToDeviceUnits(2), (Height - size) / 2, size, size);

        Color color = _state switch
        {
            LedState.Green => Theme.LedGreen,
            LedState.Red => Theme.LedRed,
            LedState.Running => _blinkOn ? Theme.LedYellow : Theme.LedYellowPale,
            _ => Theme.LedGray,
        };

        using (var brush = new SolidBrush(color))
            g.FillEllipse(brush, led);
        using (var pen = new Pen(Theme.Border))
            g.DrawEllipse(pen, led);

        int indent = led.Right + LogicalToDeviceUnits(8);
        var textRect = new Rectangle(indent, 0, Math.Max(1, Width - indent - 2), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.WordBreak);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _timer.Dispose();
        base.Dispose(disposing);
    }
}
