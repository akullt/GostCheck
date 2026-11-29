using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Windows.Automation;
using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Устанавливает расширение «Адаптер Рутокен Плагин» 1.1.0.0 через страницу
/// Chrome Web Store в Яндекс Браузере. Политика ExtensionInstallForcelist
/// блокируется в обычном браузере, а правка профиля сбрасывается Protect.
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
            var uiResult = StaRunner.Run(() => ClickInstallInBrowser(ct));
            if (!string.IsNullOrEmpty(uiResult.Error))
                return ActionResult.Fail(uiResult.Error);
            report(uiResult.Message);

            string userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Yandex", "YandexBrowser", "User Data");
            string extensionsRoot = Path.Combine(userData, "Default", "Extensions", ExtensionId);

            for (int i = 0; i < 60; i++)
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
            foreach (var process in Process.GetProcessesByName("browser"))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
            }
        }
    }

    private static UiClickResult ClickInstallInBrowser(CancellationToken ct)
    {
        AutomationElement? window = null;
        for (int i = 0; i < 60 && window == null; i++)
        {
            ct.ThrowIfCancellationRequested();
            foreach (AutomationElement candidate in AutomationElement.RootElement.FindAll(
                         TreeScope.Children, Condition.TrueCondition))
            {
                if (candidate.Current.ClassName.Contains("Chrome_Yandex_WidgetWin", StringComparison.Ordinal))
                {
                    window = candidate;
                    break;
                }
            }
            if (window == null) Thread.Sleep(500);
        }
        if (window == null)
            return new UiClickResult(false, "", "Окно Яндекс Браузера не появилось");

        DismissRestorePrompt(window);

        var install = FindElement(window, "Установить", 30000, ct);
        if (install == null)
            return new UiClickResult(false, "", "Кнопка «Установить» не найдена на странице расширения");

        try
        {
            InvokeElement(install);
        }
        catch (Exception ex)
        {
            return new UiClickResult(false, "", "Не удалось нажать «Установить»: " + ex.Message);
        }

        var confirm = FindElement(window, "Добавить расширение", 4000, ct);
        if (confirm != null)
        {
            try { InvokeElement(confirm); } catch { }
        }

        return new UiClickResult(true, "Кнопка «Установить» нажата", "");
    }

    private static void DismissRestorePrompt(AutomationElement window)
    {
        var element = FindElement(window, "Нет", 4000, CancellationToken.None);
        if (element == null) return;
        try { InvokeElement(element); } catch { }
    }

    private static AutomationElement? FindElement(AutomationElement window, string name,
        int waitMs, CancellationToken ct)
    {
        var condition = new PropertyCondition(AutomationElement.NameProperty, name);
        int attempts = Math.Max(1, waitMs / 500);
        for (int i = 0; i < attempts; i++)
        {
            ct.ThrowIfCancellationRequested();
            var element = window.FindFirst(TreeScope.Descendants, condition);
            if (element != null) return element;
            Thread.Sleep(500);
        }
        return null;
    }

    private static void InvokeElement(AutomationElement element)
    {
        if (element.GetCurrentPattern(InvokePattern.Pattern) is InvokePattern pattern)
            pattern.Invoke();
        else
            throw new InvalidOperationException("InvokePattern недоступен для " + element.Current.Name);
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

    private sealed record UiClickResult(bool Clicked, string Message, string Error);

    /// <summary>UI Automation требует STA — выполняем работу в отдельном потоке.</summary>
    private static class StaRunner
    {
        public static T Run<T>(Func<T> action)
        {
            T result = default!;
            Exception? error = null;
            var thread = new Thread(() =>
            {
                try { result = action(); }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            thread.Join();
            if (error != null)
                ExceptionDispatchInfo.Capture(error).Throw();
            return result;
        }
    }
}
