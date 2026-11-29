using System.Diagnostics;
using System.Windows.Automation;
using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Устанавливает расширение «Адаптер Рутокен Плагин» 1.1.0.0 через страницу
/// Chrome Web Store в Яндекс Браузере. Политика ExtensionInstallForcelist
/// в обычном браузере блокируется, а правка профиля сбрасывается Protect,
/// поэтому используется штатный UI установки расширения.
/// </summary>
public sealed class InstallRutokenExtensionAction : SetupActionBase
{
    public const string ExtensionId = "ohedcglhbbfdgaogjhcclacoccbagkjg";
    private const string StoreUrl =
        "https://chromewebstore.google.com/detail/ohedcglhbbfdgaogjhcclacoccbagkjg";

    public InstallRutokenExtensionAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        if (BrowserProcessHelper.IsRunning(out var running))
            return ActionResult.Fail("Закройте Яндекс Браузер перед установкой расширения (запущен: "
                + string.Join(", ", running) + ")");

        string? browserPath = FindBrowserPath();
        if (browserPath == null)
            return ActionResult.Fail("Не найден исполняемый файл Яндекс Браузера");

        report("Открытие страницы расширения в Яндекс Браузере");
        using var browser = Process.Start(new ProcessStartInfo(browserPath)
        {
            UseShellExecute = false,
            Arguments = "--force-renderer-accessibility --no-first-run \"" + StoreUrl + "\"",
        }) ?? throw new InvalidOperationException("Не удалось запустить Яндекс Браузер");

        try
        {
            AutomationElement? window = await WaitForBrowserWindowAsync(ct).ConfigureAwait(false);
            if (window == null)
                return ActionResult.Fail("Окно Яндекс Браузера не появилось за отведённое время");

            DismissRestorePrompt(window);

            var install = await FindElementAsync(window, "Установить", ct).ConfigureAwait(false);
            if (install == null)
                return ActionResult.Fail("Кнопка «Установить» не найдена на странице расширения");

            report("Нажатие «Установить» в магазине расширений");
            try
            {
                InvokeElement(install);
            }
            catch (Exception ex)
            {
                return ActionResult.Fail("Не удалось нажать «Установить»: " + ex.Message);
            }

            // В некоторых сборках показывается подтверждение браузера.
            var confirm = await FindElementAsync(window, "Добавить расширение", ct, waitMs: 3000)
                .ConfigureAwait(false);
            if (confirm != null)
            {
                try { InvokeElement(confirm); }
                catch { }
            }

            string userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Yandex", "YandexBrowser", "User Data");
            string extensionsRoot = Path.Combine(userData, "Default", "Extensions", ExtensionId);

            for (int i = 0; i < 40; i++)
            {
                if (Directory.Exists(extensionsRoot))
                {
                    string? version = Directory.GetDirectories(extensionsRoot)
                        .Select(Path.GetFileName)
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(version))
                    {
                        string manifest = Path.Combine(extensionsRoot, version, "manifest.json");
                        if (File.Exists(manifest) && File.ReadAllText(manifest).Contains("1.1.0.0"))
                            return ActionResult.Ok("Расширение 1.1.0.0 установлено через магазин расширений");
                    }
                }
                await Task.Delay(500, ct).ConfigureAwait(false);
            }

            return ActionResult.Fail("Расширение не появилось в профиле браузера после установки");
        }
        finally
        {
            try { browser.CloseMainWindow(); } catch { }
            await Task.Delay(500).ConfigureAwait(false);
            try { if (!browser.HasExited) browser.Kill(entireProcessTree: true); } catch { }
        }
    }

    private static string? FindBrowserPath()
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

    private static async Task<AutomationElement?> WaitForBrowserWindowAsync(CancellationToken ct)
    {
        for (int i = 0; i < 60; i++)
        {
            var windows = AutomationElement.RootElement.FindAll(TreeScope.Children,
                Condition.TrueCondition);
            foreach (AutomationElement window in windows)
            {
                if (window.Current.ClassName.Contains("Chrome_Yandex_WidgetWin", StringComparison.Ordinal))
                    return window;
            }
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
        return null;
    }

    private static void DismissRestorePrompt(AutomationElement window)
    {
        var condition = new PropertyCondition(AutomationElement.NameProperty, "Нет");
        var element = window.FindFirst(TreeScope.Descendants, condition);
        if (element == null) return;
        try { InvokeElement(element); }
        catch { }
    }

    private static void InvokeElement(AutomationElement element)
    {
        if (element.GetCurrentPattern(InvokePattern.Pattern) is InvokePattern pattern)
            pattern.Invoke();
        else
            throw new InvalidOperationException("InvokePattern недоступен для " + element.Current.Name);
    }

    private static async Task<AutomationElement?> FindElementAsync(AutomationElement window,
        string name, CancellationToken ct, int waitMs = 15000)
    {
        var condition = new PropertyCondition(AutomationElement.NameProperty, name);
        int attempts = Math.Max(1, waitMs / 500);
        for (int i = 0; i < attempts; i++)
        {
            var element = window.FindFirst(TreeScope.Descendants, condition);
            if (element != null) return element;
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
        return null;
    }
}
