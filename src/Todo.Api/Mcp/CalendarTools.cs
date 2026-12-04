using System.ComponentModel;
using System.Globalization;
using System.Text;
using HomeApps.BuildingBlocks.Mcp;
using HomeApps.Plugins;
using HomeApps.Plugins.Hosting;
using MediatR;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Todo.Application.Events;
using Todo.Application.Events.CreateCalendarEvent;
using Todo.Application.Events.GetCalendarItems;
using Todo.Application.Reminders;
using Todo.Application.Settings.GetPlannerSettings;
using Todo.Domain.Events;

namespace Todo.Api.Mcp;

/// <summary>
/// The planner's calendar for JARVIS: what is coming, and adding an event. Times are the person's planner time zone
/// (their settings), or <c>Planner:DefaultTimeZone</c> when they chose none; the answer names the zone.
/// </summary>
[McpServerToolType]
internal sealed class CalendarTools(ISender sender, IHouseholdDirectory directory, IConfiguration configuration, TimeProvider time)
{
    public const int MaxDays = 31;

    [McpServerTool(Name = "agenda", Title = "Calendar agenda", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("What is in a household's calendar for some days: events (household, the person's private ones and imported calendars) and tasks due, with ids.")]
    public async Task<CallToolResult> Agenda(
        [Description("The first day, e.g. 2026-11-13. Leave out for today.")] string? from = null,
        [Description("How many days, 1-31 (default 7).")] int days = 7,
        [Description("The household's name or id. Leave out when the person is in one household.")] string? household = null,
        CancellationToken cancellationToken = default)
    {
        var home = await directory.FindHouseholdAsync(household, cancellationToken);
        if (home.IsFailed)
        {
            return ToolResult.Error(home.Errors);
        }

        var zone = await ZoneAsync(home.Value.Id, cancellationToken);
        DateOnly start;
        if (string.IsNullOrWhiteSpace(from))
        {
            start = EventTime.LocalDate(time.GetUtcNow(), zone);
        }
        else if (!DateOnly.TryParseExact(from.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out start))
        {
            return ToolResult.Error("Use a date like 2026-11-13 for from.");
        }

        var span = Math.Clamp(days, 1, MaxDays);
        var window = (From: EventTime.ToUtc(start, TimeOnly.MinValue, zone), To: EventTime.ToUtc(start.AddDays(span), TimeOnly.MinValue, zone));
        var items = await sender.Send(new GetCalendarItemsQuery(home.Value.Id, window.From, window.To, null), cancellationToken);
        return ToolResult.From(items, all =>
        {
            var text = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"{home.Value.Name}, {start:yyyy-MM-dd} + {span} days ({zone}):"));
            text.AppendLine();
            foreach (var item in all)
            {
                text.AppendLine(Line(item, zone));
            }

            return all.Count == 0
                ? string.Create(CultureInfo.InvariantCulture, $"Nothing in the calendar of {home.Value.Name} from {start:yyyy-MM-dd} for {span} days.")
                : text.ToString().TrimEnd();
        });
    }

    [McpServerTool(Name = "add_event", Title = "Add a calendar event", Destructive = false, OpenWorld = false)]
    [Description("Adds an event to a household's calendar, for the whole household or private to the person.")]
    public async Task<CallToolResult> AddEvent(
        [Description("What it is, up to 200 characters.")] string title,
        [Description("When it starts: 2026-11-13 18:00, or only 2026-11-13 for the whole day. Resolve words like \"tomorrow\" first.")] string start,
        [Description("How long in minutes (default 60). Ignored for a whole day.")] int minutes = 60,
        [Description("Where, optional.")] string? location = null,
        [Description("true: only the person sees it. Default false: the whole household.")] bool @private = false,
        [Description("The household's name or id. Leave out when the person is in one household.")] string? household = null,
        CancellationToken cancellationToken = default)
    {
        var home = await directory.FindHouseholdAsync(household, cancellationToken);
        if (home.IsFailed)
        {
            return ToolResult.Error(home.Errors);
        }

        var when = Due.Parse(start);
        if (when.IsFailed || when.Value.Date is not { } day)
        {
            return ToolResult.Error("Use a start like 2026-11-13 18:00, or 2026-11-13 for the whole day.");
        }

        var zone = await ZoneAsync(home.Value.Id, cancellationToken);
        var allDay = when.Value.Time is null;
        var startsAt = EventTime.ToUtc(day, when.Value.Time ?? TimeOnly.MinValue, zone);
        var endsAt = allDay ? EventTime.ToUtc(day, new TimeOnly(23, 59), zone) : startsAt.AddMinutes(Math.Clamp(minutes, 1, 24 * 60 * 14));
        var input = new CalendarEventInput(title, null, location, zone, startsAt, endsAt, allDay, @private, null, null, null);
        var created = await sender.Send(new CreateCalendarEventCommand(home.Value.Id, input), cancellationToken);
        return ToolResult.From(created, _ => string.Create(CultureInfo.InvariantCulture,
            $"Added \"{title.Trim()}\" to the calendar of {home.Value.Name} on {Due.Describe(day, when.Value.Time)}{(allDay ? " (whole day)" : string.Empty)}{(@private ? ", private" : string.Empty)}."));
    }

    private async Task<string> ZoneAsync(Guid householdId, CancellationToken cancellationToken)
    {
        var settings = await sender.Send(new GetPlannerSettingsQuery(householdId), cancellationToken);
        return settings.IsSuccess && !string.IsNullOrWhiteSpace(settings.Value.TimeZone)
            ? settings.Value.TimeZone
            : configuration["Planner:DefaultTimeZone"] ?? ReminderScanner.DefaultZoneId;
    }

    private static string Line(CalendarItemView item, string zone)
    {
        var when = item.StartUtc is { } startsAt
            ? item.IsAllDay
                ? string.Create(CultureInfo.InvariantCulture, $"{EventTime.LocalDate(startsAt, zone):yyyy-MM-dd} whole day")
                : string.Create(CultureInfo.InvariantCulture,
                    $"{EventTime.LocalDate(startsAt, zone):yyyy-MM-dd} {EventTime.LocalTime(startsAt, zone):HH\\:mm}-{EventTime.LocalTime(item.EndUtc ?? startsAt, zone):HH\\:mm}")
            : Due.Describe(item.Date, item.Time);
        var kind = item.ItemType switch
        {
            CalendarItemType.Task => item.IsDone == true ? "task, done" : "task",
            CalendarItemType.External => "imported",
            _ => item.IsPrivate ? "private event" : "event",
        };
        var where = string.IsNullOrWhiteSpace(item.Location) ? string.Empty : $", at {item.Location}";
        return string.Create(CultureInfo.InvariantCulture, $"- {when}: {item.Title} ({kind}{where}) id {item.Id}");
    }
}
