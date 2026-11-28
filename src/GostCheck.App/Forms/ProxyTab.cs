using GostCheck.Diagnostics;

namespace GostCheck.App.Forms;

/// <summary>
/// Вкладка «Настройки прокси». Все значения хранятся только в переданном
/// объекте <see cref="ProxySettings"/> в памяти процесса и очищаются при
/// закрытии приложения.
/// </summary>
internal sealed class ProxyTab : UserControl
{
    private readonly ProxySettings _settings;
    private readonly CheckBox _enabled;
    private readonly TextBox _host;
    private readonly TextBox _port;
    private readonly TextBox _user;
    private readonly TextBox _password;

    public ProxyTab(ProxySettings settings)
    {
        _settings = settings;
        Dock = DockStyle.Fill;
        BackColor = Theme.CardBackground;
        AutoScroll = false;

        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.CardBackground,
            Padding = new Padding(18),
        };

        _enabled = new CheckBox
        {
            Text = "Использовать пользовательские настройки прокси-сервера для тестирования",
            Font = Theme.Body,
            ForeColor = Theme.TextMain,
            AutoSize = true,
            Dock = DockStyle.Top,
            Checked = false,
        };

        // Каждое поле — отдельная панель фиксированной высоты. Это исключает
        // автоматическое растягивание строки таблицы из-за preferred size метки
        // и гарантирует выравнивание подписи и поля ввода на всех DPI.
        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.Transparent,
            Padding = new Padding(24, 8, 0, 0),
            AutoScroll = false,
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        for (int i = 0; i < 4; i++)
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

        _host = AddField(form, 0, "Адрес прокси-сервера (IP или домен)",
            "Например: 10.10.1.25 или proxy.company.local", false);
        _port = AddField(form, 1, "Порт", "8080", false);
        _user = AddField(form, 2, "Логин прокси (если требуется)", "DOMAIN\\user", false);
        _password = AddField(form, 3, "Пароль прокси (если требуется)", "••••••••", true);
        _port.Text = "8080";

        var note = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            BackColor = Theme.HighlightBackground,
            Padding = new Padding(12, 8, 12, 8),
        };
        note.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Безопасность данных: параметры прокси используются только для тестирования " +
                   "в текущем сеансе, не записываются на диск и удаляются при закрытии программы.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            UseCompatibleTextRendering = true,
        });

        card.Controls.Add(form);
        card.Controls.Add(note);
        card.Controls.Add(_enabled);

        Controls.Add(card);

        _enabled.CheckedChanged += (_, _) =>
        {
            bool active = _enabled.Checked;
            _host.Enabled = active;
            _port.Enabled = active;
            _user.Enabled = active;
            _password.Enabled = active;
            if (active) Apply(); else _settings.Enabled = false;
        };

        foreach (var box in new[] { _host, _port, _user, _password })
            box.TextChanged += (_, _) => { if (_enabled.Checked) Apply(); };

        SetFieldsEnabled(false);
    }

    /// <summary>Полностью очищает параметры прокси из памяти и полей формы.</summary>
    public void Clear()
    {
        // Обнуляем копии секретов до очистки контролов.
        SecretCleaner.Zero(_host.Text);
        SecretCleaner.Zero(_user.Text);
        SecretCleaner.Zero(_password.Text);

        _enabled.Checked = false;
        _host.Clear();
        _port.Text = "8080";
        _user.Clear();
        _password.Clear();
        _settings.Clear();
    }

    private void Apply()
    {
        _settings.Enabled = _enabled.Checked;
        _settings.Host = _host.Text.Trim();
        _settings.Port = int.TryParse(_port.Text, out int port) ? port : 8080;
        _settings.User = _user.Text;
        _settings.Password = _password.Text;
    }

    private void SetFieldsEnabled(bool enabled)
    {
        _host.Enabled = enabled;
        _port.Enabled = enabled;
        _user.Enabled = enabled;
        _password.Enabled = enabled;
    }

    /// <summary>
    /// Добавляет строку с подписью и полем ввода фиксированной высоты.
    /// </summary>
    private static TextBox AddField(TableLayoutPanel parent, int row, string labelText,
        string placeholder, bool password)
    {
        var rowPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            AutoScroll = false,
        };

        var label = new Label
        {
            Location = new Point(0, 11),
            Size = new Size(260, 23),
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            Text = labelText,
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            UseCompatibleTextRendering = true,
        };

        var box = new TextBox
        {
            Location = new Point(270, 11),
            Size = new Size(420, 23),
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            Font = Theme.Body,
            Text = string.Empty,
            PasswordChar = password ? '•' : '\0',
            UseSystemPasswordChar = false,
        };

        // Ширина поля подстраивается под текущую ширину окна без выхода за его границы.
        rowPanel.SizeChanged += (_, _) =>
            box.Width = Math.Max(80, rowPanel.ClientSize.Width - 274);

        // Placeholder реализуем через подсказку: пустое поле остаётся пустым,
        // чтобы конфиденциальные данные не попадали в текст контрола.
        var tip = new ToolTip();
        tip.SetToolTip(box, placeholder);

        rowPanel.Controls.Add(label);
        rowPanel.Controls.Add(box);
        parent.Controls.Add(rowPanel, 0, row);
        return box;
    }
}
