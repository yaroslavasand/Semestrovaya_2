using System.Security.Cryptography;
using System.Text;

namespace Kittens.Core;

public static class CryptoHelper
{
    /// <summary>Глобальный выключатель шифрования</summary>
    public static bool Enabled { get; set; } = true;

    // Ключ 256 бит получаем хешированием парольной фразы
    private static readonly byte[] Key =
        SHA256.HashData(Encoding.UTF8.GetBytes("exploding-kittens-course-work-key"));

    /// <summary>Шифрует строку.</summary>
    public static string Encrypt(string plainText)
    {
        if (!Enabled) return plainText;

        using var aes = Aes.Create();
        aes.Key = Key;
        aes.GenerateIV(); // новый случайный Initialization Vector на каждое сообщение

        using var encryptor = aes.CreateEncryptor();
        byte[] plain = Encoding.UTF8.GetBytes(plainText);
        byte[] cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);

        // Кладём IV первым блоком, за ним шифртекст
        byte[] packet = aes.IV.Concat(cipher).ToArray();
        return Convert.ToBase64String(packet);
    }

    /// <summary>Расшифровывает строку. Если шифрование выключено — возвращает как есть.</summary>
    public static string Decrypt(string packetText)
    {
        if (!Enabled) return packetText;

        byte[] packet = Convert.FromBase64String(packetText);

        using var aes = Aes.Create();
        aes.Key = Key;

        // Первые 16 байт — это IV, остальное — шифртекст
        aes.IV = packet.Take(16).ToArray();
        byte[] cipher = packet.Skip(16).ToArray();

        using var decryptor = aes.CreateDecryptor();
        byte[] plain = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
        return Encoding.UTF8.GetString(plain);
    }
}
