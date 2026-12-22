using LifeOS.Api.Authentication;
using LifeOS.Application.Households;
using LifeOS.Domain.Households;
using ModelContextProtocol;

namespace LifeOS.Api.Assistant;

/// <summary>
/// The tools by which Claude proposes or suggests are refused when their usage is switched off (ADR 0044);
/// reading and writing at the user's request stay possible.
/// </summary>
public static class AssistantUsages
{
    private static readonly IReadOnlyDictionary<string, string[]> Needed = new Dictionary<string, string[]>
    {
        ["propose_meals"] = [Usages.Planning, Usages.Food],
        ["propose_sport_sessions"] = [Usages.Planning, Usages.Sport],
        ["propose_exercises"] = [Usages.Sport],
        ["suggest_recipe"] = [Usages.Food],
        ["suggest_screen_title"] = [Usages.Screen],
        ["suggest_book"] = [Usages.Reading],
        ["suggest_board_game"] = [Usages.Games],
        ["suggest_video_game"] = [Usages.VideoGames],
    };

    public static IReadOnlyCollection<string> GuardedTools => (IReadOnlyCollection<string>)Needed.Keys;

    public static async Task CheckAsync(IServiceProvider services, string? tool, CancellationToken ct)
    {
        if (tool is null || !Needed.TryGetValue(tool, out var usages)) return;
        var user = services.GetRequiredService<IHttpContextAccessor>().HttpContext?.User;
        if (user is null || !user.TryGetUserId(out var userId)) return;
        var off = await services.GetRequiredService<AccountUsages>().OffAsync(userId, ct);
        if (usages.Any(off.Contains))
            throw new McpException("L'utilisateur a désactivé cet usage (Paramètres › Usages) : n'y propose rien tant qu'il ne l'a pas réactivé.");
    }
}
