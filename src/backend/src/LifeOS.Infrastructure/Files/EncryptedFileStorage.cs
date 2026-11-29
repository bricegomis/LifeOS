using System.Security.Cryptography;
using LifeOS.Application.Common.Files;

namespace LifeOS.Infrastructure.Files;

/// <summary>
/// Stores private files encrypted at rest (AES-GCM, 256-bit key from the configuration, never in the
/// database): a random 12-byte nonce, the 16-byte tag, then the ciphertext. The caller gives the accepted
/// types (images only, or the health document formats); the content must match its type's signature
/// (text files: no NUL byte). Without a key, nothing is stored or
/// served. A lost key makes every file unreadable: it is backed up apart, with the volume.
/// </summary>
public abstract class EncryptedFileStorage
{
    public static readonly IReadOnlySet<string> ImageTypes = new HashSet<string> { "image/jpeg", "image/png", "image/webp" };

    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly string _root;
    private readonly long _maxBytes;
    private readonly byte[]? _key;

    protected EncryptedFileStorage(string storagePath, long maxBytes, string? base64Key)
    {
        _root = Path.GetFullPath(storagePath);
        _maxBytes = maxBytes > 0 ? maxBytes : 20 * 1024 * 1024;
        if (!string.IsNullOrWhiteSpace(base64Key))
        {
            var key = Convert.FromBase64String(base64Key.Trim());
            if (key.Length != 32) throw new InvalidOperationException("The encryption key must be 32 bytes, base64-encoded.");
            _key = key;
        }
    }

    public bool IsConfigured => _key is not null;
    public long MaxBytes => _maxBytes;

    /// <param name="accepted">Content types accepted by the caller.</param>
    /// <param name="formatsLabel">Shown when the type is refused, e.g. "JPEG, PNG et WebP".</param>
    public async Task<StoredFile> SaveAsync(Stream content, long length, string? declaredContentType, IReadOnlySet<string> accepted, string formatsLabel,
        CancellationToken ct)
    {
        var key = _key ?? throw new ArgumentException("Le stockage chiffré des fichiers de santé n'est pas configuré (clé absente).");
        var limit = $"{_maxBytes / 1024 / 1024} Mo";
        if (length <= 0 || length > _maxBytes) throw new ArgumentException($"Le fichier doit peser entre 1 octet et {limit}.");
        var contentType = (declaredContentType ?? "").ToLowerInvariant();
        if (!accepted.Contains(contentType)) throw new ArgumentException($"Formats acceptés : {formatsLabel}.");

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await content.ReadAsync(chunk, ct);
            if (read == 0) break;
            if (buffer.Length + read > _maxBytes) throw new ArgumentException($"Le fichier dépasse la limite de {limit}.");
            buffer.Write(chunk, 0, read);
        }
        var plain = buffer.ToArray();
        if (!HasValidSignature(contentType, plain)) throw new ArgumentException("Le contenu du fichier ne correspond pas à son type.");

        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var cipher = new byte[plain.Length];
        using (var aes = new AesGcm(key, TagSize)) aes.Encrypt(nonce, plain, cipher, tag);

        Directory.CreateDirectory(_root);
        var fileName = $"{Guid.NewGuid():N}.bin";
        var path = ResolvePath(fileName);
        await using (var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await destination.WriteAsync(nonce, ct);
            await destination.WriteAsync(tag, ct);
            await destination.WriteAsync(cipher, ct);
        }
        return new StoredFile(fileName, contentType, Convert.ToHexString(SHA256.HashData(plain)));
    }

    /// <summary>The decrypted bytes of a stored file.</summary>
    public async Task<byte[]> ReadAsync(string fileName, CancellationToken ct)
    {
        var key = _key ?? throw new InvalidOperationException("Health file storage has no encryption key.");
        var data = await File.ReadAllBytesAsync(ResolvePath(fileName), ct);
        if (data.Length < NonceSize + TagSize) throw new InvalidOperationException("Corrupted encrypted file.");
        var plain = new byte[data.Length - NonceSize - TagSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(data.AsSpan(0, NonceSize), data.AsSpan(NonceSize + TagSize), data.AsSpan(NonceSize, TagSize), plain);
        return plain;
    }

    public bool Exists(string fileName) => File.Exists(ResolvePath(fileName));

    public void Delete(string fileName)
    {
        var path = ResolvePath(fileName);
        if (File.Exists(path)) File.Delete(path);
    }

    public void DeleteQuietly(string? fileName, Action<Exception> onError)
    {
        if (fileName is null) return;
        try { Delete(fileName); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { onError(exception); }
    }

    private string ResolvePath(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName) throw new ArgumentException("Référence de fichier invalide.");
        var path = Path.GetFullPath(Path.Combine(_root, fileName));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new ArgumentException("Référence de fichier invalide.");
        return path;
    }

    private static bool HasValidSignature(string contentType, ReadOnlySpan<byte> bytes) => contentType switch
    {
        "image/jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        "image/png" => bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        "image/webp" => bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8),
        "application/pdf" => bytes.Length >= 5 && bytes[..5].SequenceEqual("%PDF-"u8),
        "text/plain" or "text/csv" or "text/tab-separated-values" or "application/json" => bytes.IndexOf((byte)0) < 0,
        // ZIP containers: archives, Word / Excel (OOXML) and OpenDocument files.
        "application/zip" or "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            or "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" or "application/vnd.oasis.opendocument.text"
            or "application/vnd.oasis.opendocument.spreadsheet" =>
            bytes.Length >= 4 && bytes[0] == (byte)'P' && bytes[1] == (byte)'K' && (bytes[2], bytes[3]) is (3, 4) or (5, 6),
        // Legacy Word / Excel (OLE compound file).
        "application/msword" or "application/vnd.ms-excel" =>
            bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }),
        _ => false,
    };
}
