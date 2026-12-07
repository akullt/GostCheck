using GostCheck.App.Controls;

namespace GostCheck.App.Forms;

/// <summary>
/// Стартовое модальное окно согласия на диагностику (ТЗ п. 2).
/// Отказ или закрытие окна возвращает <see cref="DialogResult.Cancel"/>,
/// согласие — <see cref="DialogResult.OK"/>.
/// </summary>
internal sealed class ConsentForm : ChromeForm
{
    public ConsentForm()
    {
        TitleText = "Разрешение на диагностику рабочего места";
        // Текст о конфиденциальности стал точнее и длиннее: увеличиваем высоту
        // окна и блок с текстом, чтобы строки не обрезались.
        ClientSize = new Size(470, 396);
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;

        SetCloseButtonToolTip("Отмена");

        Content.BackColor = Theme.CardBackground;
        Content.Padding = new Padding(16, 14, 16, 10);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 116f));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        layout.Controls.Add(BuildPurposeText(), 0, 0);
        layout.Controls.Add(BuildPrivacyHighlight(), 0, 1);
        layout.Controls.Add(BuildQuestion(), 0, 2);

        var buttons = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            BackColor = Theme.ButtonBarBackground,
            Padding = new Padding(16, 10, 16, 10),
        };

        var decline = new UiButton(ButtonKind.Outline, "Отмена (Закрыть)").WithAutoWidth(140);
        decline.Dock = DockStyle.Left;
        decline.DialogResult = DialogResult.Cancel;

        var accept = new UiButton(ButtonKind.Primary, "Разрешить и продолжить").WithAutoWidth(190);
        accept.Dock = DockStyle.Right;
        accept.DialogResult = DialogResult.OK;

        buttons.Controls.Add(accept);
        buttons.Controls.Add(decline);

        Content.Controls.Add(layout);
        Controls.Add(buttons);

        AcceptButton = accept;
        CancelButton = decline;

        // Закрытие окна (Alt+F4, кнопка ✕) трактуется как отказ от диагностики.
        FormClosing += (_, e) =>
        {
            if (DialogResult == DialogResult.OK) return;
            DialogResult = DialogResult.Cancel;
            e.Cancel = false;
        };
    }

    private static RichTextBox BuildPurposeText()
    {
        var box = CreateTextBlock();
        AppendNormal(box, "Программа ");
        AppendBold(box, "«Тест и настройка шифрованного канала TLS ГОСТ (версия 2.0 beta)»");
        AppendNormal(box,
            " выполнит диагностику и настройку рабочего места: проверит криптографическое ПО, " +
            "расширение и токен Рутокен, сертификаты и соединение TLS ГОСТ (порт 9443) " +
            "с узлом ПАО «Банк ПСБ».");
        return box;
    }

    private static Panel BuildPrivacyHighlight()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.HighlightBackground,
            Padding = new Padding(10, 8, 10, 8),
            Margin = new Padding(0, 4, 0, 4),
        };
        panel.Paint += (_, e) =>
        {
            using var brush = new SolidBrush(Theme.Orange);
            e.Graphics.FillRectangle(brush, 0, 0, 3, panel.ClientSize.Height);
        };

        var box = CreateTextBlock();
        AppendBold(box, "Гарантия конфиденциальности: ");
        AppendNormal(box, "утилита не использует телеметрию и ");
        AppendBold(box, "не передаёт");
        AppendNormal(box,
            " результаты проверки и введённые данные на сторонние серверы. Для диагностики выполняются " +
            "запросы к узлу ДБО и серверам СОС/CRL, а действия настройки скачивают дистрибутивы с сайтов " +
            "вендоров и API документации ДБО. Пароль прокси на диск не записывается; отчёт (.txt) " +
            "сохраняется только по нажатию кнопки «Печать».");
        box.Dock = DockStyle.Fill;

        panel.Controls.Add(box);
        return panel;
    }

    private static Label BuildQuestion() => new()
    {
        Dock = DockStyle.Fill,
        Text = "Разрешить выполнение диагностики компьютера и сетевых подключений?",
        Font = Theme.Body,
        ForeColor = Theme.TextMain,
        AutoSize = false,
        UseCompatibleTextRendering = true,
        Padding = new Padding(0, 6, 0, 0),
    };

    private static RichTextBox CreateTextBlock() => new()
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        ReadOnly = true,
        ScrollBars = RichTextBoxScrollBars.None,
        BackColor = Theme.CardBackground,
        ForeColor = Theme.TextMain,
        Font = Theme.Body,
        DetectUrls = false,
        TabStop = false,
        Margin = new Padding(0),
        WordWrap = true,
    };

    private static void AppendNormal(RichTextBox box, string text)
        => box.AppendText(text);

    private static void AppendBold(RichTextBox box, string text)
    {
        var start = box.TextLength;
        box.AppendText(text);
        box.Select(start, text.Length);
        box.SelectionFont = Theme.BodyBold;
        box.SelectionLength = 0;
    }
}
