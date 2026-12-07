using System.Security.Cryptography;
using System.Text;

namespace GostCheck.Diagnostics;

/// <summary>
/// Обнуление изменяемых буферов с конфиденциальными данными.
/// Строки в .NET неизменяемы: «обнулить» string невозможно, поэтому
/// секреты не должны храниться в строках дольше необходимого и никогда
/// не записываются на диск. Для изменяемых буферов (char[], byte[])
/// обнуление выполняется по-настоящему.
/// </summary>
public static class SecretCleaner
{
    public static void Zero(char[]? chars)
    {
        if (chars == null || chars.Length == 0) return;
        Array.Clear(chars);
    }

    public static void Zero(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0) return;
        CryptographicOperations.ZeroMemory(bytes);
    }

    public static byte[] EncodeCredentials(string user, string password)
    {
        // Не склеиваем user:password в ещё одну неизменяемую строку.
        byte[] userBytes = Encoding.ASCII.GetBytes(user);
        byte[] passwordBytes = Encoding.ASCII.GetBytes(password);
        byte[] plain = new byte[userBytes.Length + 1 + passwordBytes.Length];
        try
        {
            Buffer.BlockCopy(userBytes, 0, plain, 0, userBytes.Length);
            plain[userBytes.Length] = (byte)':';
            Buffer.BlockCopy(passwordBytes, 0, plain, userBytes.Length + 1, passwordBytes.Length);
            return Encoding.ASCII.GetBytes(Convert.ToBase64String(plain));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(userBytes);
            CryptographicOperations.ZeroMemory(passwordBytes);
            CryptographicOperations.ZeroMemory(plain);
        }
    }
}
