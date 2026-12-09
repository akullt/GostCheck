namespace GostCheck.App.Forms;

/// <summary>
/// Вкладка «О программе»: назначение, разработчик, лицензия Freeware,
/// связь с разработчиком и уведомление о конфиденциальности.
/// </summary>
internal sealed class AboutTab : UserControl
{
    public AboutTab()
    {
        Dock = DockStyle.Fill;
        BackColor = Theme.CardBackground;
        AutoScroll = false;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.Transparent,
            Padding = new Padding(14),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        // Уточнённый текст о конфиденциальности занимает больше места.
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildColumns(), 0, 1);
        root.Controls.Add(BuildBox(
            "Лицензия распространения (Freeware): программа распространяется свободно и безвозмездно, " +
            "допускается использование без ограничений. Внесение изменений в код и создание производных " +
            "версий разрешаются исключительно по согласованию с разработчиком (Кулачинским А. В.)",
            Theme.HighlightBackground), 0, 2);
        root.Controls.Add(BuildBox(
            "Конфиденциальность: отчёт и введённые пользователем данные не отправляются на сторонние серверы. " +
            "Проверки 09–12 обращаются к узлу ДБО и серверам СОС/CRL. Пароль прокси на диск не записывается; " +
            "файл отчёта (.txt) сохраняется только после нажатия кнопки «Печать»",
            Theme.HighlightBackground), 0, 3);

        Controls.Add(root);
    }

    private static Panel BuildHeader()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Text = "Тест шифрованного канала TLS ГОСТ (версия 1.1)",
            Font = Theme.SectionHeader,
            ForeColor = Theme.Indigo,
            AutoSize = false,
        });
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "ОС: Windows 10 / 11 (x86/x64)",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
        });
        return panel;
    }

    private static TableLayoutPanel BuildColumns()
    {
        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        columns.Controls.Add(BuildTextBlock(
            "Назначение\n" +
            "Автономная портативная утилита для экспресс-диагностики рабочего места перед работой " +
            "в системе ДБО по защищённому каналу TLS-ГОСТ (применяется исключительно на порту 9443).\n\n" +
            "Разработчик\n" +
            "Кулачинский Алексей Витальевич"), 0, 0);

        columns.Controls.Add(BuildTextBlock(
            "Связь с разработчиком\n" +
            "• E-mail: tls@october-art.ru\n" +
            "• Сайт: https://october-art.ru/\n\n" +
            "Обновления программы и форма обратной связи публикуются на сайте."), 1, 0);

        return columns;
    }

    private static Label BuildTextBlock(string text) => new()
    {
        Dock = DockStyle.Fill,
        Text = text,
        Font = Theme.Small,
        ForeColor = Theme.TextMain,
        AutoSize = false,
        UseCompatibleTextRendering = true,
        BackColor = Color.Transparent,
    };

    private static Panel BuildBox(string text, Color background)
    {
        var box = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = background,
            Padding = new Padding(10, 6, 10, 6),
        };
        box.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = false,
            UseCompatibleTextRendering = true,
        });
        return box;
    }
}
