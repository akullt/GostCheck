namespace GostCheck.Setup.Actions;

/// <summary>Поиск исполняемого файла Яндекс Браузера.</summary>
public static class BrowserPathHelper
{
    public static string? Find()
    {
        string[] candidates =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Yandex", "YandexBrowser", "Application", "browser.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Yandex", "YandexBrowser", "Application", "browser.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Yandex", "YandexBrowser", "Application", "browser.exe"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
