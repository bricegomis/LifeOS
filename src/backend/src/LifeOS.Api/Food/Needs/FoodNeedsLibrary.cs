using System.ComponentModel.DataAnnotations;
using LifeOS.Application.Food;
using LifeOS.Domain.Food.Needs;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Food.Needs;

public sealed record NeedEntryDto(Guid Id, string Kind, DateOnly Date, Guid? FoodId, string? FoodName, bool FoodArchived,
    string? What, string? Portion, string? Verdict, string? Note, string? FromStep, string? ToStep);

public sealed record NeedRuleDto(Guid Id, Guid ProfileId, string Subject, string Level, string? Detail, string? Step,
    DateOnly? StepSince, int TrialsOfStep, int GoodOfStep, int MildOfStep, int BadOfStep, List<NeedEntryDto> Journal);

public sealed record ProfileNeedsDto(Guid ProfileId, string ProfileName, string? Notes, List<NeedRuleDto> Rules);

public sealed record KitchenEquipmentDto(Guid Id, string Name, bool Has, string? Detail);

public sealed record FoodNeedsDto(List<ProfileNeedsDto> Profiles, List<KitchenEquipmentDto> Equipment, string? Habits);

/// <summary>A trial with a food, for the food page: every profile and every need.</summary>
public sealed record FoodTrialDto(Guid Id, Guid RuleId, string RuleSubject, Guid ProfileId, string ProfileName, DateOnly Date,
    string? What, string? Portion, string Verdict, string? Note);

public sealed record NeedRuleCreateRequest(
    Guid ProfileId,
    [property: Required, StringLength(NeedRule.MaxSubjectLength)] string Subject,
    [property: Required, StringLength(12)] string Level,
    [property: StringLength(NeedRule.MaxDetailLength)] string? Detail = null,
    [property: StringLength(NeedRule.MaxStepLength)] string? Step = null);

public sealed record NeedRuleRequest(
    [property: Required, StringLength(NeedRule.MaxSubjectLength)] string Subject,
    [property: Required, StringLength(12)] string Level,
    [property: StringLength(NeedRule.MaxDetailLength)] string? Detail = null,
    [property: StringLength(NeedRule.MaxStepLength)] string? Step = null);

public sealed record NeedStepRequest([property: Required, StringLength(NeedRule.MaxStepLength)] string Step);

public sealed record NeedTrialRequest(
    DateOnly? Date,
    Guid? FoodId,
    [property: StringLength(NeedEntry.MaxWhatLength)] string? What,
    [property: StringLength(NeedEntry.MaxPortionLength)] string? Portion,
    [property: Required, StringLength(4)] string Verdict,
    [property: StringLength(NeedEntry.MaxNoteLength)] string? Note = null);

public sealed record NeedsTextRequest([property: StringLength(FoodNeedsNote.MaxTextLength)] string? Text);

public sealed record KitchenEquipmentRequest(
    [property: Required, StringLength(KitchenEquipment.MaxNameLength)] string Name,
    bool Has,
    [property: StringLength(KitchenEquipment.MaxDetailLength)] string? Detail = null);

/// <summary>
/// The food needs page (ADR 0030), shared by the endpoints and the assistant tools: needs per household profile with their
/// reintroduction journal, notes, kitchen equipment and cooking habits. Plain DbContext access on the Food module's tables,
/// rules in <see cref="NeedRule"/>; every query is scoped to one household.
/// </summary>
public sealed class FoodNeedsLibrary(LifeOSDbContext db, TimeProvider clock)
{
    private DateOnly Today => FoodClock.Today(clock);

