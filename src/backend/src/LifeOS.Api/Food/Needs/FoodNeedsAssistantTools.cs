using System.ComponentModel;
using LifeOS.Api.Assistant;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Food.Needs;

/// <summary>Food needs tools for the assistant (ADR 0030): same code as the endpoints, through <see cref="FoodNeedsLibrary"/>.</summary>
[McpServerToolType]
public sealed class FoodNeedsAssistantTools
{
    private const string LevelHelp =
        "level : avoid (Éviter : n'en mettre que si l'utilisateur le demande), limit (Limiter : en petite quantité, la " +
        "précision dit combien ou quoi préférer) ou reintroduce (Réintroduire : en remettre peu à peu, au palier actuel).";

    [McpServerTool(Name = "get_food_needs", ReadOnly = true, Title = "Besoins alimentaires du foyer")]
    [Description("Renvoie la page Besoins de l'Alimentation : pour chaque profil du foyer, ses besoins (sujet, niveau, " +
        "précision ; pour une réintroduction, le palier actuel, le bilan des essais de ce palier et le journal des essais " +
        "et des changements de palier), ses notes (goûts, aliments pas aimés) ; et la cuisine du foyer : matériel (has = " +
        "true : le foyer l'a ; false : il ne l'a pas, n'écrivez pas d'étape qui en a besoin) et habitudes. À lire avant de " +
        "suggérer, de créer ou de planifier une recette, et avant de proposer le palier suivant d'une réintroduction.")]
    public static async Task<FoodNeedsDto> GetFoodNeeds(IHttpContextAccessor accessor, FoodNeedsLibrary needs, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await needs.ReadAsync(household.HouseholdId, ct);
    }

    [McpServerTool(Name = "save_food_need", Title = "Ajouter ou modifier un besoin")]
    [Description("Crée un besoin pour un profil du foyer (sans needId) ou modifie un besoin existant (avec needId : sujet, " +
        "niveau et précision remplacés). " + LevelHelp + " Un besoin à réintroduire demande un palier actuel (portion et " +
        "rythme, par exemple « lentilles corail, 40 g crues par repas, 2 fois par semaine ») ; pour changer le palier d'un " +
        "besoin existant, utilisez change_reintroduction_step. Montrez d'abord ce qui va changer.")]
    public static async Task<NeedRuleDto> SaveFoodNeed(IHttpContextAccessor accessor, FoodNeedsLibrary needs,
        [Description("Sujet libre : « Gluten », « Caséine A1 (lait de vache) », « Légumineuses »…")] string subject,
        [Description("avoid, limit ou reintroduce.")] string level,
        [Description("Profil concerné (get_household) ; obligatoire pour un nouveau besoin.")] Guid? profileId = null,
        [Description("Besoin à modifier ; vide pour en créer un.")] Guid? needId = null,
        [Description("Précision facultative : « préférer chèvre et brebis ».")] string? detail = null,
        [Description("Palier actuel, pour un besoin qui devient à réintroduire.")] string? step = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        if (needId is { } id)
            return (await needs.UpdateRuleAsync(household.HouseholdId, id,
                AssistantRequest.Validated(new NeedRuleRequest(subject, level, detail, step)), ct)).OrNotFound("Besoin");
        if (profileId is not { } profile) throw new ArgumentException("Donnez le profil du nouveau besoin.");
        return await needs.CreateRuleAsync(household.HouseholdId,
            AssistantRequest.Validated(new NeedRuleCreateRequest(profile, subject, level, detail, step)), ct);
    }

    [McpServerTool(Name = "delete_food_need", Destructive = true, Title = "Supprimer un besoin")]
    [Description("Supprime un besoin et tout son journal d'essais. Demandez confirmation à l'utilisateur avant ; une " +
        "réintroduction finie passe plutôt au niveau limit.")]
    public static async Task<string> DeleteFoodNeed(IHttpContextAccessor accessor, FoodNeedsLibrary needs, Guid needId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await needs.DeleteRuleAsync(household.HouseholdId, needId, ct) ? "Besoin supprimé." : throw AssistantRequest.NotFound("Besoin");
    }

    [McpServerTool(Name = "change_reintroduction_step", Title = "Changer de palier")]
    [Description("Remplace le palier actuel d'un besoin à réintroduire ; l'ancien reste dans le journal. Proposez le palier " +
        "suivant d'après les essais (get_food_needs) et ne le changez qu'avec l'accord de l'utilisateur.")]
    public static async Task<NeedRuleDto> ChangeReintroductionStep(IHttpContextAccessor accessor, FoodNeedsLibrary needs, Guid needId,
        [Description("Nouveau palier : portion et rythme.")] string step, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        AssistantRequest.Validated(new NeedStepRequest(step));
        return (await needs.ChangeStepAsync(household.HouseholdId, needId, step, ct)).OrNotFound("Besoin");
    }

