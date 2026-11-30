using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Включает ГОСТ/TLS и расширение «Адаптер Рутокен Плагин» в Яндекс Браузере.
/// ГОСТ пишется в Local State; состояние расширения переключается через UI
/// Automation на странице chrome://extensions — прямая правка Secure Preferences
/// невозможна, так как Chromium проверяет HMAC и откатывает изменение.
/// </summary>
public sealed class ConfigureYandexBrowserAction : SetupActionBase
{
    public ConfigureYandexBrowserAction(ActionDefinition definition, ActionJournal journal)
        : base(definition.Name, definition.RelatedCheckNumber, journal)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        string userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Yandex", "YandexBrowser", "User Data");

        if (BrowserProcessHelper.IsRunning(out var running))
            return ActionResult.Fail("Закройте Яндекс Браузер перед настройкой (запущен: " +
                string.Join(", ", running) + ")");

        string? browserPath = BrowserPathHelper.Find();
        if (browserPath == null)
            return ActionResult.Fail("Не найден исполняемый файл Яндекс Браузера");

        string localState = Path.Combine(userData, "Local State");
        if (!File.Exists(localState))
            return ActionResult.Fail("Не найден файл Local State Яндекс Браузера");

        string backupDir = Path.Combine(Path.GetTempPath(), "GostCheck", "Backup",
            DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(backupDir);
        string localStateBackup = Path.Combine(backupDir, "Local.State.bak");
        File.Copy(localState, localStateBackup, true);

        try
        {
            report("Включение ГОСТ в Local State");
            string stateJson = File.ReadAllText(localState, Encoding.UTF8);
            File.WriteAllText(localState, BrowserConfigHelper.EnableGost(stateJson),
                new UTF8Encoding(false));

            int extensions = BrowserConfigHelper.FindRutokenExtensionIds(userData).Count;
            if (extensions == 0)
                return ActionResult.Ok("ГОСТ-режим включён. Расширение Рутокен не найдено — установите его отдельно.");

            report("Включение адаптера Рутокен через страницу расширений");
            using var browser = Process.Start(new ProcessStartInfo(browserPath)
            {
                UseShellExecute = false,
                CreateNoWindow = false,
                ArgumentList = { "--force-renderer-accessibility", "--no-first-run",
                    "--no-default-browser-check", "browser://extensions" },
            }) ?? throw new InvalidOperationException("Не удалось запустить Яндекс Браузер");

            // Ждём появления окна: поиск по классу на раннем старте может не
            // сработать, поэтому дополнительно передаём PID процесса.
            for (int i = 0; i < 40 && browser.MainWindowHandle == IntPtr.Zero; i++)
                await Task.Delay(500, ct).ConfigureAwait(false);

            string toggleResult = await ToggleRutokenExtensionAsync(browser.Id, ct).ConfigureAwait(false);
            report("Результат переключения: " + toggleResult);
            if (!toggleResult.StartsWith("OK", StringComparison.Ordinal))
                return ActionResult.Fail(toggleResult);

            try { browser.CloseMainWindow(); } catch { }
            var wait = browser.WaitForExitAsync(ct);
            if (await Task.WhenAny(wait, Task.Delay(5000, ct)).ConfigureAwait(false) != wait)
            {
                try { browser.Kill(entireProcessTree: true); } catch { }
            }
            else
            {
                await wait.ConfigureAwait(false);
            }

            await Task.Delay(1500, ct).ConfigureAwait(false);
            bool enabled = IsRutokenExtensionEnabledOnDisk(userData);
            return enabled
                ? ActionResult.Ok("ГОСТ-режим включён, адаптер Рутокен включён в браузере")
                : ActionResult.Fail("ГОСТ-режим включён, но адаптер Рутокен остался отключённым");
        }
        catch (Exception ex)
        {
            try { File.Copy(localStateBackup, localState, true); } catch { }
            report("Выполнен откат Local State");
            return ActionResult.Fail("Не удалось настроить браузер: " + ex.Message);
        }
    }

    /// <summary>
    /// Прямая правка Secure Preferences не работает: Chromium проверяет HMAC
    /// раздела extensions.settings и восстанавливает исходное значение.
    /// Переключаем расширение через UI Automation в запущенном браузере.
    /// </summary>
    private static async Task<string> ToggleRutokenExtensionAsync(int browserPid, CancellationToken ct)
    {
        const string script = @"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public class Mouse {
  [DllImport(""user32.dll"")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport(""user32.dll"")] public static extern bool SetCursorPos(int x, int y);
  [DllImport(""user32.dll"")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
}
'@
try {
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $cond=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Window)
  $browser=$null
  for($i=0;$i -lt 40 -and -not $browser;$i++){
    $wins=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$cond)
    foreach($w in $wins){
      if($w.Current.ClassName -like 'Chrome_Yandex_WidgetWin*'){ $browser=$w; break }
    }
    if(-not $browser){ Start-Sleep -Milliseconds 500 }
  }
  if(-not $browser){
    try {
      $proc=Get-Process -Id %PID% -ErrorAction Stop
      if($proc.MainWindowHandle -ne [IntPtr]::Zero){
        $browser=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
      }
    } catch {}
  }
  if(-not $browser){ Write-Output 'ERROR: окно браузера не найдено'; exit }
  [void][Mouse]::SetForegroundWindow([IntPtr]$browser.Current.NativeWindowHandle)

