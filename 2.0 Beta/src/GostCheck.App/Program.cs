using GostCheck.App.Forms;

namespace GostCheck.App;

/// <summary>
/// Точка входа GUI-версии утилиты «Тест и настройка шифрованного канала TLS ГОСТ»:
/// стартовое окно согласия, затем главное окно с результатами диагностики.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Инициализация WinForms: визуальные стили, DPI-режим (PerMonitorV2 задан
        // в файле проекта), шрифт по умолчанию Segoe UI 9pt.
        ApplicationConfiguration.Initialize();

        // Отказ от диагностики или закрытие окна согласия завершают программу
        // без запуска проверок (ТЗ п. 2).
        using (var consent = new ConsentForm())
        {
            if (consent.ShowDialog() != DialogResult.OK)
                return;
        }

        Application.Run(new MainForm());
    }
}
