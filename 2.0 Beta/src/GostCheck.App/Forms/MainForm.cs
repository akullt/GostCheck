using System.Diagnostics;
using System.Text;
using GostCheck.Diagnostics;
using GostCheck.Setup.Actions;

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
    private readonly SettingsTab _settingsTab;
    private readonly ActionJournal _actionJournal = new();
    private readonly ProxyTab _proxyTab;
    private readonly AboutTab _aboutTab;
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
        TitleText = "GostCheck 2.0 — тест и настройка TLS ГОСТ";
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
        _testingTab.PrintRequested += (_, _) => PrintReport();
        _settingsTab = new SettingsTab(_actionJournal, _proxySettings, () => _testingTab.Results,
            number => _testingTab.RunSingleAsync(number));
        _settingsTab.SwitchToTestingRequested += (_, _) => SelectTab(0);
        _settingsTab.PrintReportRequested += (_, _) => PrintReport();
        _settingsTab.CloseRequested += (_, _) => Close();
        _proxyTab = new ProxyTab(_proxySettings);
        _aboutTab = new AboutTab();

        _pages.Controls.Add(_aboutTab);
        _pages.Controls.Add(_proxyTab);
        _pages.Controls.Add(_settingsTab);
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

        string[] tabs = { "Тестирование", "Настройка", "Настройки прокси", "О программе" };
        // Dock.Left обрабатывается в обратном порядке: добавляем справа налево,
        // чтобы визуально вкладки шли в порядке «Тестирование → Настройка → Прокси → О программе».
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

        // Параметры прокси не сохраняются на диск и очищаются при закрытии окна.
        // Учётные данные администратора программа больше не запрашивает:
        // повышение прав выполняет штатный UAC.
        _proxyTab.Clear();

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
        _settingsTab.Visible = index == 1;
        _proxyTab.Visible = index == 2;
        _aboutTab.Visible = index == 3;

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

    /// <summary>
    /// Формирует .txt-отчёт по результатам последнего прогона, предлагает сохранить
    /// его в «Документах»/на «Рабочем столе» (или в %TEMP%) и открывает в Блокноте.
    /// </summary>
    private void PrintReport()
    {
        if (_testingTab.Results == null) return;

        string content = TxtReportWriter.BuildReport(_testingTab.Checks, _testingTab.Results);
        string journal = _settingsTab.JournalText;
        if (!string.IsNullOrWhiteSpace(journal))
            content += Environment.NewLine + journal;
        string? path = ChooseReportPath();
        if (path == null) return;

        try
        {
            File.WriteAllText(path, content, Encoding.UTF8);
            OpenInNotepad(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось сохранить отчёт: " + ex.Message,
                "Печать отчёта", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private string? ChooseReportPath()
    {
        string fileName = "PSB_TLS_GOST_Report_" + DateTime.Now.ToString("ddMMyyyy_HHmmss") + ".txt";
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string initialDirectory = Directory.Exists(documents)
            ? documents
            : Path.GetTempPath();

        using var dialog = new SaveFileDialog
        {
            Title = "Сохранение отчёта диагностики",
            Filter = "Текстовый файл (*.txt)|*.txt",
            DefaultExt = ".txt",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = fileName,
            InitialDirectory = initialDirectory,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
            return dialog.FileName;

        // Отказ от сохранения отменяет печать: файл не создаётся.
        return null;
    }

    private static void OpenInNotepad(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo("notepad.exe")
            {
                UseShellExecute = true,
                ArgumentList = { path },
            });
        }
        catch (Exception)
        {
            // Отсутствие Блокнота не должно прерывать работу утилиты.
        }
    }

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