    [McpServerTool(Name = "log_reintroduction_trial", Title = "Noter un essai de réintroduction")]
    [Description("Note un essai sur un besoin à réintroduire (« j'ai mangé 40 g de lentilles corail ce midi, ça a bien " +
        "passé »). Reliez l'aliment testé : cherchez-le dans la bibliothèque (search_foods) et passez son foodId ; ne " +
        "créez jamais un aliment pour l'occasion. Sans aliment (plat mélangé, aliment absent), décrivez le plat dans what. " +
        "verdict : good (Bien passé), mild (Gêne légère) ou bad (Mal passé). Sans entryId l'essai est ajouté ; avec, il " +
        "est remplacé.")]
    public static async Task<NeedRuleDto> LogReintroductionTrial(IHttpContextAccessor accessor, FoodNeedsLibrary needs, Guid needId,
        [Description("good, mild ou bad.")] string verdict,
        [Description("Aliment testé, un aliment actif du foyer.")] Guid? foodId = null,
        [Description("Plat ou précision : « dhal », « soupe » ; obligatoire sans aliment.")] string? what = null,
        [Description("Portion : « 40 g crues ».")] string? portion = null,
        [Description("Jour de l'essai (AAAA-MM-JJ) ; aujourd'hui par défaut.")] DateOnly? date = null,
        [Description("Note : « ballonnements le soir ».")] string? note = null,
        [Description("Essai à remplacer ; vide pour en ajouter un.")] Guid? entryId = null,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new NeedTrialRequest(date, foodId, what, portion, verdict, note));
        return (entryId is { } entry
            ? await needs.UpdateTrialAsync(household.HouseholdId, needId, entry, request, ct)
            : await needs.AddTrialAsync(household.HouseholdId, needId, request, ct)).OrNotFound("Besoin");
    }

    [McpServerTool(Name = "remove_reintroduction_entry", Destructive = true, Title = "Retirer une ligne du journal")]
    [Description("Retire un essai ou un changement de palier du journal d'un besoin. Demandez confirmation avant.")]
    public static async Task<NeedRuleDto> RemoveReintroductionEntry(IHttpContextAccessor accessor, FoodNeedsLibrary needs, Guid needId,
        Guid entryId, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return (await needs.RemoveEntryAsync(household.HouseholdId, needId, entryId, ct)).OrNotFound("Besoin");
    }

    [McpServerTool(Name = "set_food_needs_notes", Idempotent = true, Title = "Notes d'un profil")]
    [Description("Remplace les notes alimentaires d'un profil (goûts, aliments pas aimés, contexte) ; vide les efface. " +
        "Relisez-les d'abord avec get_food_needs pour garder ce qui doit rester.")]
    public static async Task<string> SetFoodNeedsNotes(IHttpContextAccessor accessor, FoodNeedsLibrary needs, Guid profileId,
        string? text, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        AssistantRequest.Validated(new NeedsTextRequest(text));
        return await needs.SetProfileNotesAsync(household.HouseholdId, profileId, text, ct)
            ? "Notes enregistrées." : throw AssistantRequest.NotFound("Profil");
    }

    [McpServerTool(Name = "set_kitchen_habits", Idempotent = true, Title = "Habitudes de cuisine du foyer")]
    [Description("Remplace les habitudes de cuisine du foyer (« je cuisine en lot le dimanche », « 30 minutes au plus en " +
        "semaine ») ; vide les efface. Relisez-les d'abord avec get_food_needs.")]
    public static async Task<string> SetKitchenHabits(IHttpContextAccessor accessor, FoodNeedsLibrary needs, string? text,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        AssistantRequest.Validated(new NeedsTextRequest(text));
        await needs.SetHabitsAsync(household.HouseholdId, text, ct);
        return "Habitudes enregistrées.";
    }

    [McpServerTool(Name = "save_kitchen_equipment", Title = "Ajouter ou modifier du matériel")]
    [Description("Ajoute (sans equipmentId) ou modifie un matériel de cuisine du foyer : nom, has (true : le foyer l'a, " +
        "false : il ne l'a pas, par exemple « Micro-ondes »), précision (« chauffe par le bas »). Un nom par matériel.")]
    public static async Task<KitchenEquipmentDto> SaveKitchenEquipment(IHttpContextAccessor accessor, FoodNeedsLibrary needs,
        string name, bool has, string? detail = null, Guid? equipmentId = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var request = AssistantRequest.Validated(new KitchenEquipmentRequest(name, has, detail));
        return equipmentId is { } id
            ? (await needs.UpdateEquipmentAsync(household.HouseholdId, id, request, ct)).OrNotFound("Matériel")
            : await needs.CreateEquipmentAsync(household.HouseholdId, request, ct);
    }

    [McpServerTool(Name = "delete_kitchen_equipment", Destructive = true, Title = "Retirer du matériel")]
    [Description("Retire un matériel de la liste. Demandez confirmation avant ; un matériel qu'on n'a plus passe plutôt à has = false.")]
    public static async Task<string> DeleteKitchenEquipment(IHttpContextAccessor accessor, FoodNeedsLibrary needs, Guid equipmentId,
        CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        return await needs.DeleteEquipmentAsync(household.HouseholdId, equipmentId, ct)
            ? "Matériel retiré." : throw AssistantRequest.NotFound("Matériel");
    }
}
