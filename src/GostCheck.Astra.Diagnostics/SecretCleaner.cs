using System.Security.Cryptography;
using System.Text;

namespace GostCheck.Astra.Diagnostics;

/// <summary>
/// Обнуление копий конфиденциальных данных в памяти перед освобождением.
/// Строки в .NET неизменяемы, поэтому дополнительно обнуляются байтовые
/// буферы, создаваемые из секретов (в том числе при формировании Basic-auth).
/// </summary>
public static class SecretCleaner
{
    public static void Zero(string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        byte[] buffer = Encoding.Unicode.GetBytes(value);
        CryptographicOperations.ZeroMemory(buffer);
    }

    public static void Zero(char[]? chars)
    {
        if (chars == null || chars.Length == 0) return;
        byte[] buffer = Encoding.Unicode.GetBytes(chars);
        CryptographicOperations.ZeroMemory(buffer);
        Array.Clear(chars);
    }

    public static byte[] EncodeCredentials(string user, string password)
    {
        string value = user + ":" + password;
        byte[] bytes = Encoding.ASCII.GetBytes(value);
        try
        {
            return Encoding.ASCII.GetBytes(Convert.ToBase64String(bytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
