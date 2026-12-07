using Lib.Net.Http.WebPush;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Reminders;

namespace LifeOS.Api.Reminders;

public static class RemindersModule
{
    /// <summary>Reminders through Web Push (ADR 0024): settings, devices, sending every minute when VAPID keys are configured.</summary>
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
        g.MapPost("/test", async (HouseholdContext household, ReminderLibrary reminders, ReminderPush push, CancellationToken ct) =>
        {
            var devices = await reminders.DevicesAsync(household.HouseholdId, household.UserId, ct);
            if (devices.Count == 0) throw new ArgumentException("Aucun appareil abonné : active les notifications sur cet appareil.");
            var day = await reminders.DayAsync(household.HouseholdId, household.UserId, ct);
            var message = ReminderComposer.Compose("soir", new ReminderChoices(true, true, true, true), day)
                ?? new ReminderMessage("LifeOS", "Les notifications fonctionnent. Rien à cocher pour l'instant.", "#/now");
            return Results.Ok(new { Reached = await push.SendAsync(devices, message, ct), Devices = devices.Count });
        });
        return app;
    }
}
