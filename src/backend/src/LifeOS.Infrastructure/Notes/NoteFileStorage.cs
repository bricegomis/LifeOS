using LifeOS.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.Notes;

public sealed class NoteFileStorageOptions
{
    public const long DefaultMaxFileBytes = 20 * 1024 * 1024;
    public string StoragePath { get; set; } = "/data/notes";
    public long MaxFileBytes { get; set; } = DefaultMaxFileBytes;
}

/// <summary>Pictures and PDF files of the notes (volume <c>lifeos_note_files</c>, ADR 0046).</summary>
public sealed class NoteFileStorage(IOptions<NoteFileStorageOptions> options)
    : ImageFileStorage(options.Value.StoragePath, options.Value.MaxFileBytes, NoteFileStorageOptions.DefaultMaxFileBytes, acceptsPdf: true);
