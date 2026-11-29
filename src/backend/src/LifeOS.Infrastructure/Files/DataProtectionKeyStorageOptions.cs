namespace LifeOS.Infrastructure.Files;

/// <summary>ASP.NET Data Protection key ring (session and antiforgery cookies), volume
/// <c>lifeos_dataprotection_keys</c>. Keys are stored encrypted (<c>DataProtectionKeys</c> in the API).</summary>
public sealed class DataProtectionKeyStorageOptions
{
    public string StoragePath { get; set; } = "/data/dataprotection";
}
