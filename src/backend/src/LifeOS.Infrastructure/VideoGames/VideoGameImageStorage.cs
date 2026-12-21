using LifeOS.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.VideoGames;

public sealed class VideoGameImageStorageOptions
{
    public string StoragePath { get; set; } = "/data/videogames";
    public long MaxFileBytes { get; set; } = 10 * 1024 * 1024;
}

/// <summary>Video game covers (volume <c>lifeos_video_game_images</c>, ADR 0042).</summary>
public sealed class VideoGameImageStorage(IOptions<VideoGameImageStorageOptions> options)
    : ImageFileStorage(options.Value.StoragePath, options.Value.MaxFileBytes, 10 * 1024 * 1024);