    public async Task<FoodNeedsDto> ReadAsync(Guid householdId, CancellationToken ct)
    {
        var profiles = await db.MemberProfiles.AsNoTracking().Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => new { p.Id, p.DisplayName }).ToListAsync(ct);
        var rules = await db.NeedRules.AsNoTracking().Where(r => r.HouseholdId == householdId).ToListAsync(ct);
        var notes = await db.FoodNeedsNotes.AsNoTracking().Where(n => n.HouseholdId == householdId).ToListAsync(ct);
        var equipment = await db.KitchenEquipment.AsNoTracking().Where(e => e.HouseholdId == householdId)
            .OrderByDescending(e => e.Has).ThenBy(e => e.Name).ToListAsync(ct);
        var foods = await FoodNamesAsync(householdId, rules, ct);
        return new FoodNeedsDto(
            profiles.Select(p => new ProfileNeedsDto(p.Id, p.DisplayName,
                notes.SingleOrDefault(n => n.MemberProfileId == p.Id)?.Text,
                rules.Where(r => r.MemberProfileId == p.Id).OrderBy(r => LevelOrder(r.Level))
                    .ThenBy(r => r.Subject, StringComparer.Create(new("fr-FR"), true))
                    .Select(r => ToDto(r, foods)).ToList())).ToList(),
            equipment.Select(ToDto).ToList(),
            notes.SingleOrDefault(n => n.MemberProfileId is null)?.Text);
    }

    public async Task<NeedRuleDto?> FindRuleAsync(Guid householdId, Guid ruleId, CancellationToken ct) =>
        await db.NeedRules.AsNoTracking().SingleOrDefaultAsync(r => r.Id == ruleId && r.HouseholdId == householdId, ct) is { } rule
            ? ToDto(rule, await FoodNamesAsync(householdId, [rule], ct)) : null;

    /// <summary>The trials made with one food, newest first; null when the food is not in the household.</summary>
    public async Task<List<FoodTrialDto>?> TrialsOfFoodAsync(Guid householdId, Guid foodId, CancellationToken ct)
    {
        if (!await db.FoodItems.AnyAsync(f => f.Id == foodId && f.HouseholdId == householdId, ct)) return null;
        var rules = await db.NeedRules.AsNoTracking()
            .Where(r => r.HouseholdId == householdId && r.Entries.Any(e => e.FoodItemId == foodId)).ToListAsync(ct);
        var names = await db.MemberProfiles.AsNoTracking().Where(p => p.HouseholdId == householdId)
            .ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        return rules.SelectMany(r => r.Entries.Where(e => e.Kind == NeedEntry.TrialKind && e.FoodItemId == foodId)
                .Select(e => new FoodTrialDto(e.Id, r.Id, r.Subject, r.MemberProfileId, names.GetValueOrDefault(r.MemberProfileId, ""),
                    e.Date, e.What, e.Portion, e.Verdict!, e.Note)))
            .OrderByDescending(t => t.Date).ThenBy(t => t.ProfileName).ToList();
    }

    public async Task<NeedRuleDto> CreateRuleAsync(Guid householdId, NeedRuleCreateRequest request, CancellationToken ct)
    {
        await CheckProfileAsync(householdId, request.ProfileId, ct);
        var rule = NeedRule.Create(householdId, request.ProfileId, request.Subject, request.Level, request.Detail, request.Step, Today);
        db.NeedRules.Add(rule);
        await db.SaveChangesAsync(ct);
        return ToDto(rule, []);
    }

    public Task<NeedRuleDto?> UpdateRuleAsync(Guid householdId, Guid ruleId, NeedRuleRequest request, CancellationToken ct) =>
        ChangeRuleAsync(householdId, ruleId, rule => rule.Update(request.Subject, request.Level, request.Detail, request.Step, Today), ct);

    public Task<NeedRuleDto?> ChangeStepAsync(Guid householdId, Guid ruleId, string step, CancellationToken ct) =>
        ChangeRuleAsync(householdId, ruleId, rule => rule.ChangeStep(step, Today), ct);

    public async Task<NeedRuleDto?> AddTrialAsync(Guid householdId, Guid ruleId, NeedTrialRequest request, CancellationToken ct)
    {
        await CheckFoodAsync(householdId, request.FoodId, null, ct);
        return await ChangeRuleAsync(householdId, ruleId, rule => rule.AddTrial(request.Date ?? Today, request.FoodId, request.What,
            request.Portion, request.Verdict, request.Note), ct);
    }

    public async Task<NeedRuleDto?> UpdateTrialAsync(Guid householdId, Guid ruleId, Guid entryId, NeedTrialRequest request,
        CancellationToken ct)
    {
        var rule = await FindTrackedAsync(householdId, ruleId, ct);
        if (rule is null) return null;
        await CheckFoodAsync(householdId, request.FoodId, rule.FindEntry(entryId)?.FoodItemId, ct);
        rule.UpdateTrial(entryId, request.Date ?? Today, request.FoodId, request.What, request.Portion, request.Verdict, request.Note);
        await db.SaveChangesAsync(ct);
        return ToDto(rule, await FoodNamesAsync(householdId, [rule], ct));
    }

    public Task<NeedRuleDto?> RemoveEntryAsync(Guid householdId, Guid ruleId, Guid entryId, CancellationToken ct) =>
        ChangeRuleAsync(householdId, ruleId, rule => rule.RemoveEntry(entryId), ct);

    public async Task<bool> DeleteRuleAsync(Guid householdId, Guid ruleId, CancellationToken ct)
    {
        var rule = await FindTrackedAsync(householdId, ruleId, ct);
        if (rule is null) return false;
        db.NeedRules.Remove(rule);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Sets the notes of a profile (null or empty clears them); false when the profile is not in the household.</summary>
    public async Task<bool> SetProfileNotesAsync(Guid householdId, Guid profileId, string? text, CancellationToken ct)
    {
        if (!await db.MemberProfiles.AnyAsync(p => p.Id == profileId && p.HouseholdId == householdId, ct)) return false;
        await SetNoteAsync(householdId, profileId, text, ct);
        return true;
    }

    /// <summary>Sets the household's cooking habits (null or empty clears them).</summary>
    public Task SetHabitsAsync(Guid householdId, string? text, CancellationToken ct) => SetNoteAsync(householdId, null, text, ct);

    public async Task<KitchenEquipmentDto> CreateEquipmentAsync(Guid householdId, KitchenEquipmentRequest request, CancellationToken ct)
    {
        var equipment = KitchenEquipment.Create(householdId, request.Name, request.Has, request.Detail);
        db.KitchenEquipment.Add(equipment);
        await db.SaveChangesAsync(ct);
        return ToDto(equipment);
    }

    public async Task<KitchenEquipmentDto?> UpdateEquipmentAsync(Guid householdId, Guid id, KitchenEquipmentRequest request,
        CancellationToken ct)
    {
        var equipment = await db.KitchenEquipment.SingleOrDefaultAsync(e => e.Id == id && e.HouseholdId == householdId, ct);
        if (equipment is null) return null;
        equipment.Update(request.Name, request.Has, request.Detail);
        await db.SaveChangesAsync(ct);
        return ToDto(equipment);
    }

    public async Task<bool> DeleteEquipmentAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var equipment = await db.KitchenEquipment.SingleOrDefaultAsync(e => e.Id == id && e.HouseholdId == householdId, ct);
        if (equipment is null) return false;
        db.KitchenEquipment.Remove(equipment);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<NeedRuleDto?> ChangeRuleAsync(Guid householdId, Guid ruleId, Action<NeedRule> change, CancellationToken ct)
    {
        var rule = await FindTrackedAsync(householdId, ruleId, ct);
        if (rule is null) return null;
        change(rule);
        await db.SaveChangesAsync(ct);
        return ToDto(rule, await FoodNamesAsync(householdId, [rule], ct));
    }

    private Task<NeedRule?> FindTrackedAsync(Guid householdId, Guid ruleId, CancellationToken ct) =>
        db.NeedRules.SingleOrDefaultAsync(r => r.Id == ruleId && r.HouseholdId == householdId, ct);

    private async Task SetNoteAsync(Guid householdId, Guid? profileId, string? text, CancellationToken ct)
    {
        var note = await db.FoodNeedsNotes.SingleOrDefaultAsync(n => n.HouseholdId == householdId && n.MemberProfileId == profileId, ct);
        if (string.IsNullOrWhiteSpace(text))
        {
            if (note is not null) db.FoodNeedsNotes.Remove(note);
        }
        else if (note is null) db.FoodNeedsNotes.Add(FoodNeedsNote.Create(householdId, profileId, text));
        else note.Update(text);
        await db.SaveChangesAsync(ct);
    }

    private async Task CheckProfileAsync(Guid householdId, Guid profileId, CancellationToken ct)
    {
        if (!await db.MemberProfiles.AnyAsync(p => p.Id == profileId && p.HouseholdId == householdId, ct))
            throw new ArgumentException("Ce profil n'est pas dans le foyer.");
    }

    /// <summary>A trial's food is an active food of the household; a trial keeps its food once archived.</summary>
    private async Task CheckFoodAsync(Guid householdId, Guid? foodId, Guid? current, CancellationToken ct)
    {
        if (foodId is null || foodId == Guid.Empty || foodId == current) return;
        if (!await db.FoodItems.AnyAsync(f => f.Id == foodId && f.HouseholdId == householdId && !f.IsArchived, ct))
            throw new ArgumentException("L'aliment testé doit être un aliment actif de la bibliothèque du foyer.");
    }

    private sealed record FoodName(string Name, bool Archived);

    private async Task<Dictionary<Guid, FoodName>> FoodNamesAsync(Guid householdId, IEnumerable<NeedRule> rules, CancellationToken ct)
    {
        var ids = rules.SelectMany(r => r.Entries).Where(e => e.FoodItemId is not null).Select(e => e.FoodItemId!.Value).Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.FoodItems.AsNoTracking().Where(f => f.HouseholdId == householdId && ids.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => new FoodName(f.Name, f.IsArchived), ct);
    }

    private static int LevelOrder(string level) => NeedRule.Levels.Keys.ToList().IndexOf(level);

    private static NeedRuleDto ToDto(NeedRule rule, Dictionary<Guid, FoodName> foods)
    {
        var ofStep = rule.TrialsOfCurrentStep().ToList();
        return new NeedRuleDto(rule.Id, rule.MemberProfileId, rule.Subject, rule.Level, rule.Detail,
            rule.Level == "reintroduce" ? rule.Step : null, rule.Level == "reintroduce" ? rule.StepSince : null,
            ofStep.Count, ofStep.Count(e => e.Verdict == "good"), ofStep.Count(e => e.Verdict == "mild"), ofStep.Count(e => e.Verdict == "bad"),
            rule.Journal().Select(e =>
            {
                var food = e.FoodItemId is { } id ? foods.GetValueOrDefault(id) : null;
                return new NeedEntryDto(e.Id, e.Kind, e.Date, e.FoodItemId, food?.Name, food?.Archived ?? false, e.What, e.Portion,
                    e.Verdict, e.Note, e.FromStep, e.ToStep);
            }).ToList());
    }

    private static KitchenEquipmentDto ToDto(KitchenEquipment e) => new(e.Id, e.Name, e.Has, e.Detail);
}
