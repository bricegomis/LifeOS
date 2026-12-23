using LifeOS.Application.Planning;
using LifeOS.Infrastructure.Planning;
using LifeOS.Infrastructure.Files;
using LifeOS.Application.Common.Interfaces;
using LifeOS.Application.Food.Costs;
using LifeOS.Application.Food.Products;
using LifeOS.Application.Food.Receipts;
using LifeOS.Application.Households;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Application.Food.Contracts;
using LifeOS.Application.Health.Contracts;
using LifeOS.Application.Budget.Contracts;
using LifeOS.Infrastructure.Budget;
using LifeOS.Infrastructure.Food;
using LifeOS.Infrastructure.Food.Costs;
using LifeOS.Infrastructure.Food.Files;
using LifeOS.Infrastructure.Food.Products;
using LifeOS.Infrastructure.Food.Receipts;
using LifeOS.Infrastructure.Households;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Sports;
using LifeOS.Infrastructure.Health;
using LifeOS.Infrastructure.Tasks;
using LifeOS.Infrastructure.Reading;
using LifeOS.Application.Reading.Contracts;
using LifeOS.Application.Games;
using LifeOS.Application.Games.Contracts;
using LifeOS.Application.Notes;
using LifeOS.Application.VideoGames;
using LifeOS.Application.VideoGames.Contracts;
using LifeOS.Application.Screen;
using LifeOS.Application.Screen.Contracts;
using LifeOS.Infrastructure.Games;
using LifeOS.Infrastructure.Notes;
using LifeOS.Infrastructure.VideoGames;
using LifeOS.Infrastructure.Food.Meals;
using LifeOS.Infrastructure.Screen;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOS.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the PostgreSQL context, the household core use cases and the file storages.
    /// The connection string is resolved lazily when the <c>DbContext</c> is first created, so
    /// integration tests can inject their own configuration after the host is built.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<LifeOSDbContext>((serviceProvider, options) =>
            options.UseNpgsql(PostgresConnectionStringResolver.Resolve(serviceProvider.GetRequiredService<IConfiguration>())));

        // Accounts (ADR 0011). The OpenIddict stores use the same context (OpenIddictModel).
        services.AddScoped<IUserAccountRepository, EfUserAccountRepository>();
        services.AddScoped<SignInWithGoogle>();
        services.AddScoped<GetActiveAccount>();
        services.AddScoped<AccountUsages>();

        // Household core
        services.AddScoped<IHouseholdRepository, EfHouseholdRepository>();
        services.AddScoped<ResolveHouseholdForUserQuery>();
        services.AddScoped<GetCurrentHouseholdQuery>();

        services.AddSingleton(TimeProvider.System);

        // Food module: use cases with rules and the data they need
        services.AddScoped<IProductPriceData, EfProductPriceData>();
        services.AddScoped<RecordProductPrice>();
        services.AddScoped<RemoveProductPrice>();
        services.AddScoped<IRecipeCostData, EfRecipeCostData>();
        services.AddScoped<RecipeCosts>();
        services.AddScoped<IReceiptData, EfReceiptData>();
        services.AddScoped<ReceiptUseCases>();
        services.AddSingleton<IReceiptPhotoFiles>(sp => sp.GetRequiredService<ReceiptPhotoStorage>());

        // Sport module: published read contract (ADR 0013)
        services.AddScoped<ISportReadData, EfSportReadData>();
        services.AddScoped<SportReadContract>();
        // Sport module: what the planner reads and the session « Faite » creates (ADR 0036)
        services.AddScoped<ISportPlannerData, EfSportPlannerData>();
        services.AddScoped<SportPlannerContract>();

        // Tasks module: published read contract (ADR 0017)
        services.AddScoped<ITaskReadData, EfTaskReadData>();
        services.AddScoped<TaskReadContract>();

        // Food module: published read contract (ADR 0010)
        services.AddScoped<IFoodReadData, EfFoodReadData>();
        services.AddScoped<FoodReadContract>();
        // Food module: meal contents for the planner (ADR 0035)
        services.AddScoped<IMealContentData, EfMealContentData>();
        services.AddScoped<MealContentContract>();

        // Health module: published read contract, sleep and recovery only (ADR 0018, ADR 0019)
        services.AddScoped<IHealthReadData, EfHealthReadData>();
        services.AddScoped<HealthReadContract>();

        // Reading module: published read contract (ADR 0022)
        services.AddScoped<IReadingReadData, EfReadingReadData>();
        services.AddScoped<ReadingReadContract>();

        // Films and series module: published read contract (ADR 0025)
        services.AddScoped<IScreenReadData, EfScreenReadData>();
        services.AddScoped<ScreenReadContract>();

        // Board games module: published read contract (ADR 0029)
        services.AddScoped<IGamesReadData, EfGamesReadData>();
        services.AddScoped<GamesReadContract>();

        // Video games module: published read contract (ADR 0042)
        services.AddScoped<IVideoGamesReadData, EfVideoGamesReadData>();
        services.AddScoped<VideoGamesReadContract>();

        // Budget module: published read contract, read by Reminders only (ADR 0020, ADR 0034)
        services.AddScoped<IBudgetReadData, EfBudgetReadData>();
        services.AddScoped<BudgetReadContract>();

        // Notes module: the title of a link noted alone (ADR 0046): https and public addresses only.
        services.AddSingleton<ILinkTitleSource, LinkTitleClient>();

        // Food module files
        services.Configure<FoodImageStorageOptions>(configuration.GetSection("FoodImages"));
        services.AddSingleton<FoodImageStorage>();
        services.Configure<SportImageStorageOptions>(configuration.GetSection("SportImages"));
        services.AddSingleton<SportImageStorage>();
        services.Configure<TaskImageStorageOptions>(configuration.GetSection("TaskImages"));
        services.AddSingleton<TaskImageStorage>();
        services.Configure<BookImageStorageOptions>(configuration.GetSection("BookImages"));
        services.AddSingleton<BookImageStorage>();
        services.Configure<ScreenImageStorageOptions>(configuration.GetSection("ScreenImages"));
        services.AddSingleton<ScreenImageStorage>();
        // Public ratings of films and series (ADR 0027): TMDB, then OMDb; nothing is asked without a key.
        services.Configure<PublicRatingsOptions>(configuration.GetSection(PublicRatingsOptions.Section));
        services.AddHttpClient<IPublicRatingsSource, PublicRatingsClient>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(8);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LifeOS/1.0 (+public ratings)");
        });
        services.Configure<GameImageStorageOptions>(configuration.GetSection("GameImages"));
        services.AddSingleton<GameImageStorage>();
        services.Configure<VideoGameImageStorageOptions>(configuration.GetSection("VideoGameImages"));
        services.AddSingleton<VideoGameImageStorage>();
        // IGDB data of video games (ADR 0042): nothing is asked without the Twitch client id and secret.
        services.Configure<IgdbOptions>(configuration.GetSection(IgdbOptions.Section));
        services.AddHttpClient<IIgdbSource, IgdbClient>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(10);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LifeOS/1.0 (+video games)");
        });
        // BoardGameGeek rating of board games (ADR 0029): nothing is asked without a token.
        services.Configure<BoardGameGeekOptions>(configuration.GetSection(BoardGameGeekOptions.Section));
        services.AddHttpClient<IBoardGameGeekSource, BoardGameGeekClient>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(10);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LifeOS/1.0 (+board games)");
        });
        // The planner written to an Outlook.com calendar (ADR 0038): Microsoft's sign-in and Graph; off without an application id.
        services.Configure<OutlookOptions>(configuration.GetSection(OutlookOptions.Section));
        services.AddHttpClient<IOutlookCalendar, OutlookGraphClient>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(20);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LifeOS/1.0 (+planner calendar)");
        });
        services.Configure<NoteFileStorageOptions>(configuration.GetSection("NoteFiles"));
        services.AddSingleton<NoteFileStorage>();
        services.Configure<HealthFileStorageOptions>(configuration.GetSection("HealthFiles"));
        services.AddSingleton<HealthFileStorage>();
        services.Configure<ReceiptPhotoStorageOptions>(configuration.GetSection("Receipts"));
        services.AddSingleton<ReceiptPhotoStorage>();
        // Images found by the assistant (ADR 0011): https only, public addresses only.
        services.AddSingleton<IRemoteImageSource, RemoteImageDownloader>();

        return services;
    }
}
