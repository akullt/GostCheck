using System.Security.Principal;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Реальное повышение прав через UAC. Раньше здесь применялись LogonUser и
/// имперсонация: они меняли пользователя в текущем процессе, но не выдавали
/// дочерним установщикам elevated-токен. Теперь действия либо выполняются в
/// уже elevated-процессе, либо запускают установщик с Verb="runas".
/// </summary>
public static class Elevation
{
    /// <summary>Код Win32, который возвращает отменённое окно UAC.</summary>
    public const int UserCancelled = 1223;

    public static bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
