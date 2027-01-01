using LifeOS.Domain.Budget;
using LifeOS.Domain.Reminders;
using LifeOS.Domain.Food.Foods;
using LifeOS.Domain.Food.Meals;
using LifeOS.Domain.Food.Needs;
using LifeOS.Domain.Food.Products;
using LifeOS.Domain.Food.Receipts;
using LifeOS.Domain.Food.Recipes;
using LifeOS.Domain.Food.Reviews;
using LifeOS.Domain.Food.Stores;
using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using LifeOS.Domain.Health;
using LifeOS.Domain.Reading;
using LifeOS.Domain.Notes;
using LifeOS.Domain.Games;
using LifeOS.Domain.VideoGames;
using LifeOS.Domain.Planning;
using LifeOS.Domain.Screen;
using LifeOS.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Persistence;

/// <summary>
/// Single EF Core context of the modular monolith. Each module owns its sets and its
/// configurations (<c>Infrastructure/&lt;Module&gt;</c>); a module only queries its own sets
/// and the household core.
/// </summary>
public sealed class LifeOSDbContext(DbContextOptions<LifeOSDbContext> options) : DbContext(options)
{
    // Household core
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
    public DbSet<Household> Households => Set<Household>();
    public DbSet<HouseholdMember> HouseholdMembers => Set<HouseholdMember>();
    public DbSet<MemberProfile> MemberProfiles => Set<MemberProfile>();
    public DbSet<ImportToken> ImportTokens => Set<ImportToken>();
    public DbSet<GarminLink> GarminLinks => Set<GarminLink>();

    // Food module
    public DbSet<FoodItem> FoodItems => Set<FoodItem>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<FoodReview> FoodReviews => Set<FoodReview>();
    public DbSet<RecipeReview> RecipeReviews => Set<RecipeReview>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<NeedRule> NeedRules => Set<NeedRule>();
    public DbSet<KitchenEquipment> KitchenEquipment => Set<KitchenEquipment>();
    public DbSet<FoodNeedsNote> FoodNeedsNotes => Set<FoodNeedsNote>();
    public DbSet<MealContent> MealContents => Set<MealContent>();
    public DbSet<MealDish> MealDishes => Set<MealDish>();

    // Sports module
    public DbSet<SportTemplate> SportTemplates => Set<SportTemplate>();
    public DbSet<SportSession> SportSessions => Set<SportSession>();
    public DbSet<WeeklyGoal> WeeklyGoals => Set<WeeklyGoal>();
    public DbSet<SportGuidelines> SportGuidelines => Set<SportGuidelines>();
    public DbSet<DailyChallenge> DailyChallenges => Set<DailyChallenge>();
    public DbSet<ChallengePause> ChallengePauses => Set<ChallengePause>();
    public DbSet<ChallengeEntry> ChallengeEntries => Set<ChallengeEntry>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<Routine> Routines => Set<Routine>();
    public DbSet<ExerciseFavorite> ExerciseFavorites => Set<ExerciseFavorite>();
    public DbSet<ExerciseProposal> ExerciseProposals => Set<ExerciseProposal>();
    public DbSet<ExerciseCompletion> ExerciseCompletions => Set<ExerciseCompletion>();
    public DbSet<RoutineSession> RoutineSessions => Set<RoutineSession>();
    public DbSet<Vo2MaxMeasure> Vo2MaxMeasures => Set<Vo2MaxMeasure>();
    public DbSet<RunningStopReason> RunningStopReasons => Set<RunningStopReason>();

    // Tasks module (ADR 0017)
    public DbSet<Todo> Todos => Set<Todo>();
    public DbSet<TaskRoutine> TaskRoutines => Set<TaskRoutine>();
    public DbSet<TaskProject> TaskProjects => Set<TaskProject>();
    public DbSet<Bag> Bags => Set<Bag>();

