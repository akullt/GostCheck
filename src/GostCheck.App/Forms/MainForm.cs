using System.Diagnostics;
using GostCheck.Diagnostics;

namespace GostCheck.App.Forms;

/// <summary>
/// Главное окно утилиты: полоса вкладок, область содержимого и постоянный
/// футер с рекомендацией и четырьмя ссылками. Размер рассчитывается как
/// ~25% рабочей области активного монитора, окно центрируется на нём.
/// Прокруток внутри окна нет.
/// </summary>
internal sealed class MainForm : ChromeForm
{
    private const float Aspect = 880f / 580f;

    private readonly Panel _tabBar;
    private readonly Panel _activeTabMarker;
    private readonly Panel _pages;
    private readonly TestingTab _testingTab;
    private readonly Panel _proxyPage;
    private readonly Panel _aboutPage;
    private readonly List<Button> _tabButtons = new();

    /// <summary>Параметры прокси живут только в памяти процесса.</summary>
    private readonly ProxySettings _proxySettings = new();

    private int _activeTab;

    private static readonly (string Text, string Url)[] FooterLinks =
    {
        ("Вход в ДБО PSB Corporate", "https://corporate.psbank.ru/login/sign-in"),
        ("Правила PSB Corporate", "https://corporate.psbank.ru/login/documentation?categoryId=3&subcategoryId=3"),
        ("Инструкции по настройке", "https://corporate.psbank.ru/login/documentation?categoryId=2&subcategoryId=27"),
        ("Рутокен (проверка и адаптер)", "https://ra.rutoken.ru/devices"),
    };

    public MainForm() : base(showMinimizeButton: true, showMaximizeButton: true)
    {
        TitleText = "Тест шифрованного канала TLS ГОСТ";
        MinimumSize = new Size(760, 530);
        StartPosition = FormStartPosition.Manual;

        _pages = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.WindowBackground,
            AutoScroll = false,
            Padding = new Padding(12),
        };

        _testingTab = new TestingTab(_proxySettings);
        _testingTab.CloseRequested += (_, _) => Close();
        _proxyPage = CreatePage("Настройки прокси — содержимое добавляется на следующем шаге");
        _aboutPage = CreatePage("О программе — содержимое добавляется на следующем шаге");

        _pages.Controls.Add(_aboutPage);
        _pages.Controls.Add(_proxyPage);
        _pages.Controls.Add(_testingTab);

