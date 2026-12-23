using Microsoft.Extensions.Configuration;

namespace LifeOS.Infrastructure.Files;

/// <summary>One durable file storage: its configuration section, the folder in the container
/// and the named Docker volume mounted there.</summary>
public sealed record StorageVolume(string Section, string DefaultPath, string VolumeName);

/// <summary>
/// Every file storage of the API. A new storage is added here, to the Dockerfile folders and
/// to <c>docker-compose.yaml</c> (environment, mount and named volume) — the architecture
/// tests check the three agree. In a container, the API refuses to start while a storage
/// folder is not a mount: files written there would land in the container layer or in an
/// anonymous volume and be lost when the container is recreated.
/// </summary>
public static class StorageVolumes
{
    public static readonly IReadOnlyList<StorageVolume> All =
    [
        new("Receipts", "/data/receipts", "lifeos_receipts"),
        new("FoodImages", "/data/foods", "lifeos_food_images"),
        new("SportImages", "/data/sports", "lifeos_sport_images"),
        new("TaskImages", "/data/tasks", "lifeos_task_images"),
        new("BookImages", "/data/books", "lifeos_book_images"),
        new("ScreenImages", "/data/screen", "lifeos_screen_images"),
        new("GameImages", "/data/games", "lifeos_game_images"),
        new("VideoGameImages", "/data/videogames", "lifeos_video_game_images"),
        new("NoteFiles", "/data/notes", "lifeos_note_files"),
        new("HealthFiles", "/data/health", "lifeos_health_files"),
        new("DataProtection", "/data/dataprotection", "lifeos_dataprotection_keys"),
    ];

    public static string PathOf(StorageVolume volume, IConfiguration configuration) =>
        configuration[$"{volume.Section}:StoragePath"] is { Length: > 0 } path ? path : volume.DefaultPath;

    /// <summary>Mount points of this process, read from <c>/proc/self/mountinfo</c> (field 5).</summary>
    public static IReadOnlySet<string> ReadMountPoints(string mountInfoPath = "/proc/self/mountinfo")
    {
        var mounts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(mountInfoPath))
        {
            var fields = line.Split(' ');
            if (fields.Length > 4)
            {
                // Spaces and other special characters are octal-escaped (\040).
                mounts.Add(NormalizePath(System.Text.RegularExpressions.Regex.Unescape(fields[4])));
            }
        }

        return mounts;
    }

    /// <summary>Storages whose folder is not a mount point, as "Section (path)".</summary>
    public static IReadOnlyList<string> FindUnmounted(IConfiguration configuration, IReadOnlySet<string> mountPoints) =>
        All
            .Select(volume => (volume, path: NormalizePath(PathOf(volume, configuration))))
            .Where(item => !mountPoints.Contains(item.path))
            .Select(item => $"{item.volume.Section} ({item.path}, volume {item.volume.VolumeName})")
            .ToList();

    private static string NormalizePath(string path)
    {
        var trimmed = path.TrimEnd('/');
        return trimmed.Length == 0 ? "/" : trimmed;
    }
}
