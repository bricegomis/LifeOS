using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Planning;
using LifeOS.Api.Tasks;
using LifeOS.Application.Tasks.Contracts;
using Microsoft.AspNetCore.Hosting;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0050: todos and routines in the planner, moved through Tasks, and what the calendars say of them.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PlannedTasksTests(PostgresContainerFixture postgres)
{
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<List<PlannedTaskDto>> Week(HttpClient http, DateOnly from) =>
        await Read<List<PlannedTaskDto>>(await http.GetAsync($"/api/planning/tasks?from={from:yyyy-MM-dd}&to={from.AddDays(6):yyyy-MM-dd}"));

    [Fact]
    public async Task A_todo_of_the_strip_gets_a_time_in_the_planner_and_is_ticked_there()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var today = (await http.GetFromJsonAsync<TaskTodayDto>("/api/tasks/today"))!.Today;

        var todo = await Read<TodoDto>(await http.PostAsJsonAsync("/api/tasks/todos",
            new TodoRequest(null, "Laverie", "Prendre la lessive", today, 75, "high", ["maison"], Private: true)));
        Assert.True(todo.Private);
        var planned = Assert.Single(await Week(http, today));
        Assert.Equal(("todo", todo.Id, today, null, 75, "open", true, true, true),
            (planned.Kind, planned.Id, planned.Date, planned.At, planned.DurationMinutes, planned.State, planned.CanTick, planned.Private, planned.Main));

        var moved = await Read<TodoDto>(await http.PostAsJsonAsync($"/api/tasks/todos/{todo.Id}/move",
            new TodoMoveRequest(today.AddDays(1), new TimeOnly(15, 0))));
        Assert.Equal((today.AddDays(1), new TimeOnly(15, 0), 0, 75, "Prendre la lessive", true),
            (moved.DueOn, moved.DueAt, moved.RemindMinutesBefore, moved.DurationMinutes, moved.Notes, moved.Private));
        Assert.Equal(new TimeOnly(15, 0), Assert.Single(await Week(http, today)).At);

        // An update that does not name « Privé » keeps it: postponing a todo never shows its title.
        var renamed = await Read<TodoDto>(await http.PutAsJsonAsync($"/api/tasks/todos/{todo.Id}",
            new TodoRequest(null, "Laverie du quartier", null, today, 75, null, null)));
        Assert.True(renamed.Private);

        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"/api/tasks/todos/{todo.Id}/move", new TodoMoveRequest(today))).StatusCode);
        Assert.Empty(await Week(other, today));

        await Read<TodoDto>(await http.PostAsJsonAsync($"/api/tasks/todos/{todo.Id}/complete", new TodoCompleteRequest(null)));
        Assert.Equal("done", Assert.Single(await Week(http, today)).State);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"/api/tasks/todos/{todo.Id}/move", new TodoMoveRequest(today))).StatusCode);
    }

    [Fact]
    public async Task The_calendar_feed_has_the_tasks_with_a_time_and_only_says_busy_for_a_private_one()
    {
        await using var root = new LifeOSApiFactory(postgres.ConnectionString);
        await using var factory = root.WithWebHostBuilder(b => b.UseSetting("Auth:WebClient:RedirectUris:0", "https://lifeos.example/"));
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        using var anonymous = factory.CreateClient();
        var today = (await http.GetFromJsonAsync<TaskTodayDto>("/api/tasks/today"))!.Today;

        async Task<TodoDto> Todo(string title, TimeOnly? at, int? minutes, bool hidden = false) => await Read<TodoDto>(
            await http.PostAsJsonAsync("/api/tasks/todos", new TodoRequest(null, title, "Note du todo", today, minutes, null, null, DueAt: at, Private: hidden)));
        var laundry = await Todo("Laverie", new TimeOnly(15, 0), 75);
        await Todo("Appeler le plombier", null, null);
        await Todo("Coup de fil", new TimeOnly(9, 10), null);
        var secret = await Todo("Rendez-vous secret", new TimeOnly(18, 0), 60, hidden: true);
        await Read<TaskRoutineDetailDto>(await http.PostAsJsonAsync("/api/tasks/routines", new TaskRoutineRequest(null, "Sortir les poubelles", null, 5,
            null, null, new RecurrenceRequest("fixed", "day", 1, null, null, null), today, At: new TimeOnly(20, 30))));
        await Read<TodoDto>(await http.PostAsJsonAsync($"/api/tasks/todos/{laundry.Id}/complete", new TodoCompleteRequest(null)));

        async Task<string> Ics(string token) => (await anonymous.GetStringAsync($"/api/planning/calendar-feeds/{token}.ics")).Replace("\r\n ", "");
        var feed = await Read<CalendarFeedDto>(await http.PostAsync("/api/planning/calendar-feeds", null));
        var ics = await Ics(feed.Token);
        Assert.Contains("SUMMARY:✓ Laverie\r\n", ics);
        Assert.Contains($"URL:https://lifeos.example/#/tasks/todo/{laundry.Id}", ics);
        Assert.Contains("SUMMARY:Coup de fil\r\n", ics);
        Assert.Contains("DESCRIPTION:Durée inconnue", ics);
        Assert.DoesNotContain("plombier", ics);
        Assert.DoesNotContain("Note du todo", ics);
        Assert.DoesNotContain("secret", ics);
        // The private task has its time and « Occupé », nothing else.
        var busy = ics.Split("BEGIN:VEVENT").Single(e => e.Contains($"UID:todo-{secret.Id}@lifeos"));
        Assert.Contains("SUMMARY:Occupé\r\n", busy);
        Assert.DoesNotContain("URL:", busy);
        Assert.DoesNotContain("DESCRIPTION:", busy);
        // A daily routine, 8 weeks ahead.
        Assert.Equal(CalendarFeedLibrary.RoutineDays + 1, ics.Split("SUMMARY:Sortir les poubelles").Length - 1);

        // Tasks switched off leave the feed (ADR 0044).
        (await http.PutAsJsonAsync("/api/households/usages", new { disabled = new[] { "tasks" } })).EnsureSuccessStatusCode();
        Assert.DoesNotContain("BEGIN:VEVENT", await Ics(feed.Token));
    }
}
