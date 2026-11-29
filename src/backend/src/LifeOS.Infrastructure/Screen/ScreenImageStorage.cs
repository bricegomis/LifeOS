using LifeOS.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.Screen;

public sealed class ScreenImageStorageOptions
{
    public string StoragePath { get; set; } = "/data/screen";
    public long MaxFileBytes { get; set; } = 10 * 1024 * 1024;
}

/// <summary>Film and series posters (volume <c>lifeos_screen_images</c>, ADR 0025).</summary>
public sealed class ScreenImageStorage(IOptions<ScreenImageStorageOptions> options)
    : ImageFileStorage(options.Value.StoragePath, options.Value.MaxFileBytes, 10 * 1024 * 1024);
