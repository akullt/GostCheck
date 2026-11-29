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
    private readonly ProxySettings _proxy;
    private readonly List<UiButton> _buttons = new();
    private readonly Label _status;
    private readonly Label _lastResult;
    private readonly CheckBox _useAdmin;
    private readonly TextBox _adminLogin;
    private readonly TextBox _adminPassword;
    private bool _busy;

    public SettingsTab(ActionJournal journal, ProxySettings proxy)
    {
        _journal = journal;
        _proxy = proxy;
        Dock = DockStyle.Fill;
        BackColor = Theme.CardBackground;
        AutoScroll = false;

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 6, 12, 4),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        for (int i = 0; i < 4; i++)
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        for (int i = 0; i < SetupActionCatalog.Definitions.Count; i++)
        {
            var definition = SetupActionCatalog.Definitions[i];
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

        _useAdmin = new CheckBox
        {
            Text = "Права администратора для установки",
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = true,
        };
        _adminLogin = new TextBox { Font = Theme.Small, Width = 150 };
        var loginTip = new ToolTip();
        loginTip.SetToolTip(_adminLogin, "Логин администратора (например: .\\Administrator)");
        _adminPassword = new TextBox
        {
            Font = Theme.Small,
            Width = 150,
            PasswordChar = '•',
            UseSystemPasswordChar = false,
        };

        var adminGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 2, 12, 2),
        };
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23f));
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        adminGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));
        adminGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        adminGrid.Controls.Add(_useAdmin, 0, 0);
        adminGrid.Controls.Add(_adminLogin, 1, 0);
        adminGrid.Controls.Add(new Label
        {
            Text = "Пароль",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            TextAlign = ContentAlignment.MiddleRight,
            AutoSize = false,
            Dock = DockStyle.Fill,
        }, 2, 0);
        adminGrid.Controls.Add(_adminPassword, 3, 0);

        var adminPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = Theme.HighlightBackground,
        };
        adminPanel.Controls.Add(adminGrid);

        var resultPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 68,
            BackColor = Theme.ButtonBarBackground,
            Padding = new Padding(12, 6, 12, 4),
        };
        _status = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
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
        Controls.Add(adminPanel);
    }

    /// <summary>Возникает после успешной настройки; аргумент — номер проверки для повтора.</summary>
    public event EventHandler<int>? RerunRequested;

    /// <summary>Обнуляет введённые учётные данные администратора.</summary>
    public void ClearSecrets()
    {
        SecretCleaner.Zero(_adminLogin.Text);
        SecretCleaner.Zero(_adminPassword.Text);
        _useAdmin.Checked = false;
        _adminLogin.Clear();
        _adminPassword.Clear();
    }

    private async Task RunActionAsync(string id)
    {
        if (_busy) return;
        var definition = SetupActionCatalog.Definitions.FirstOrDefault(d => d.Id == id);
        if (definition == null) return;

        _busy = true;
        SetButtonsEnabled(false);

        AdminCredential? credential = null;
        if (_useAdmin.Checked && !string.IsNullOrWhiteSpace(_adminLogin.Text)
            && !string.IsNullOrEmpty(_adminPassword.Text))
            credential = new AdminCredential(".", _adminLogin.Text.Trim(), _adminPassword.Text);

        var progress = new Progress<string>(step => _status.Text = step);
        ActionResult result;
        try
        {
            var action = SetupActionCatalog.Create(definition, _journal, _proxy, credential);
            result = await action.ExecuteAsync(progress, CancellationToken.None).ConfigureAwait(true);
            if (result.Success)
                RerunRequested?.Invoke(this, action.RelatedCheckNumber);
        }
        finally
        {
            credential?.Dispose();
            _busy = false;
            SetButtonsEnabled(true);
        }

        _status.Text = result.Success ? "Готово" : "Ошибка";
        _lastResult.Text = result.Message;
    }

    private void SetButtonsEnabled(bool enabled)
    {
        foreach (var button in _buttons)
            button.Enabled = enabled;
    }

    public string JournalText => _journal.BuildText();
}
