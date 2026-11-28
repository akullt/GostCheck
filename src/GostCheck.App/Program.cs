namespace GostCheck.App;

/// <summary>
/// Точка входа GUI-версии утилиты «Тест шифрованного канала TLS ГОСТ».
/// Стартовое окно согласия и главное окно добавляются на следующих этапах.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Инициализация WinForms: визуальные стили, DPI-режим (PerMonitorV2 задан
        // в app.manifest), шрифт по умолчанию Segoe UI 9pt.
        ApplicationConfiguration.Initialize();

        Application.Run(new Form
        {
            Text = "Тест шифрованного канала TLS ГОСТ",
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(880, 580),
        });
    }
}