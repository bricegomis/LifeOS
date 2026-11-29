using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using LifeOS.Infrastructure.Files;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace LifeOS.Api.Authentication;

/// <summary>
/// The Data Protection key ring protects the session cookie (Google sign-in remembered while an
/// authorization is answered) and the consent antiforgery cookie. Outside Development and Testing it
/// lives on the named volume <c>lifeos_dataprotection_keys</c>, so an image update by watchtower keeps
/// it, and each key is encrypted at rest with AES-GCM under a key derived (HKDF) from
/// <c>Auth:EncryptionKey</c>: no new secret to keep, and the volume alone reveals nothing.
/// </summary>
public static class DataProtectionKeys
{
    private const string ApplicationName = "LifeOS";

    public static void AddLifeOSDataProtection(this WebApplicationBuilder builder, string? authEncryptionKey)
    {
        var dataProtection = builder.Services.AddDataProtection().SetApplicationName(ApplicationName);
        if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")) return;

        var path = builder.Configuration["DataProtection:StoragePath"] is { Length: > 0 } configured
            ? configured
            : new DataProtectionKeyStorageOptions().StoragePath;
        var cipher = KeyCipher.FromAuthEncryptionKey(authEncryptionKey);
        builder.Services.AddSingleton(cipher);
        dataProtection.PersistKeysToFileSystem(new DirectoryInfo(path));
        builder.Services.Configure<KeyManagementOptions>(options => options.XmlEncryptor = new Encryptor(cipher));
    }

    /// <summary>AES-GCM over the key's XML: nonce (12) | tag (16) | ciphertext, base64.</summary>
    public sealed class KeyCipher
    {
        private const int NonceSize = 12;
        private const int TagSize = 16;
        private readonly byte[] _key;

        public KeyCipher(byte[] key)
        {
            if (key.Length != 32) throw new ArgumentException("The Data Protection key cipher needs 32 bytes.", nameof(key));
            _key = key;
        }

        public static KeyCipher FromAuthEncryptionKey(string? base64)
        {
            if (string.IsNullOrWhiteSpace(base64))
                throw new InvalidOperationException("Auth:EncryptionKey (32 bytes, base64) is required to encrypt the Data Protection keys.");
            var master = Convert.FromBase64String(base64.Trim());
            var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, master, 32, info: Encoding.UTF8.GetBytes("LifeOS.DataProtection.Keys"));
            return new KeyCipher(key);
        }

        public string Encrypt(string plain)
        {
            var plainBytes = Encoding.UTF8.GetBytes(plain);
            var output = new byte[NonceSize + TagSize + plainBytes.Length];
            var nonce = output.AsSpan(0, NonceSize);
            RandomNumberGenerator.Fill(nonce);
            using var aes = new AesGcm(_key, TagSize);
            aes.Encrypt(nonce, plainBytes, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize));
            return Convert.ToBase64String(output);
        }

        public string Decrypt(string encrypted)
        {
            var input = Convert.FromBase64String(encrypted);
            if (input.Length < NonceSize + TagSize) throw new CryptographicException("Encrypted Data Protection key is too short.");
            var plain = new byte[input.Length - NonceSize - TagSize];
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(input.AsSpan(0, NonceSize), input.AsSpan(NonceSize + TagSize), input.AsSpan(NonceSize, TagSize), plain);
            return Encoding.UTF8.GetString(plain);
        }
    }

    public sealed class Encryptor(KeyCipher cipher) : IXmlEncryptor
    {
        public EncryptedXmlInfo Encrypt(XElement plaintextElement) =>
            new(new XElement("lifeosEncryptedKey", cipher.Encrypt(plaintextElement.ToString(SaveOptions.DisableFormatting))), typeof(Decryptor));
    }

    /// <summary>Created by Data Protection through its activator, hence the service provider constructor.</summary>
    public sealed class Decryptor(IServiceProvider services) : IXmlDecryptor
    {
        public XElement Decrypt(XElement encryptedElement) =>
            XElement.Parse(services.GetRequiredService<KeyCipher>().Decrypt(encryptedElement.Value));
    }
}
