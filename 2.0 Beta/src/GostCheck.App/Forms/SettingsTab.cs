using GostCheck.App.Controls;
using GostCheck.Diagnostics;
using GostCheck.Setup.Actions;

namespace GostCheck.App.Forms;

/// <summary>
/// Вкладка «Настройка» версии 2.0: 8 действий по устранению несоответствий.
/// Кнопки сгруппированы, имеют фиксированную высоту и пиктограммы; оранжевым
/// выделяется действие, соответствующее первой красной проверке.
/// </summary>
internal sealed class SettingsTab : UserControl
{
    private readonly ActionJournal _journal;
    private readonly ProxySettings _proxy;
    private readonly Func<IReadOnlyList<CheckResult>?> _resultsProvider;
    private readonly List<ActionButton> _buttons = new();
    private readonly Label _status;
    private readonly Label _result;
    private readonly ToolTip _resultTip = new();
    private Font? _fittedResultFont;
    private bool _isFittingResult;
    private readonly ProgressBar _progress;
    private readonly Button _cancel;
    private readonly Button _openReport;
    private readonly Label _journalLabel;
    private readonly CheckBox _useAdmin;
    private readonly Label _loginLabel;
    private readonly Label _passwordLabel;
    private readonly TextBox _adminLogin;
    private readonly TextBox _adminPassword;
    private CancellationTokenSource? _cts;
    private bool _busy;

