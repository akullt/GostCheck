using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace GostCheck.App.Forms;

/// <summary>
/// Базовое окно в стиле прототипа: без системной рамки, с фирменной
/// тёмно-синей полосой заголовка (логотип «ПСБ», название, кнопки управления)
/// и тонкой рамкой по периметру. Содержимое размещается в <see cref="Content"/>.
///
/// Окно поддерживает перемещение за полосу заголовка, изменение размера
/// за края (WM_NCHITTEST), кнопки «Свернуть»/«Развернуть» и DPI-пересчёт.
/// </summary>
internal class ChromeForm : Form
{
    private const int WmNclButtonDown = 0x00A1;
    private const int WmNcHitTest = 0x0084;
    private const int WmDpiChanged = 0x02E0;
    private const int HtClient = 0x0001;
    private const int HtCaption = 0x0002;
    private const int HtLeft = 0x000A;
    private const int HtRight = 0x000B;
    private const int HtTop = 0x000C;
    private const int HtTopLeft = 0x000D;
    private const int HtTopRight = 0x000E;
    private const int HtBottom = 0x000F;
    private const int HtBottomLeft = 0x0010;
    private const int HtBottomRight = 0x0011;
    private const int BorderSlop = 8;
    private const int WsThickFrame = 0x00040000;

    private static readonly Image? LogoImage = LoadLogoImage();

    private readonly Panel _titleBar;
    private readonly Label _titleLabel;
    private readonly Panel _titleButtons;
    private readonly List<Button> _titleButtonList = new();
    private readonly ToolTip _toolTip = new();
    private readonly Button _closeButton;
    private readonly bool _showMinimizeButton;
    private readonly bool _showMaximizeButton;

    private Button? _maximizeButton;
    private Rectangle _normalBounds;
    private bool _isMaximized;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    protected ChromeForm() : this(false, false)
    {
    }

    /// <summary>
    /// Создаёт окно с указанными кнопками управления. Диалоги вызывают
    /// конструктор по умолчанию (только «Закрыть»), главное окно — с
    /// кнопками «Свернуть» и «Развернуть».
    /// </summary>
    protected ChromeForm(bool showMinimizeButton, bool showMaximizeButton)
    {
        _showMinimizeButton = showMinimizeButton;
        _showMaximizeButton = showMaximizeButton;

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
        if (showMaximizeButton)
            _titleBar.DoubleClick += (_, _) => ToggleMaximize();

        // Логотип ПСБ из образца "Ярлык ПСБ.webp" (встроен в сборку).
        var logo = new PictureBox
        {
            Location = new Point(12, 7),
            Size = new Size(22, 22),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
        };
        if (LogoImage != null)
            logo.Image = LogoImage;
        logo.MouseDown += OnTitleBarMouseDown;
        if (showMaximizeButton)
            logo.DoubleClick += (_, _) => ToggleMaximize();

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
        if (showMaximizeButton)
            _titleLabel.DoubleClick += (_, _) => ToggleMaximize();

        // Панель кнопок без FlowLayout: позиции задаются в LayoutTitle, чтобы
        // кнопка «Закрыть» всегда оставалась самой правой, а «Свернуть» —
        // самой левой, независимо от порядка добавления дочерними формами.
        _titleButtons = new Panel
        {
            Dock = DockStyle.Right,
            Width = 100,
            BackColor = Color.Transparent,
        };

        _closeButton = AddTitleButton("✕", "Закрыть");
        _closeButton.Click += (_, _) => Close();

        if (showMaximizeButton)
        {
            _maximizeButton = AddTitleButton("□", "Развернуть");
            _maximizeButton.Click += (_, _) => ToggleMaximize();
        }

        if (showMinimizeButton)
        {
            var minimize = AddTitleButton("—", "Свернуть");
            minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        }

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

    /// <summary>Разрешает изменение размера за края (аналог WS_THICKFRAME).</summary>
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (_showMaximizeButton)
                cp.Style |= WsThickFrame;
            return cp;
        }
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

    /// <summary>Кнопка закрытия (для диалогов можно изменить подсказку).</summary>
    protected Button CloseTitleButton => _closeButton;

    /// <summary>Изменяет подсказку кнопки закрытия.</summary>
    protected void SetCloseButtonToolTip(string text) => _toolTip.SetToolTip(_closeButton, text);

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

        _toolTip.SetToolTip(button, toolTip);

        _titleButtonList.Add(button);
        _titleButtons.Controls.Add(button);
        LayoutTitle();
        return button;
    }

    /// <summary>Вызывается после изменения DPI/переноса на другой монитор.</summary>
    protected virtual void OnDpiChanged()
    {
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WmNcHitTest when !_isMaximized:
            {
                long lp = m.LParam.ToInt64();
                var point = PointToClient(new Point(
                    unchecked((short)lp),
                    unchecked((short)(lp >> 16))));
                int slop = LogicalToDeviceUnits(BorderSlop);
                bool left = point.X < slop;
                bool right = point.X > ClientSize.Width - slop;
                bool top = point.Y < slop;
                bool bottom = point.Y > ClientSize.Height - slop;

                int hit = (left && top) ? HtTopLeft
                    : (right && top) ? HtTopRight
                    : (left && bottom) ? HtBottomLeft
                    : (right && bottom) ? HtBottomRight
                    : left ? HtLeft
                    : right ? HtRight
                    : top ? HtTop
                    : bottom ? HtBottom
                    : HtClient;

                m.Result = new IntPtr(hit);
                return;
            }
            case WmDpiChanged:
                base.WndProc(ref m);
                BeginInvoke(new Action(OnDpiChanged));
                return;
            default:
                base.WndProc(ref m);
                return;
        }
    }

    /// <summary>Разворачивает окно в рабочую область монитора или восстанавливает.</summary>
    private void ToggleMaximize()
    {
        if (_isMaximized)
        {
            Bounds = _normalBounds;
            _isMaximized = false;
            if (_maximizeButton != null)
            {
                _maximizeButton.Text = "□";
                _toolTip.SetToolTip(_maximizeButton, "Развернуть");
            }
            return;
        }

        _normalBounds = Bounds;
        Bounds = Screen.FromHandle(Handle).WorkingArea;
        _isMaximized = true;
        if (_maximizeButton != null)
        {
            _maximizeButton.Text = "❐";
            _toolTip.SetToolTip(_maximizeButton, "Восстановить");
        }
    }

    private static Image? LoadLogoImage()
    {
        using var stream = typeof(ChromeForm).Assembly.GetManifestResourceStream(
            "GostCheck.App.Resources.PsbLogo.png");
        if (stream == null) return null;

        var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;
        return Image.FromStream(copy);
    }

    private void LayoutTitle()
    {
        if (_titleLabel is null || _titleBar is null) return;

        int x = _titleButtons.ClientSize.Width;
        foreach (var button in _titleButtonList)
        {
            x -= button.Width + 2;
            button.Location = new Point(Math.Max(0, x), 4);
        }

        int buttonsWidth = _titleButtonList.Sum(b => b.Width + 2) + 4;
        _titleButtons.Width = buttonsWidth;
        _titleLabel.Width = Math.Max(10, _titleBar.ClientSize.Width - 44 - buttonsWidth - 8);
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
