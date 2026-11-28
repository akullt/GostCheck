using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace GostCheck.App.Forms;

/// <summary>
/// Базовое окно в стиле прототипа: без системной рамки, с фирменной
/// тёмно-синей полосой заголовка (логотип «ПСБ», название, кнопки управления)
/// и тонкой рамкой по периметру. Содержимое размещается в <see cref="Content"/>.
/// </summary>
internal class ChromeForm : Form
{
    private const int WmNclButtonDown = 0x00A1;
    private const int HtCaption = 0x0002;

    private readonly Panel _titleBar;
    private readonly Label _titleLabel;
    private readonly FlowLayoutPanel _titleButtons;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    protected ChromeForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Theme.WindowBackground;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = Theme.Body;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        StartPosition = FormStartPosition.CenterScreen;

        _titleBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Theme.Indigo,
        };
        _titleBar.Paint += OnTitleBarPaint;
        _titleBar.MouseDown += OnTitleBarMouseDown;

        var logo = new Panel
        {
            Location = new Point(12, 8),
            Size = new Size(24, 20),
            BackColor = Theme.Orange,
        };
        var logoText = new Label
        {
            Dock = DockStyle.Fill,
            Text = "ПСБ",
            Font = Theme.Logo,
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            UseCompatibleTextRendering = true,
        };
        logoText.MouseDown += OnTitleBarMouseDown;
        logo.Controls.Add(logoText);

        _titleLabel = new Label
        {
            Location = new Point(44, 0),
            Height = 36,
            AutoSize = false,
            Width = 10,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Theme.Title,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            UseCompatibleTextRendering = true,
        };
        _titleLabel.MouseDown += OnTitleBarMouseDown;

        _titleButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 40,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 5, 4, 0),
        };

        _titleBar.Controls.Add(_titleLabel);
        _titleBar.Controls.Add(_titleButtons);
        _titleBar.Controls.Add(logo);

        Content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.WindowBackground,
            Padding = new Padding(0),
        };

        // Порядок добавления задаёт укладку Dock: Fill добавляется первым,
        // чтобы полоса заголовка получила место раньше него.
        Controls.Add(Content);
        Controls.Add(_titleBar);

        Resize += (_, _) => LayoutTitle();
    }

    /// <summary>Область для размещения содержимого окна.</summary>
    protected Panel Content { get; }

    /// <summary>Текст в полосе заголовка.</summary>
    protected string TitleText
    {
        get => _titleLabel.Text;
        set
        {
            _titleLabel.Text = value;
            // Тот же текст отдаём операционной системе: он нужен панели задач,
            // экранным дикторам и средствам автоматизации (окно без системной
            // рамки иначе выглядит безымянным).
            Text = value;
            LayoutTitle();
        }
    }

    /// <summary>Показывать кнопку «свернуть» (для диалогов не нужна).</summary>
    protected bool ShowMinimizeButton { get; init; }

    /// <summary>Показывать кнопку «развернуть».</summary>
    protected bool ShowMaximizeButton { get; init; }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        LayoutTitle();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        using var pen = new Pen(Theme.IndigoDark);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    /// <summary>Добавляет кнопку управления в полосу заголовка.</summary>
    protected Button AddTitleButton(string glyph, string toolTip)
    {
        var button = new Button
        {
            Text = glyph,
            Size = new Size(32, 26),
            Margin = new Padding(2, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            BackColor = Color.Transparent,
            ForeColor = Theme.TitleButtonFore,
            Font = Theme.Body,
            TabStop = false,
            Cursor = Cursors.Hand,
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(50, 255, 255, 255);
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(80, 255, 255, 255);

        var tip = new ToolTip();
        tip.SetToolTip(button, toolTip);

        _titleButtons.Controls.Add(button);
        return button;
    }

    private void LayoutTitle()
    {
        if (_titleLabel is null || _titleBar is null) return;

        var rightEdge = _titleButtons.Width + 8;
        _titleLabel.Width = Math.Max(10, _titleBar.ClientSize.Width - 44 - rightEdge);
        _titleLabel.Height = _titleBar.Height;
    }

    private void OnTitleBarPaint(object? sender, PaintEventArgs e)
    {
        if (_titleBar.ClientRectangle.Width <= 0 || _titleBar.ClientRectangle.Height <= 0) return;

        using var brush = new LinearGradientBrush(
            _titleBar.ClientRectangle, Theme.IndigoDark, Theme.Indigo, LinearGradientMode.Horizontal);
        e.Graphics.FillRectangle(brush, _titleBar.ClientRectangle);
    }

    private void OnTitleBarMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        ReleaseCapture();
        SendMessage(Handle, WmNclButtonDown, HtCaption, IntPtr.Zero);
    }
}
