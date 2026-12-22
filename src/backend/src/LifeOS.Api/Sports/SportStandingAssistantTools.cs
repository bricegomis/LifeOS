using System.ComponentModel;
using LifeOS.Api.Assistant;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Sports;

/// <summary>« Où j'en suis » for the assistant (ADR 0043), through the same library as the endpoints.</summary>
[McpServerToolType]
public sealed class SportStandingAssistantTools
{
    [McpServerTool(Name = "get_sport_standing", ReadOnly = true, Title = "Où j'en suis")]
    [Description("Où en est un profil, calculé depuis ses séances : temps couru sans arrêt (un arrêt = stopDays jours ou plus sans courir) avec " +
        "le record et les paliers, distances déjà courues et part des Français qui l'ont fait, prochaine sortie longue au plus (+10 % de la plus " +
        "longue des 30 derniers jours, un repère et non une garantie), arrêts avec leur raison et la sortie inhabituelle qui a précédé (un " +
        "indice, pas une cause), VO2max située par sexe et âge, temps de sport par semaine et par discipline, sources des chiffres. " +
        "weeks = true ajoute les kilomètres par semaine sur deux ans et les minutes par semaine sur six mois.")]
    public static async Task<SportStandingDto> GetSportStanding(IHttpContextAccessor accessor, SportStandingLibrary standing, bool weeks = false,
        [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var result = await standing.GetAsync(household.HouseholdId, profileId, ct);
        return weeks ? result : result with { Running = result.Running with { Weeks = [] }, Activity = result.Activity with { Weeks = [] } };
    }

    [McpServerTool(Name = "set_running_stop_reason", Idempotent = true, Title = "Raison d'un arrêt de course")]
    [Description("Note la raison d'un arrêt de course donnée par l'utilisateur ; ne la devinez pas. Raisons : injury (Blessure), illness (Maladie), " +
        "holiday (Vacances), other (Autre) ; sans raison, l'efface.")]
    public static async Task<RunningStopDto> SetRunningStopReason(IHttpContextAccessor accessor, SportStandingLibrary standing,
        [Description("lastRunOn de l'arrêt (get_sport_standing) : jour de la dernière course avant l'arrêt, aaaa-MM-jj.")] DateOnly lastRunOn,
        string? reason = null, [Description(SportAssistantTools.ProfileHelp)] Guid? profileId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await standing.SetStopReasonAsync(household.HouseholdId, profileId, lastRunOn, reason, ct)).OrNotFound("Arrêt");
    }
}
