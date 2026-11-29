using System.Security.AccessControl;
using System.Security.Principal;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Уникальные каталоги для временных дистрибутивов: непредсказуемое имя и
/// ограниченный ACL — снижает риск подмены файла между проверкой подписи и запуском.
/// </summary>
public static class SecureTemp
{
    public static string CreateActionDirectory(string prefix)
    {
        string dir = Path.Combine(Path.GetTempPath(), "GostCheck",
            prefix + "_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var current = WindowsIdentity.GetCurrent().User;
            if (current != null)
            {
                var security = new DirectorySecurity();
                security.SetAccessRuleProtection(true, false);
                AddRule(security, current);
                AddRule(security, new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
                new DirectoryInfo(dir).SetAccessControl(security);
            }
        }
        catch
        {
            // Ограничение ACL применяется по возможности: на некоторых файловых
            // системах оно недоступно.
        }
        return dir;
    }

    private static void AddRule(DirectorySecurity security, IdentityReference identity)
        => security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
}