        _tabBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = Theme.CardBackground,
            AutoScroll = false,
        };

        // Маркер активной вкладки добавляется первым — он будет нарисован
        // поверх кнопок (в WinForms первый элемент коллекции находится выше в Z-порядке).
        _activeTabMarker = new Panel
        {
            Height = 3,
            BackColor = Theme.Orange,
            Location = new Point(0, 39),
            Width = 0,
        };
        _tabBar.Controls.Add(_activeTabMarker);

        string[] tabs = { "Тестирование", "Настройки прокси", "О программе" };
        // Dock.Left обрабатывается в обратном порядке: добавляем справа налево,
        // чтобы визуально вкладки шли в порядке «Тестирование → Прокси → О программе».
        for (int i = tabs.Length - 1; i >= 0; i--)
        {
            int index = i;
            var button = new Button
            {
                Text = tabs[i],
                Dock = DockStyle.Left,
                Width = TextRenderer.MeasureText(tabs[i], Theme.Tab).Width + 34,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Font = Theme.Tab,
                Cursor = Cursors.Hand,
                TabStop = false,
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => SelectTab(index);
            _tabButtons.Insert(0, button);
            _tabBar.Controls.Add(button);
        }

        var footer = BuildFooter();

        // Порядок добавления: Fill → Bottom → Top (Dock обрабатывается
        // в обратном порядке, поэтому Fill получает оставшееся место).
        Content.Controls.Add(_pages);
        Content.Controls.Add(footer);
        Content.Controls.Add(_tabBar);

        Resize += (_, _) => PositionTabMarker();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ApplyScreenSizing();
        SelectTab(0);
    }

    protected override void OnDpiChanged()
    {
        base.OnDpiChanged();
        ApplyScreenSizing();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _testingTab.Cancel();
        base.OnFormClosing(e);
    }

    /// <summary>
    /// Размер окна ≈25% рабочей области монитора с сохранением пропорций
    /// прототипа (880×580) и ограничениями по минимальному/максимальному размеру.
    /// </summary>
    private void ApplyScreenSizing()
    {
        var screen = Screen.FromHandle(Handle);
        var area = screen.WorkingArea;

        int maxWidth = Math.Max(400, (int)(area.Width * 0.96));
        int maxHeight = Math.Max(300, (int)(area.Height * 0.88));
        int minWidth = Math.Min(760, maxWidth);
        int minHeight = Math.Min(530, maxHeight);

        int width = (int)Math.Round(Math.Sqrt(0.25d * area.Width * area.Height * Aspect));
        int height = (int)Math.Round(width / Aspect);
        width = Math.Clamp(width, minWidth, maxWidth);
        height = Math.Clamp(height, minHeight, maxHeight);

        MinimumSize = new Size(minWidth, minHeight);
        Bounds = new Rectangle(
            area.Left + (area.Width - width) / 2,
            area.Top + (area.Height - height) / 2,
            width,
            height);
    }

    private void SelectTab(int index)
    {
        _activeTab = index;

        _testingTab.Visible = index == 0;
        _proxyPage.Visible = index == 1;
        _aboutPage.Visible = index == 2;

        for (int i = 0; i < _tabButtons.Count; i++)
        {
            bool active = i == index;
            var button = _tabButtons[i];
            button.BackColor = active ? Theme.CardBackground : Theme.WindowBackground;
            button.ForeColor = active ? Theme.Indigo : Theme.TextMuted;
        }

        PositionTabMarker();
    }

    private void PositionTabMarker()
    {
        if (_activeTab < 0 || _activeTab >= _tabButtons.Count) return;
        var button = _tabButtons[_activeTab];
        _activeTabMarker.SetBounds(button.Left, _tabBar.ClientSize.Height - _activeTabMarker.Height,
            button.Width, _activeTabMarker.Height);
    }

    private static Panel CreatePage(string hint) => new()
    {
        Dock = DockStyle.Fill,
        BackColor = Theme.CardBackground,
        AutoScroll = false,
        Controls =
        {
            new Label
            {
                Dock = DockStyle.Fill,
                Text = hint,
                Font = Theme.Body,
                ForeColor = Theme.TextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
            }
        },
    };

    private static Panel BuildFooter()
    {
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 78,
            BackColor = Theme.FooterBackground,
            Padding = new Padding(14, 6, 14, 6),
            AutoScroll = false,
        };

        var links = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoScroll = false,
            BackColor = Color.Transparent,
        };

        foreach (var (text, url) in FooterLinks)
        {
            var link = new LinkLabel
            {
                Text = text,
                AutoSize = true,
                Font = Theme.Small,
                LinkColor = Theme.Indigo,
                VisitedLinkColor = Theme.TextMuted,
                ActiveLinkColor = Theme.Orange,
                Margin = new Padding(0, 0, 18, 0),
            };
            link.LinkClicked += (_, _) => OpenUrl(url);
            links.Controls.Add(link);
        }

        var recommendation = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Для настройки рабочего места и устранения несоответствий ознакомьтесь с документацией и правилами по ссылкам:",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            UseCompatibleTextRendering = true,
        };

        // Сначала Fill, затем Top — recommendation получит место сверху.
        footer.Controls.Add(links);
        footer.Controls.Add(recommendation);
        return footer;
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Пользователь работает автономно: отсутствие браузера не должно
            // прерывать диагностику.
        }
    }
}
