using Lib.Net.Http.WebPush;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Reminders;

namespace LifeOS.Api.Reminders;

public static class RemindersModule
{
    /// <summary>
    /// Reminders (ADR 0024, ADR 0034): settings, devices, the bell, and the sender every minute; pushed through Web Push only
    /// when VAPID keys are configured.
    /// </summary>
    public static IServiceCollection AddReminders(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<WebPushOptions>(configuration.GetSection(WebPushOptions.Section));
        services.AddHttpClient<PushServiceClient>();
        services.AddScoped<ReminderLibrary>();
        services.AddScoped<ReminderPush>();
        services.AddHostedService<ReminderSender>();
        return services;
    }

    public static IEndpointRouteBuilder MapReminderEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/reminders").RequireAuthorization().WithTags("Reminders").AddRequestValidation();

        g.MapGet("/settings", async (HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            Results.Ok(await reminders.GetAsync(household, ct))).Produces<ReminderSettingsDto>();
        g.MapPut("/settings", async (ReminderSettingsRequest request, HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            Results.Ok(await reminders.SaveAsync(household, request, ct))).Produces<ReminderSettingsDto>().ProducesValidationProblem();
        g.MapPost("/devices", async (PushDeviceRequest request, HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
        {
            await reminders.SubscribeAsync(household, request, ct);
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent).ProducesValidationProblem();
        // The device is named by its Web Push endpoint, a URL, given in the query.
        g.MapDelete("/devices", async (string endpoint, HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            await reminders.UnsubscribeAsync(household, endpoint, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent);
        // Sends at once what the next reminder would say (or a short line when nothing is left), to every device of the account.
        g.MapPost("/test", async (HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
        {
            var devices = await reminders.DevicesAsync(household.HouseholdId, household.UserId, ct);
            if (devices.Count == 0) throw new ArgumentException("Aucun appareil abonné : active les notifications sur cet appareil.");
            var day = await reminders.DayAsync(household.HouseholdId, household.UserId, new HashSet<string>(), ct);
            var message = ReminderComposer.Compose("soir", new ReminderChoices(true, true, true, true), day)
                ?? new ReminderMessage("LifeOS", "Les notifications fonctionnent. Rien à cocher pour l'instant.", "#/today");
            await reminders.NotifyAsync(household.HouseholdId, household.UserId, "test", $"test:{Guid.NewGuid():N}", message, ct);
            return Results.Ok(new { Devices = devices.Count });
        });

        // The bell (ADR 0034): notifications of the last 30 days, read one by one or all at once, deleted and brought back.
        g.MapGet("/notifications", async (HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            Results.Ok(await reminders.NotificationsAsync(household, ct))).Produces<NotificationsDto>();
        g.MapPost("/notifications/{id:guid}/read", async (Guid id, HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            await reminders.MarkReadAsync(household, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/notifications/{id:guid}", async (Guid id, HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            await reminders.SetDeletedAsync(household, id, true, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/notifications/{id:guid}/restore", async (Guid id, HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            await reminders.SetDeletedAsync(household, id, false, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        // Claude's proposals leave « À traiter » once seen (the suggestions stay in their module): by kind (recipes, exercises,
        // screen, books, games, video-games).
        g.MapPost("/pending-items/{key}/read", async (string key, HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
            await reminders.SeeProposalsAsync(household, key, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/notifications/read", async (HouseholdContext household, ReminderLibrary reminders, CancellationToken ct) =>
        {
            await reminders.MarkAllReadAsync(household, ct);
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent);
        return app;
    }
}