  # Переход на browser://extensions: передача адреса в командной строке
  # Яндекс Браузером игнорируется, поэтому вводим адрес в омнибокс.
  $editCond=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)
  $edits=$browser.FindAll([System.Windows.Automation.TreeScope]::Descendants,$editCond)
  $address=$null
  foreach($e in $edits){ if($e.Current.AutomationId -eq 'view_1018' -or $e.Current.Name.Length -gt 5){ $address=$e; break } }
  if($address){
    try {
      $address.SetFocus()
      $address.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('browser://extensions')
      [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    } catch {}
  }
  Start-Sleep -Seconds 4

  $all=$browser.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
  $idx=-1
  for($i=0;$i -lt $all.Count;$i++){
    if($all.Item($i).Current.Name -match 'Адаптер Рутокен'){ $idx=$i; break }
  }
  if($idx -lt 0){ Write-Output 'ERROR: расширение Рутокен не найдено на странице'; exit }
  $toggle=$null
  for($j=$idx;$j -lt [Math]::Min($idx+20,$all.Count);$j++){
    $e=$all.Item($j)
    if($e.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and $e.Current.Name -match 'ВКЛ|ВЫКЛ'){ $toggle=$e; break }
  }
  if(-not $toggle){ Write-Output 'ERROR: переключатель расширения не найден'; exit }
  if($toggle.Current.Name -match 'ВКЛ' -and $toggle.Current.Name -notmatch 'ВЫКЛ'){
    Write-Output 'OK: расширение уже включено'; exit
  }
  try {
    $toggle.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView()
  } catch {}
  Start-Sleep -Milliseconds 500
  $r=$toggle.Current.BoundingRectangle
  $x=[int]($r.Left + $r.Width/2); $y=[int]($r.Top + $r.Height/2)
  [void][Mouse]::SetCursorPos($x,$y)
  [Mouse]::mouse_event(0x0002,0,0,0,[UIntPtr]::Zero)
  [Mouse]::mouse_event(0x0004,0,0,0,[UIntPtr]::Zero)
  Start-Sleep -Seconds 2
  Write-Output 'OK: переключатель расширения Рутокен нажат'
} catch { Write-Output ('ERROR: ' + $_.Exception.Message) }
";

        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-EncodedCommand");
        string scriptWithPid = script.Replace("%PID%",
            browserPid.ToString(System.Globalization.CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(scriptWithPid)));

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Не удалось запустить PowerShell");
        string output = await process.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        string error = await process.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
        var wait = process.WaitForExitAsync(ct);
        if (await Task.WhenAny(wait, Task.Delay(30000, ct)).ConfigureAwait(false) != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return "ERROR: таймаут автоматизации Extensions";
        }
        await wait.ConfigureAwait(false);
        string result = (output + "\n" + error).Trim();
        return result.Length == 0 ? "ERROR: пустой ответ автоматизации" : result;
    }

    /// <summary>Проверка состояния расширения по файлам профилей после закрытия браузера.</summary>
    private static bool IsRutokenExtensionEnabledOnDisk(string userData)
    {
        if (!Directory.Exists(userData)) return false;
        foreach (string profile in Directory.GetDirectories(userData))
        {
            string name = Path.GetFileName(profile);
            if (name != "Default" && !name.StartsWith("Profile ", StringComparison.Ordinal))
                continue;
            foreach (string file in new[] { "Secure Preferences", "Preferences" })
            {
                string path = Path.Combine(profile, file);
                if (!File.Exists(path)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(path));
                    if (!doc.RootElement.TryGetProperty("extensions", out var extensions) ||
                        !extensions.TryGetProperty("settings", out var settings)) continue;
                    foreach (var entry in settings.EnumerateObject())
                    {
                        var value = entry.Value;
                        if (value.ValueKind != JsonValueKind.Object) continue;
                        string? manifestName = null;
                        if (value.TryGetProperty("manifest", out var manifest) &&
                            manifest.TryGetProperty("name", out var n))
                            manifestName = n.GetString();
                        if (manifestName == null ||
                            !manifestName.Contains("Рутокен", StringComparison.OrdinalIgnoreCase))
                            continue;

                        int state = value.TryGetProperty("state", out var st) &&
                                    st.ValueKind == JsonValueKind.Number
                            ? st.GetInt32()
                            : 1;
                        bool disabled = value.TryGetProperty("disable_reasons", out var reasons) &&
                            ((reasons.ValueKind == JsonValueKind.Array && reasons.GetArrayLength() > 0)
                             || (reasons.ValueKind == JsonValueKind.Number && reasons.GetInt32() != 0));
                        if (state != 0 && !disabled) return true;
                    }
                }
                catch { }
            }
        }
        return false;
    }
}
