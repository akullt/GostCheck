using System.Diagnostics;
using System.Text;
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

        string? browserPath = BrowserPathHelper.Find();
        if (browserPath == null)
            return ActionResult.Fail("Не найден исполняемый файл Яндекс Браузера");

        string userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Yandex", "YandexBrowser", "User Data");
        string extensionsRoot = Path.Combine(userData, "Default", "Extensions", ExtensionId);
        if (Directory.Exists(extensionsRoot) &&
            Directory.GetDirectories(extensionsRoot).Any(v =>
                File.Exists(Path.Combine(v, "manifest.json")) &&
                File.ReadAllText(Path.Combine(v, "manifest.json")).Contains("1.1.0.0")))
            return ActionResult.Ok("Расширение 1.1.0.0 уже установлено в Яндекс Браузере");

        report("Открытие страницы расширения в Яндекс Браузере");
        using var browser = Process.Start(new ProcessStartInfo(browserPath)
        {
            UseShellExecute = false,
            Arguments = "--force-renderer-accessibility --no-first-run \"" + StoreUrl + "\"",
        }) ?? throw new InvalidOperationException("Не удалось запустить Яндекс Браузер");

        try
        {
            report("Нажатие «Установить» в магазине расширений");
            string clickResult = await ClickInstallAsync(ct).ConfigureAwait(false);
            if (!clickResult.StartsWith("OK", StringComparison.Ordinal))
                return ActionResult.Fail(clickResult);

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
            // Завершаем только запущенный нами процесс, а не все "browser" в системе.
            try { if (!browser.HasExited) browser.Kill(entireProcessTree: true); } catch { }
        }
    }

    /// <summary>
    /// UI Automation требует STA. Проверенный сценарий выполняется отдельным
    /// процессом PowerShell (в отдельном STA-потоке), что исключает проблемы
    /// вызовов из thread pool.
    /// </summary>
    private static async Task<string> ClickInstallAsync(CancellationToken ct)
    {
        const string script = @"
$ProgressPreference='SilentlyContinue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
function Find($root,$name){
  $c=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,$name)
  return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$c)
}
try {
  $browser=$null
  for($i=0;$i -lt 60 -and -not $browser;$i++){
    Start-Sleep -Milliseconds 500
    $wins=[System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children,[System.Windows.Automation.Condition]::TrueCondition)
    foreach($w in $wins){ if($w.Current.ClassName -like 'Chrome_Yandex_WidgetWin*'){ $browser=$w; break } }
  }
  if(-not $browser){ Write-Output 'ERROR: окно браузера не найдено'; exit }
  $no=Find $browser 'Нет'
  if($no){ try { $no.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } catch {} }
  $install=$null
  for($i=0;$i -lt 60 -and -not $install;$i++){
    foreach($nm in @('Установить','Установить расширение','Добавить расширение','Подтвердить','Разрешить')){
      $install=Find $browser $nm
      if($install){ break }
    }
    # Если расширение уже установлено, магазин показывает «Удалить».
    if(-not $install){
      $remove=Find $browser 'Удалить'
      if($remove){ Write-Output 'OK: расширение уже установлено в магазине'; exit }
    }
    if(-not $install){ Start-Sleep -Milliseconds 500 }
  }
  if(-not $install){ Write-Output 'ERROR: кнопка установки расширения не найдена'; exit }
  $install.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
  # Яндекс Браузер показывает подтверждение с кнопкой «Установить расширение».
  $confirm=$null
  for($i=0;$i -lt 20 -and -not $confirm;$i++){
    foreach($nm in @('Установить расширение','Добавить расширение','Подтвердить','Разрешить')){
      $confirm=Find $browser $nm
      if($confirm){ break }
    }
    if(-not $confirm){ Start-Sleep -Milliseconds 500 }
  }
  if(-not $confirm){
    $wins=[System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children,[System.Windows.Automation.Condition]::TrueCondition)
    foreach($w in $wins){
      foreach($nm in @('Установить расширение','Добавить расширение','Подтвердить','Разрешить')){
        $confirm=Find $w $nm
        if($confirm){ break }
      }
      if($confirm){ break }
    }
  }
  if($confirm){ try { $confirm.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } catch {} }
  Write-Output 'OK: кнопка Установить нажата, подтверждение обработано'
} catch { Write-Output ('ERROR: ' + $_.Exception.Message) }
";

        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-EncodedCommand");
        psi.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить PowerShell");
        string output = await process.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        // stderr содержит служебный CLIXML PowerShell — в результат не попадает.
        _ = await process.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
        var wait = process.WaitForExitAsync(ct);
        var completed = await Task.WhenAny(wait, Task.Delay(60000, ct)).ConfigureAwait(false);
        if (completed != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return "ERROR: таймаут автоматизации магазина";
        }
        await wait.ConfigureAwait(false);
        string result = output.Split('\n')
            .Select(line => line.Trim())
            .FirstOrDefault(line => line.StartsWith("OK", StringComparison.Ordinal)
                || line.StartsWith("ERROR", StringComparison.Ordinal)) ?? string.Empty;
        return result.Length == 0 ? "ERROR: пустой ответ автоматизации" : result;
    }

}
