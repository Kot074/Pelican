using System.Security.Cryptography;
using System.Text;

namespace Pelican.Tools;

/// <summary>
/// Вспомогательные методы для улучшения безопасности системы.
/// </summary>
public static class SecurityTools
{
    /// <summary>
    /// Метод для шифрования текстовой строки.
    /// </summary>
    /// <param name="plainText">Строка для шифрования.</param>
    /// <returns>Зашифрованная строка.</returns>
    public static string EncryptSha256(string plainText)
    {
        var bytes = Encoding.UTF8.GetBytes(plainText);
        var hash = SHA256.HashData(bytes);
        
        return Encoding.UTF8.GetString(hash);
    }
}