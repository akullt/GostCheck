using GostCheck.App.Controls;
using GostCheck.Diagnostics;
using GostCheck.Setup.Actions;

namespace GostCheck.App.Forms;

/// <summary>
/// Вкладка «Настройка» версии 2.0: семь действий по устранению несоответствий,
/// найденных тестированием. Все кнопки доступны; после успешного действия
/// вызывается повторная проверка связанного параметра.
/// </summary>
internal sealed class SettingsTab : UserControl
{
    private readonly ActionJournal _journal;
    private readonly Dictionary<string, ISetupAction> _actions = new();
    private readonly List<UiButton> _buttons = new();
    private readonly Label _status;
    private readonly Label _lastResult;
    private bool _busy;

    public SettingsTab(ActionJournal journal, ProxySettings proxy)
    {
        _journal = journal;
        Dock = DockStyle.Fill;
        BackColor = Theme.CardBackground;
        AutoScroll = false;

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 10, 12, 4),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        for (int i = 0; i < 4; i++)
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        for (int i = 0; i < SetupActionCatalog.Definitions.Count; i++)
        {
            var definition = SetupActionCatalog.Definitions[i];
            var action = SetupActionCatalog.Create(definition, _journal, proxy);
            _actions[definition.Id] = action;

            var button = new UiButton(i == 0 ? ButtonKind.Primary : ButtonKind.Secondary, definition.Name)
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(4),
            };
            var tip = new ToolTip();
            tip.SetToolTip(button, definition.ToolTip);
            button.Click += (_, _) => _ = RunActionAsync(definition.Id);
            _buttons.Add(button);
            grid.Controls.Add(button, i % 2, i / 2);
        }

        var resultPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 76,
            BackColor = Theme.ButtonBarBackground,
            Padding = new Padding(12, 8, 12, 6),
        };
        _status = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Выберите действие. После завершения связанная проверка будет повторена автоматически.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
        };
        _lastResult = new Label
        {
            Dock = DockStyle.Fill,
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = false,
            UseCompatibleTextRendering = true,
        };
        resultPanel.Controls.Add(_lastResult);
        resultPanel.Controls.Add(_status);

        Controls.Add(grid);
        Controls.Add(resultPanel);
    }

    /// <summary>Возникает после успешной настройки; аргумент — номер проверки для повтора.</summary>
    public event EventHandler<int>? RerunRequested;

    private async Task RunActionAsync(string id)
    {
        if (_busy || !_actions.TryGetValue(id, out var action)) return;
        _busy = true;
        SetButtonsEnabled(false);

        var progress = new Progress<string>(step => _status.Text = step);
        ActionResult result;
        try
        {
            result = await action.ExecuteAsync(progress, CancellationToken.None).ConfigureAwait(true);
        }
        finally
        {
            _busy = false;
            SetButtonsEnabled(true);
        }

        _status.Text = result.Success ? "Готово" : "Ошибка";
        _lastResult.Text = result.Message;
        if (result.Success)
            RerunRequested?.Invoke(this, action.RelatedCheckNumber);
    }

    private void SetButtonsEnabled(bool enabled)
    {
        foreach (var button in _buttons)
            button.Enabled = enabled;
    }

    public string JournalText => _journal.BuildText();
}
