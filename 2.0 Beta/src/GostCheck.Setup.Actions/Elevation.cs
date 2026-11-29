using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Security.Principal;
using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>Учётные данные администратора: только в памяти, обнуляются при Dispose.</summary>
public sealed class AdminCredential : IDisposable
{
    public AdminCredential(string domain, string userName, string password)
    {
        Domain = domain;
        UserName = userName;
        Password = password;
    }

    public string Domain { get; }
    public string UserName { get; }
    public string Password { get; }

    public void Dispose()
    {
        SecretCleaner.Zero(Domain);
        SecretCleaner.Zero(UserName);
        SecretCleaner.Zero(Password);
    }
}

/// <summary>Точечное повышение прав для конкретной операции (без записи пароля).</summary>
public static class Elevation
{
    private const int Logon32LogonInteractive = 2;
    private const int Logon32ProviderDefault = 0;

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LogonUser(string userName, string domain, string password,
        int logonType, int logonProvider, out SafeAccessTokenHandle token);

    public static async Task<T> RunAsync<T>(AdminCredential credential, Func<Task<T>> action)
    {
        if (!LogonUser(credential.UserName, credential.Domain, credential.Password,
                Logon32LogonInteractive, Logon32ProviderDefault, out var token))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось получить права администратора");

        using (token)
            return await WindowsIdentity.RunImpersonatedAsync(token, action).ConfigureAwait(false);
    }
}
