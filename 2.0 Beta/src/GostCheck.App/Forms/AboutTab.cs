using System.Diagnostics;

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
        // Текст о конфиденциальности стал точнее и длиннее — 84 px хватает
        // на 4 строки мелкого шрифта с отступами.
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildColumns(), 0, 1);
        root.Controls.Add(BuildBox(
            "Лицензия распространения (Freeware): программа распространяется свободно и безвозмездно, " +
            "допускается использование без ограничений. Внесение изменений в код и создание производных " +
            "версий разрешаются исключительно по согласованию с разработчиком (Кулачинским А. В.)",
            Theme.HighlightBackground), 0, 2);
        root.Controls.Add(BuildPrivacyBox(
            "Конфиденциальность: отчёт и введённые пользователем данные не отправляются на сторонние серверы. " +
            "Проверки 09–12 обращаются к узлу ДБО и серверам СОС/CRL, а действия настройки скачивают " +
            "дистрибутивы с сайтов вендоров и API документации ДБО. Пароль прокси на диск не записывается; " +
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
            "Есть прокси, повышение прав через UAC и текстовый отчёт.\n\n" +
            "Разработчик\n" +
            "Кулачинский Алексей Витальевич"), 0, 0);

        columns.Controls.Add(BuildContactBlock(), 1, 0);

        return columns;
    }

    /// <summary>
    /// Связь с разработчиком: почта и активная ссылка на сайт с формой
    /// обратной связи.
    /// </summary>
    private static Control BuildContactBlock()
    {
        const string email = "tls@october-art.ru";
        const string site = "https://october-art.ru/";
        string text =
            "Для связи с разработчиком можно написать письмо на почту " + email +
            " или нажать кнопку обратной связи на сайте " + site +
            " (раздел «О программе»).";

        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
        };
        var link = new LinkLabel
        {
            Dock = DockStyle.Fill,
            Text = text,
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            LinkColor = Theme.Indigo,
            VisitedLinkColor = Theme.TextMuted,
            ActiveLinkColor = Theme.Orange,
            AutoSize = false,
            UseCompatibleTextRendering = true,
            BackColor = Color.Transparent,
            LinkBehavior = LinkBehavior.HoverUnderline,
        };
        panel.Controls.Add(link);
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Text = "Связь с разработчиком",
            Font = Theme.SmallBold,
            ForeColor = Theme.TextMain,
            AutoSize = false,
        });

        int emailStart = text.IndexOf(email, StringComparison.Ordinal);
        link.Links.Add(emailStart, email.Length, "mailto:" + email);
        int siteStart = text.IndexOf(site, StringComparison.Ordinal);
        link.Links.Add(siteStart, site.Length, site);
        link.LinkClicked += (_, e) =>
        {
            if (e.Link?.LinkData is string url)
            {
                OpenUrl(url);
            }
        };

        return panel;
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Отсутствие браузера или почтового клиента не должно прерывать работу.
        }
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
