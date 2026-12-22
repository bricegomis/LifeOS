using System.Reflection;
using LifeOS.Domain.Common;
using LifeOS.Infrastructure.Files;
using ModelContextProtocol.Server;

namespace LifeOS.Architecture.Tests;

/// <summary>
/// ADR 0041: every household library behaves and is named the same way. A new library adds its line here; a difference is a
/// decision of its own ADR, listed in <see cref="Library.Pending"/> while it waits to be aligned, never a silent exception.
/// </summary>
public sealed class LibraryNormTests
{
    /// <param name="Item">The item in the assistant's tools: <c>search_{Item}s</c>, <c>get_{Item}</c>…</param>
    /// <param name="Entity">The domain type of an item.</param>
    /// <param name="Labels">What <c>list_{Item}_…</c> lists: genres or categories.</param>
    /// <param name="Verbs">The tools that change its state and rate it, in the domain's words.</param>
    /// <param name="Pending">Tools of the norm it does not have yet.</param>
    public sealed record Library(string Module, string Item, string Entity, string Labels, string Volume, string[] Verbs, string[] Pending)
    {
        public override string ToString() => Module;
    }

    private static readonly Library[] All =
    [
        new("Games", "board_game", "BoardGame", "categories", "lifeos_game_images", ["set_board_game_state", "rate_board_game"], []),
        new("VideoGames", "video_game", "VideoGame", "genres", "lifeos_video_game_images", ["set_video_game_state", "rate_video_game"], []),
        new("Reading", "book", "Book", "genres", "lifeos_book_images",
            ["start_book", "finish_book", "stop_book", "set_book_not_wanted", "add_book_reading"],
            ["suggest_book", "accept_book_suggestion", "set_book_image_from_url"]),
        new("Screen", "screen_title", "ScreenTitle", "genres", "lifeos_screen_images",
            ["finish_screen_title", "abandon_screen_title", "set_screen_not_wanted", "add_screen_viewing"],
            ["accept_screen_title_suggestion", "set_screen_title_image_from_url", "list_screen_title_genres"]),
    ];

    private static readonly HashSet<string> Tools = typeof(Program).Assembly.GetTypes()
        .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        .Select(m => m.GetCustomAttribute<McpServerToolAttribute>()?.Name).OfType<string>().ToHashSet();

    public static TheoryData<Library> Libraries => new(All);

    private static string[] Expected(Library l) =>
    [
        $"search_{l.Item}s", $"get_{l.Item}", $"create_{l.Item}", $"update_{l.Item}", $"suggest_{l.Item}", $"accept_{l.Item}_suggestion",
        $"set_{l.Item}_image_from_url", $"list_{l.Item}_{l.Labels}", .. l.Verbs,
    ];

    [Theory]
    [MemberData(nameof(Libraries))]
    public void The_assistant_finds_the_same_tools_in_every_library(Library library)
    {
        Assert.Equal(library.Pending.Order(), Expected(library).Where(name => !Tools.Contains(name)).Order());
        Assert.DoesNotContain($"delete_{library.Item}", Tools);
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void Its_pictures_have_their_named_volume(Library library) =>
        Assert.Contains(StorageVolumes.All, volume => volume.VolumeName == library.Volume);

    [Theory]
    [MemberData(nameof(Libraries))]
    public void It_publishes_a_read_contract_with_its_pending_suggestions(Library library)
    {
        if (library.Pending.Contains($"suggest_{library.Item}")) return;
        var contract = typeof(LifeOS.Application.Households.ResolveHouseholdForUserQuery).Assembly
            .GetType($"LifeOS.Application.{library.Module}.Contracts.{library.Module}ReadContract");
        Assert.NotNull(contract?.GetMethod("SuggestionCountAsync"));
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void A_suggestion_is_an_item_with_its_day_and_reason(Library library)
    {
        if (library.Pending.Contains($"suggest_{library.Item}")) return;
        var entity = typeof(Entity).Assembly.GetType($"LifeOS.Domain.{library.Module}.{library.Entity}");
        Assert.NotNull(entity);
        foreach (var property in (string[])["SuggestedOn", "SuggestionReason", "NotWantedReason", "ImagePath"])
            Assert.NotNull(entity.GetProperty(property));
        Assert.NotNull(entity.GetMethod("Suggest"));
        Assert.NotNull(entity.GetMethod("AcceptSuggestion"));
    }

    [Fact]
    public void Every_module_with_suggestions_to_accept_is_a_library_of_the_norm()
    {
        var others = new HashSet<string> { "accept_recipe_suggestion" };
        var unknown = Tools.Where(name => name.StartsWith("accept_", StringComparison.Ordinal) && name.EndsWith("_suggestion", StringComparison.Ordinal))
            .Where(name => !others.Contains(name) && !All.Any(l => name == $"accept_{l.Item}_suggestion")).ToList();
        // Renamed when films and series are aligned.
        Assert.Equal(["accept_screen_suggestion"], unknown);
    }
}
