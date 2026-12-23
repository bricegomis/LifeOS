using System.ComponentModel;
using LifeOS.Api.Assistant;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Reminders;

/// <summary>
/// Notification tool for the assistant (ADR 0034): Claude's messages, for instance its evening check of tomorrow from Google
/// Agenda. The API only relays them to the account's bell and devices; it calls no AI provider and no calendar.
/// </summary>
[McpServerToolType]
public sealed class ReminderAssistantTools
{
    [McpServerTool(Name = "send_notification", Title = "Envoyer une notification")]
    [Description("Envoie une notification au compte connecté : gardée 30 jours dans la cloche de LifeOS et poussée sur ses appareils " +
        "abonnés. Au plus 5 par jour ; refusée si l'utilisateur a coupé « Messages de Claude ». Usage prévu : le point du soir sur " +
        "demain (ce qu'il faut préparer, d'après l'agenda). Un message court et utile, pas un résumé de ce que LifeOS envoie déjà.")]
    public static async Task<NotificationDto> SendNotification(IHttpContextAccessor accessor, ReminderLibrary library,
        [Description("Titre court (120 caractères au plus), par exemple « Demain : bureau et CrossFit ».")] string title,
        [Description("Texte (1000 caractères au plus) ; un retour à la ligne par point.")] string text,
        [Description("Page de l'app à ouvrir, par exemple /tasks, /sports ou /today (par défaut).")] string? page = null,
        CancellationToken ct = default) =>
        await library.ClaudeMessageAsync(await AssistantRequest.HouseholdAsync(accessor), title, text, page, ct);
}
