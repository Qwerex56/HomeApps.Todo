using HomeApps.Contracts.Accounts;
using HomeApps.Contracts.Households;
using HomeApps.Plugins.Manifest;
using HomeApps.Todo.Contracts;

namespace Todo.Application;

/// <summary>
/// The Todo plugin's manifest (docs/plugins.md in HomeApps). The UI (src/Todo.Web, built into Todo.Api/wwwroot/ui) is
/// here since T3, the MCP tools (Todo.Api/Mcp) since J1; the display screen joins in T4, so the web app never tries to
/// load what is not there yet.
/// </summary>
public static class TodoPlugin
{
    /// <summary>Read shared lists and one's own private lists.</summary>
    public const string Read = "tasks.read";

    /// <summary>Add, edit, tick off and move tasks; keep private lists.</summary>
    public const string Write = "tasks.write";

    /// <summary>Rename, archive and delete shared lists; delete anyone's task on them.</summary>
    public const string Manage = "tasks.manage";

    /// <summary>Notification category: an imported calendar could not be refreshed for days.</summary>
    public const string CalendarSyncNotification = "calendar-sync";

    /// <summary>Notification category: an event is about to start.</summary>
    public const string EventReminderNotification = "event-reminder";

    /// <summary>Notification category: the reminder of a task came due.</summary>
    public const string TaskReminderNotification = "task-reminder";

    public static PluginManifest Manifest { get; } = new()
    {
        Id = "todo",
        Version = typeof(TodoPlugin).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0",
        MinHomeAppsVersion = "3.0.0",
        Name = new LocalizedText("Zadania", "Tasks"),
        Description = new LocalizedText("Wspólne i prywatne listy zadań domu", "Shared and private task lists of a household"),
        Icon = "pi-check-square",
        Scopes = [DataScope.HouseholdUser],
        Enablement = new PluginEnablementRule(HouseholdRole.Admin),
        Permissions =
        [
            new PluginPermission(Read, HouseholdRole.Guest, new LocalizedText("Przeglądanie wspólnych list", "View shared lists")),
            new PluginPermission(Write, HouseholdRole.Member, new LocalizedText("Dodawanie i odhaczanie zadań, prywatne listy", "Add and tick off tasks, private lists")),
            new PluginPermission(Manage, HouseholdRole.Admin, new LocalizedText("Zarządzanie wspólnymi listami", "Manage shared lists")),
        ],
        Ui = new PluginUi
        {
            Routes = [new PluginRoute("", new LocalizedText("Zadania", "Tasks")), new PluginRoute("calendar", new LocalizedText("Planer", "Planner"))],
            Widgets =
            [
                new PluginWidget("today", new LocalizedText("Na dziś", "Today"), WidgetSize.Medium, [WidgetPlace.Household, WidgetPlace.Wall]),
                new PluginWidget("planner-agenda", new LocalizedText("Planer: dziś i jutro", "Planner: today and tomorrow"), WidgetSize.Medium, [WidgetPlace.Household, WidgetPlace.Wall]),
            ],
        },
        Notifications =
        [
            new PluginNotificationCategory(CalendarSyncNotification, new LocalizedText("Kalendarze importowane", "Imported calendars")),
            new PluginNotificationCategory(EventReminderNotification, new LocalizedText("Przypomnienia o wydarzeniach", "Event reminders")),
            new PluginNotificationCategory(TaskReminderNotification, new LocalizedText("Przypomnienia o zadaniach", "Task reminders")),
        ],
        Mcp = new PluginMcp([
            "add_task", "my_tasks", "complete_task", "household_tasks", "update_task", "reopen_task", "delete_task", "lists", "agenda", "add_event",
        ]),
        Events = new PluginEvents([typeof(CalendarEventAdded), typeof(TaskAdded), typeof(TaskAssigned), typeof(TaskCompleted), typeof(TaskReopened)], [typeof(MemberLeft), typeof(MemberJoined), typeof(MemberRoleChanged), typeof(HouseholdArchived), typeof(HouseholdRestored), typeof(UserDisabled), typeof(UserEnabled), typeof(UserErased)]),
    };
}
