using System.Security.Cryptography;
using LifeOS.Api.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOS.Architecture.Tests;

/// <summary>The Data Protection key ring survives a restart and is never stored in clear (no Docker needed).</summary>
public sealed class DataProtectionKeysTests
{
    private static readonly string AuthKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Keys_are_encrypted_on_disk_and_read_back_after_a_restart()
    {
        var directory = Directory.CreateTempSubdirectory("lifeos-dp-");
        try
        {
            var protectedText = BuildProtector(directory, AuthKey).Protect("session");

            var files = directory.GetFiles("*.xml");
            Assert.NotEmpty(files);
            foreach (var file in files)
            {
                var xml = File.ReadAllText(file.FullName);
                Assert.Contains("lifeosEncryptedKey", xml);
                Assert.DoesNotContain("<masterKey", xml);
            }

            Assert.Equal("session", BuildProtector(directory, AuthKey).Unprotect(protectedText));

            var otherKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            Assert.ThrowsAny<CryptographicException>(() => BuildProtector(directory, otherKey).Unprotect(protectedText));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_missing_auth_encryption_key_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => DataProtectionKeys.KeyCipher.FromAuthEncryptionKey(null));
    }

    private static IDataProtector BuildProtector(DirectoryInfo directory, string authKey)
    {
        var cipher = DataProtectionKeys.KeyCipher.FromAuthEncryptionKey(authKey);
        var services = new ServiceCollection();
        services.AddSingleton(cipher);
        services.AddDataProtection().SetApplicationName("LifeOS").PersistKeysToFileSystem(directory);
        services.Configure<KeyManagementOptions>(options => options.XmlEncryptor = new DataProtectionKeys.Encryptor(cipher));
        return services.BuildServiceProvider().GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
    }
}
