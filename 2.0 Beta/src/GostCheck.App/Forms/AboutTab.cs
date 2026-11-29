namespace GostCheck.App.Forms;

/// <summary>
/// Вкладка «О программе»: назначение, разработчик, заказчик, лицензия
/// Freeware, контакты поддержки и уведомление о конфиденциальности.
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildColumns(), 0, 1);
        root.Controls.Add(BuildBox(
            "Лицензия распространения (Freeware): программа распространяется свободно и безвозмездно, " +
            "допускается использование без ограничений. Внесение изменений в код и создание производных " +
            "версий разрешаются исключительно по согласованию с разработчиком (Кулачинским А. В.)",
            Theme.HighlightBackground), 0, 2);
        root.Controls.Add(BuildPrivacyBox(
            "Конфиденциальность: программа не передаёт данные в сеть, удаляет при закрытии конфиденциальную " +
            "информацию, которую предоставил пользователь, а файл отчёта (.txt) записывает на диск только " +
            "после нажатия кнопки «Печать»",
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
            Text = "Тест и настройка шифрованного канала TLS ГОСТ (версия 2.0 beta)",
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
            "Автономная утилита для диагностики и настройки рабочего места клиента ДБО «PSB Corporate» " +
            "по каналу TLS ГОСТ (порт 9443).\n\n" +
            "Выполняет 14 проверок и предлагает 8 действий по устранению несоответствий: браузер и " +
            "TLS/ГОСТ, КриптоПро CSP, драйверы/плагин/расширение Рутокен, сертификаты и CRL. " +
            "Есть прокси, права администратора и текстовый отчёт.\n\n" +
            "Разработчик и заказчик\n" +
            "Автор (разработчик): Кулачинский Алексей Витальевич\n" +
            "Заказчик: ПАО «Банк ПСБ»"), 0, 0);

        columns.Controls.Add(BuildTextBlock(
            "Контакты поддержки Банка и ДБО\n" +
            "ПАО «Банк ПСБ» — служба поддержки ДБО «PSB Corporate»:\n" +
            "• 8 800 222 00 05 (бесплатно по РФ)\n" +
            "• +7 (495) 777 40 58 / +7 (495) 777 40 59\n" +
            "• E-mail: corporate@psbank.ru"), 1, 0);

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

    /// <summary>Блок конфиденциальности со значком замочка перед текстом.</summary>
    private static Panel BuildPrivacyBox(string text, Color background)
    {
        var box = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = background,
            Padding = new Padding(10, 6, 10, 6),
        };
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 24));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var lockIcon = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        lockIcon.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(Theme.Indigo, 1.6f);
            e.Graphics.DrawArc(pen, 5, 3, 10, 12, 180, 180);
            e.Graphics.DrawRectangle(pen, 3, 8, 14, 10);
        };
        table.Controls.Add(lockIcon, 0, 0);
        table.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = false,
            UseCompatibleTextRendering = true,
            BackColor = Color.Transparent,
        }, 1, 0);
        box.Controls.Add(table);
        return box;
    }
}