    public SettingsTab(ActionJournal journal, ProxySettings proxy,
        Func<IReadOnlyList<CheckResult>?> resultsProvider)
    {
        _journal = journal;
        _proxy = proxy;
        _resultsProvider = resultsProvider;
        Dock = DockStyle.Fill;
        BackColor = Theme.CardBackground;
        AutoScroll = false;

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 4, 12, 2),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        int[] heights = { 18, 36, 18, 36, 36, 18, 36 };
        foreach (int h in heights)
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, h));

        AddGroupHeader(grid, 0, "Браузер");
        AddGroupHeader(grid, 2, "Криптография и токен");
        AddGroupHeader(grid, 5, "Сертификаты и сеть");

        var rows = new[] { 1, 1, 3, 3, 4, 4, 6, 6 };
        for (int i = 0; i < SetupActionCatalog.Definitions.Count; i++)
        {
            var definition = SetupActionCatalog.Definitions[i];
            var button = new ActionButton(definition.ShortName, definition.Icon, primary: false)
            {
                Dock = DockStyle.Top,
            };
            var tip = new ToolTip();
            tip.SetToolTip(button, definition.ToolTip);
            button.Click += (_, _) => _ = RunActionAsync(definition);
            _buttons.Add(button);
            button.Tag = definition;

            var cell = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(4, 3, 4, 3),
                BackColor = Color.Transparent,
            };
            cell.Controls.Add(button);
            grid.Controls.Add(cell, i % 2, rows[i]);
        }

        _useAdmin = new CheckBox
        {
            Text = "Права администратора для установки",
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = true,
        };
        _loginLabel = NewLabel("Логин");
        _passwordLabel = NewLabel("Пароль");
        _adminLogin = new TextBox { Font = Theme.Small };
        _adminPassword = new TextBox { Font = Theme.Small, PasswordChar = '•', UseSystemPasswordChar = false };
        var loginTip = new ToolTip();
        loginTip.SetToolTip(_adminLogin, "Например: .\\Administrator");

        var adminGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 2, 12, 2),
        };
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46));
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24f));
        adminGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        adminGrid.Controls.Add(_useAdmin, 0, 0);
        adminGrid.Controls.Add(_loginLabel, 1, 0);
        adminGrid.Controls.Add(_adminLogin, 2, 0);
        adminGrid.Controls.Add(_passwordLabel, 3, 0);
        adminGrid.Controls.Add(_adminPassword, 4, 0);

        var adminPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = Theme.HighlightBackground,
        };
        adminPanel.Controls.Add(adminGrid);

        _status = new Label
        {
            Text = "Выберите действие. После успеха связанная проверка повторится автоматически.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
        };
        _result = new Label
        {
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
            UseCompatibleTextRendering = true,
        };
        _progress = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Height = 8,
            Visible = false,
        };
        _journalLabel = new Label
        {
            Text = "Журнал: 0 действий",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        _cancel = new UiButton(ButtonKind.Outline, "Отмена");
        _cancel.Dock = DockStyle.Fill;
        _cancel.Enabled = false;
        _openReport = new UiButton(ButtonKind.Secondary, "Открыть отчёт");
        _openReport.Dock = DockStyle.Fill;
        _openReport.Click += (_, _) => PrintReportRequested?.Invoke(this, EventArgs.Empty);

        // Явные колонки вместо Dock.Right — кнопки не обрезаются при любом размере окна.
        var actionRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        actionRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        actionRow.Controls.Add(_journalLabel, 0, 0);
        actionRow.Controls.Add(WrapCell(_cancel), 1, 0);
        actionRow.Controls.Add(WrapCell(_openReport), 2, 0);

        var resultGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 130,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.ButtonBarBackground,
            Padding = new Padding(12, 4, 12, 4),
        };
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 8));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        resultGrid.Controls.Add(_status, 0, 0);
        resultGrid.Controls.Add(_result, 0, 1);
        resultGrid.Controls.Add(_progress, 0, 2);
        resultGrid.Controls.Add(actionRow, 0, 3);
        _result.SizeChanged += (_, _) => FitResultText(_result.Text);

        Controls.Add(grid);
        Controls.Add(resultGrid);
        Controls.Add(adminPanel);

        _useAdmin.CheckedChanged += (_, _) => UpdateAdminFields();
        _cts = new CancellationTokenSource();
        _cancel.Click += (_, _) => { if (_busy) _cts?.Cancel(); };
        UpdateAdminFields();
        RefreshAccents();
    }

    public string JournalText => _journal.BuildText();

    public event EventHandler? SwitchToTestingRequested;
    public event EventHandler? PrintReportRequested;

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) RefreshAccents();
    }

    private static Panel WrapCell(Control control) => new()
    {
        Dock = DockStyle.Fill,
        Padding = new Padding(3, 2, 3, 2),
        BackColor = Color.Transparent,
        Controls = { control },
    };

    private static Label NewLabel(string text) => new()
    {
        Text = text,
        Font = Theme.Small,
        ForeColor = Theme.TextMuted,
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleRight,
    };

    private static void AddGroupHeader(TableLayoutPanel grid, int row, string text)
    {
        var label = new Label
        {
            Text = text,
            Font = Theme.SmallBold,
            ForeColor = Theme.Indigo,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
        };
        grid.Controls.Add(label, 0, row);
        grid.SetColumnSpan(label, 2);
    }

    /// <summary>Подсвечивает первое действие, соответствующее красной проверке.</summary>
    private void RefreshAccents()
    {
        int firstFailed = -1;
        var results = _resultsProvider();
        if (results != null)
        {
            for (int i = 0; i < results.Count; i++)
            {
                // Чек 7 (нет физического ключа) и чек 12 не устраняются кнопками
                // вкладки — не рекомендуем их как следующее действие.
                if (results[i].Status == CheckStatus.Fail && i + 1 != 7 && i + 1 != 12)
                {
                    firstFailed = i + 1; // номера проверок 1..14
                    break;
                }
            }
        }

        foreach (var button in _buttons)
        {
            var definition = (ActionDefinition)button.Tag!;
            // Если все устранимые проверки зелёные — никакая кнопка не подсвечивается.
            button.Primary = !definition.ExcludeFromRecommendation
                && firstFailed >= 0
                && definition.RelatedCheckNumber == firstFailed;
        }
    }

    public void ClearSecrets()
    {
        SecretCleaner.Zero(_adminLogin.Text);
        SecretCleaner.Zero(_adminPassword.Text);
        _useAdmin.Checked = false;
        _adminLogin.Clear();
        _adminPassword.Clear();
        UpdateAdminFields();
    }

    private void UpdateAdminFields()
    {
        bool active = _useAdmin.Checked;
        _loginLabel.Visible = active;
        _passwordLabel.Visible = active;
        _adminLogin.Visible = active;
        _adminPassword.Visible = active;
        _adminLogin.Enabled = active && !_busy;
        _adminPassword.Enabled = active && !_busy;
    }

    private async Task RunActionAsync(ActionDefinition definition)
    {
        if (_busy) return;

        if (definition.RequiresConfirmation)
        {
            var answer = MessageBox.Show(this,
                $"Выполнить действие «{definition.Name}»?\n\n{definition.ToolTip}",
                "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        _busy = true;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        SetButtonsEnabled(false);
        _useAdmin.Enabled = false;
        UpdateAdminFields();
        _progress.Visible = true;
        _cancel.Enabled = true;
        _status.Text = "Выполняется: " + definition.Name;
        SetResult(string.Empty);

        AdminCredential? credential = null;
        if (_useAdmin.Checked && !string.IsNullOrWhiteSpace(_adminLogin.Text)
            && !string.IsNullOrEmpty(_adminPassword.Text))
            credential = new AdminCredential(".", _adminLogin.Text.Trim(), _adminPassword.Text);

        var progress = new Progress<string>(step => _status.Text = step);
        ActionResult result;
        try
        {
            var action = SetupActionCatalog.Create(definition, _journal, _proxy, credential);
            result = await action.ExecuteAsync(progress, _cts.Token).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            result = ActionResult.Fail("Ошибка: " + ex.Message);
        }
        finally
        {
            credential?.Dispose();
            _busy = false;
            _progress.Visible = false;
            _cancel.Enabled = false;
            _useAdmin.Enabled = true;
            SetButtonsEnabled(true);
            UpdateAdminFields();
        }

        _status.Text = result.Success
            ? "Готово. Связанные проверки обновлены."
            : "Ошибка выполнения действия";
        SetResult(result.Message);
        _journalLabel.Text = "Журнал: " + _journal.Entries.Count + " действий";
        if (result.Success)
        {
            RefreshAccents();
            SwitchToTestingRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetResult(string text)
    {
        _resultTip.SetToolTip(_result, text);
        _result.Text = text;
        FitResultText(text);
    }

    /// <summary>
    /// Подгоняет размер шрифта под доступную область, чтобы сообщение выводилось
    /// целиком без прокрутки и без обрезания.
    /// </summary>
    private void FitResultText(string text)
    {
        if (_isFittingResult) return;
        _isFittingResult = true;
        try
        {
            if (string.IsNullOrEmpty(text))
            {
                ReplaceResultFont(Theme.Small);
                return;
            }

            Size bounds = _result.ClientSize;
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return; // оставляем текущий шрифт — он ещё не освобождён

            Font? fitted = null;
            for (float size = Theme.Small.SizeInPoints; size >= 6.5f; size -= 0.5f)
            {
                var font = new Font(Theme.Small.FontFamily, size);
                Size needed = TextRenderer.MeasureText(text, font, bounds,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                if (needed.Height <= bounds.Height)
                {
                    fitted = font;
                    break;
                }
                font.Dispose();
            }

            // Крайний случай: минимальный шрифт, полный текст — в подсказке.
            fitted ??= new Font(Theme.Small.FontFamily, 6.5f);
            ReplaceResultFont(fitted);
        }
        finally
        {
            _isFittingResult = false;
        }
    }

    /// <summary>Назначает новый шрифт до освобождения предыдущего.</summary>
    private void ReplaceResultFont(Font font)
    {
        Font? previous = _fittedResultFont;
        _fittedResultFont = font == Theme.Small ? null : font;
        _result.Font = font;
        if (previous != null && !ReferenceEquals(previous, font))
            previous.Dispose();
    }

    private void SetButtonsEnabled(bool enabled)
    {
        foreach (var button in _buttons)
            button.Enabled = enabled;
    }
}
