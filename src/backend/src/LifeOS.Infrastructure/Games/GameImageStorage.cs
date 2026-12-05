using LifeOS.Infrastructure.Files;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.Games;

public sealed class GameImageStorageOptions
{
    public string StoragePath { get; set; } = "/data/games";
    public long MaxFileBytes { get; set; } = 10 * 1024 * 1024;
}

/// <summary>Board game boxes (volume <c>lifeos_game_images</c>, ADR 0029).</summary>
public sealed class GameImageStorage(IOptions<GameImageStorageOptions> options)
    : ImageFileStorage(options.Value.StoragePath, options.Value.MaxFileBytes, 10 * 1024 * 1024);
