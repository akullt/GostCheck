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
    private readonly ProgressBar _progress;
    private readonly Button _cancel;
    private readonly Button _openReport;
    private readonly UiButton _close;
    private readonly Label _journalLabel;
    private readonly Func<int, Task<CheckResult?>>? _rerunCheck;
    private CancellationTokenSource? _cts;
    private bool _busy;

    public SettingsTab(ActionJournal journal, ProxySettings proxy,
        Func<IReadOnlyList<CheckResult>?> resultsProvider,
        Func<int, Task<CheckResult?>>? rerunCheck = null)
    {
        _journal = journal;
        _proxy = proxy;
        _resultsProvider = resultsProvider;
        _rerunCheck = rerunCheck;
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

        var adminNote = new Label
        {
            Text = "Для установки КриптоПро CSP и драйверов Рутокен Windows запросит повышение прав (UAC). " +
                   "Пароль администратора программе не передаётся.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0),
        };
        var adminPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 30,
            BackColor = Theme.HighlightBackground,
        };
        adminPanel.Controls.Add(adminNote);

        _status = new Label
        {
            Text = "Выберите действие. После успеха связанная проверка запустится повторно.",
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
        _close = new UiButton(ButtonKind.Outline, "Закрыть");
        _close.Dock = DockStyle.Fill;
        _close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);

        // Явные колонки вместо Dock.Right — кнопки не обрезаются при любом размере окна.
        var actionRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        actionRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        actionRow.Controls.Add(_journalLabel, 0, 0);
        actionRow.Controls.Add(WrapCell(_cancel), 1, 0);
        actionRow.Controls.Add(WrapCell(_openReport), 2, 0);
        actionRow.Controls.Add(WrapCell(_close), 3, 0);

        var resultGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 130,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.ButtonBarBackground,
            Padding = new Padding(12, 4, 12, 4),
        };
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 14));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 4));
        resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        resultGrid.Controls.Add(_status, 0, 0);
        resultGrid.Controls.Add(_result, 0, 1);
        resultGrid.Controls.Add(_progress, 0, 2);
        resultGrid.Controls.Add(actionRow, 0, 3);

        Controls.Add(grid);
        Controls.Add(resultGrid);
        Controls.Add(adminPanel);

        _cts = new CancellationTokenSource();
        _cancel.Click += (_, _) => { if (_busy) _cts?.Cancel(); };
        RefreshAccents();
    }

    public string JournalText => _journal.BuildText();

    public event EventHandler? SwitchToTestingRequested;
    public event EventHandler? PrintReportRequested;
    public event EventHandler? CloseRequested;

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
        _progress.Visible = true;
        _cancel.Enabled = true;
        _status.Text = "Выполняется: " + definition.Name;
        SetResult(string.Empty);

        var progress = new Progress<string>(step => _status.Text = step);
        ActionResult result;
        try
        {
            var action = SetupActionCatalog.Create(definition, _journal, _proxy);
            result = await action.ExecuteAsync(progress, _cts.Token).ConfigureAwait(true);

            if (result.Success)
            {
                RefreshAccents();
                SwitchToTestingRequested?.Invoke(this, EventArgs.Empty);

                // Честно перезапускаем именно связанную проверку, а не только меняем текст.
                // Кнопки остаются заблокированными до завершения повторного прогона.
                if (_rerunCheck != null && definition.RelatedCheckNumber > 0)
                {
                    _status.Text = "Готово. Повторная проверка №" +
                        definition.RelatedCheckNumber.ToString("00") + "…";
                    try
                    {
                        CheckResult? rerun = await _rerunCheck(definition.RelatedCheckNumber);
                        _status.Text = rerun == null
                            ? "Готово. Запустите связанную проверку повторно на вкладке «Тестирование»."
                            : "Готово. Проверка №" + definition.RelatedCheckNumber.ToString("00") +
                              ": " + StatusText(rerun.Status) + ".";
                    }
                    catch (Exception ex)
                    {
                        _status.Text = "Действие выполнено, но повторная проверка не удалась: " +
                            ex.Message + ". Запустите проверку вручную на вкладке «Тестирование».";
                    }
                }
                else
                {
                    _status.Text = "Готово. Запустите связанную проверку повторно на вкладке «Тестирование».";
                }
            }
        }
        catch (Exception ex)
        {
            result = ActionResult.Fail(FormatActionError(ex));
        }
        finally
        {
            _busy = false;
            _progress.Visible = false;
            _cancel.Enabled = false;
            SetButtonsEnabled(true);
        }

        SetResult(result.Message);
        _journalLabel.Text = "Журнал: " + _journal.Entries.Count + " действий";
        if (!result.Success)
            _status.Text = "Ошибка выполнения действия";
    }

    /// <summary>
    /// Понятное описание сбоя: что случилось, что проверить и где смотреть
    /// подробности. Голый ex.Message без подсказки бесполезен пользователю.
    /// </summary>
    private static string FormatActionError(Exception ex)
    {
        string code = ex.HResult != 0 ? $" (код 0x{ex.HResult:X8})" : string.Empty;
        return "Ошибка: " + ex.Message + code + Environment.NewLine +
               "Что сделать: проверьте подключение к интернету и настройки прокси, " +
               "затем повторите действие. Подробности — в журнале: нажмите «Открыть отчёт».";
    }

    private static string StatusText(CheckStatus status) => status switch
    {
        CheckStatus.Success => "успешно",
        CheckStatus.Fail => "ошибка",
        CheckStatus.Skipped => "пропущена",
        _ => "выполняется",
    };

    private void SetResult(string text)
    {
        _resultTip.SetToolTip(_result, text);
        _result.Text = text;
    }

    private void SetButtonsEnabled(bool enabled)
    {
        foreach (var button in _buttons)
            button.Enabled = enabled;
    }
}
