using System.Reflection;
using System.Text.RegularExpressions;
using LifeOS.Infrastructure.Files;
using Microsoft.Extensions.Configuration;

namespace LifeOS.Architecture.Tests;

/// <summary>
/// Every file storage must land on a named volume: a folder without a mount silently becomes
/// an anonymous volume (or the container layer) and its files are lost on recreate.
/// </summary>
public sealed class StorageVolumeTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();
    private static readonly string Compose = File.ReadAllText(Path.Combine(RepositoryRoot, "docker-compose.yaml"));
    private static readonly string Dockerfile = File.ReadAllText(Path.Combine(RepositoryRoot, "src", "backend", "Dockerfile"));

    public static TheoryData<string> Sections()
    {
        var data = new TheoryData<string>();
        foreach (var volume in StorageVolumes.All) data.Add(volume.Section);
        return data;
    }

    [Fact]
    public void Every_storage_options_class_is_listed_with_its_default_path()
    {
        var optionTypes = typeof(StorageVolumes).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith("StorageOptions", StringComparison.Ordinal)
                && type.GetProperty("StoragePath") is not null)
            .ToList();
        var defaults = optionTypes
            .Select(type => (string)type.GetProperty("StoragePath")!.GetValue(Activator.CreateInstance(type))!)
            .Order()
            .ToList();

        Assert.Equal(StorageVolumes.All.Select(volume => volume.DefaultPath).Order().ToList(), defaults);
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public void Compose_sets_the_path_and_mounts_a_named_volume(string section)
    {
        var volume = StorageVolumes.All.Single(item => item.Section == section);

        Assert.Matches(new Regex($@"^\s+{section}__StoragePath:\s*{Regex.Escape(volume.DefaultPath)}\s*$", RegexOptions.Multiline), Compose);

        var mount = Regex.Match(Compose, $@"^\s+-\s+([\w-]+):{Regex.Escape(volume.DefaultPath)}\s*$", RegexOptions.Multiline);
        Assert.True(mount.Success, $"docker-compose.yaml mounts no volume on {volume.DefaultPath}.");

        var key = mount.Groups[1].Value;
        Assert.Matches(new Regex($@"^  {Regex.Escape(key)}:\s*\n\s+name:\s*{Regex.Escape(volume.VolumeName)}\s*$", RegexOptions.Multiline), Compose);
    }

    [Fact]
    public void The_backup_service_mounts_every_named_volume_read_only()
    {
        // ADR 0043: a volume left out of the backup would be lost with the server.
        var volumes = Regex.Matches(Compose, @"^  ([\w-]+):\s*\n\s+name:\s*lifeos_", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value).Where(key => key != "backup_state").Order().ToList();
        var backedUp = Regex.Matches(Compose, @"^\s+-\s+([\w-]+):/files/\1:ro\s*$", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value).Order().ToList();

        Assert.NotEmpty(volumes);
        Assert.Equal(volumes, backedUp);
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public void Dockerfile_creates_the_folder_for_the_app_user(string section)
    {
        var path = StorageVolumes.All.Single(item => item.Section == section).DefaultPath;
        var mkdir = Regex.Match(Dockerfile, @"RUN mkdir -p ([^\\\n]+)");
        var chown = Regex.Match(Dockerfile, @"chown -R app:app ([^\n]+)");

        Assert.Contains(path, mkdir.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains(path, chown.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Dockerfile_declares_no_anonymous_volume()
    {
        Assert.DoesNotMatch(new Regex(@"^\s*VOLUME\b", RegexOptions.Multiline), Dockerfile);
    }

    [Fact]
    public void Unmounted_folders_are_reported()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ScreenImages:StoragePath"] = "/data/screen/" })
            .Build();
        var mounts = StorageVolumes.All.Where(volume => volume.Section != "ScreenImages")
            .Select(volume => volume.DefaultPath).ToHashSet();

        var unmounted = StorageVolumes.FindUnmounted(configuration, mounts);

        Assert.Equal(["ScreenImages (/data/screen, volume lifeos_screen_images)"], unmounted);
        Assert.Empty(StorageVolumes.FindUnmounted(configuration, mounts.Append("/data/screen").ToHashSet()));
    }

    [Fact]
    public void Mount_points_are_read_from_mountinfo()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(file,
            [
                "36 35 98:0 / / rw,relatime - overlay overlay rw",
                @"512 36 8:1 /var/lib/docker/volumes/lifeos_screen_images/_data /data/screen rw - ext4 /dev/sda1 rw",
                @"513 36 8:1 /x /data/with\040space rw - ext4 /dev/sda1 rw",
            ]);

            var mounts = StorageVolumes.ReadMountPoints(file);

            Assert.Contains("/data/screen", mounts);
            Assert.Contains("/data/with space", mounts);
            Assert.DoesNotContain("/data/foods", mounts);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "docker-compose.yaml")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("docker-compose.yaml not found above the test folder.");
    }
}