    // Notes module (ADR 0046): private per account
    public DbSet<NotePage> NotePages => Set<NotePage>();
    public DbSet<NoteLink> NoteLinks => Set<NoteLink>();
    public DbSet<NoteFile> NoteFiles => Set<NoteFile>();

    // Health module (ADR 0018): private per account and profile
    public DbSet<Supplement> Supplements => Set<Supplement>();
    public DbSet<SymptomType> SymptomTypes => Set<SymptomType>();
    public DbSet<SymptomEntry> SymptomEntries => Set<SymptomEntry>();
    public DbSet<CalmDay> CalmDays => Set<CalmDay>();
    public DbSet<Marker> Markers => Set<Marker>();
    public DbSet<Analysis> Analyses => Set<Analysis>();
    public DbSet<MeasureType> MeasureTypes => Set<MeasureType>();
    public DbSet<Measurement> Measurements => Set<Measurement>();
    public DbSet<HealthDocument> HealthDocuments => Set<HealthDocument>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<DailyWellness> DailyWellness => Set<DailyWellness>();
    public DbSet<GeneticVariant> GeneticVariants => Set<GeneticVariant>();
    public DbSet<GenotypeSource> GenotypeSources => Set<GenotypeSource>();

    // Reading module (ADR 0022)
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookSeries> Series => Set<BookSeries>();

    // Films and series module (ADR 0025)
    public DbSet<ScreenTitle> ScreenTitles => Set<ScreenTitle>();
    public DbSet<BoardGame> BoardGames => Set<BoardGame>();
    public DbSet<VideoGame> VideoGames => Set<VideoGame>();

    // Planning module (ADR 0035): planned meals, Claude's proposals, planner rules, workdays (ADR 0039)
    public DbSet<PlannedMeal> PlannedMeals => Set<PlannedMeal>();
    public DbSet<MealProposal> MealProposals => Set<MealProposal>();
    public DbSet<PlannedSession> PlannedSessions => Set<PlannedSession>();
    public DbSet<PlannerRules> PlannerRules => Set<PlannerRules>();
    public DbSet<Workday> Workdays => Set<Workday>();
    public DbSet<WeekReview> WeekReviews => Set<WeekReview>();
    public DbSet<CalendarFeed> CalendarFeeds => Set<CalendarFeed>();
    public DbSet<OutlookConnection> OutlookConnections => Set<OutlookConnection>();
    public DbSet<OutlookEvent> OutlookEvents => Set<OutlookEvent>();

    // Reminders module (ADR 0024): per account, reads published contracts only
    public DbSet<ReminderSettings> ReminderSettings => Set<ReminderSettings>();
    public DbSet<PushDevice> PushDevices => Set<PushDevice>();
    public DbSet<SentNotification> SentNotifications => Set<SentNotification>();
    public DbSet<SeenProposals> SeenProposals => Set<SeenProposals>();

    // Budget module (ADR 0020): private per account, reads published contracts only
    public DbSet<BudgetLine> BudgetLines => Set<BudgetLine>();
    public DbSet<BudgetOperation> BudgetOperations => Set<BudgetOperation>();
    public DbSet<BudgetRule> BudgetRules => Set<BudgetRule>();
    public DbSet<BudgetAccount> BudgetAccounts => Set<BudgetAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LifeOSDbContext).Assembly);
        OpenIddictModel.Configure(modelBuilder);
        LinkModules(modelBuilder);
    }

    /// <summary>
    /// Foreign keys between two modules: neither knows the other (ADR 0009), so the shared context ties them. A note may be
    /// attached to a project of its household (ADR 0046).
    /// </summary>
    private static void LinkModules(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<NotePage>().HasOne<TaskProject>().WithMany().HasForeignKey(p => new { p.ProjectId, p.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).HasConstraintName(NotesForeignKeys.Project).OnDelete(DeleteBehavior.Restrict);
}

public static class NotesForeignKeys
{
    public const string Project = "FK_notes_pages_project";
}
