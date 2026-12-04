using System.ComponentModel;
using System.Globalization;
using System.Text;
using HomeApps.BuildingBlocks.Mcp;
using HomeApps.Plugins;
using HomeApps.Plugins.Hosting;
using MediatR;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Todo.Application.Lists.GetLists;
using Todo.Domain.Lists;

namespace Todo.Api.Mcp;

/// <summary>The lists JARVIS may name in the task tools: shared ones and the person's own private ones.</summary>
[McpServerToolType]
internal sealed class ListTools(ISender sender, IHouseholdDirectory directory)
{
    [McpServerTool(Name = "lists", Title = "To-do lists", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the to-do lists of a household the person can see, shared or private, with how many tasks are open.")]
    public async Task<CallToolResult> Lists(
        [Description("The household's name or id. Leave out when the person is in one household.")] string? household = null,
        CancellationToken cancellationToken = default)
    {
        var home = await directory.FindHouseholdAsync(household, cancellationToken);
        if (home.IsFailed)
        {
            return ToolResult.Error(home.Errors);
        }

        var lists = await sender.Send(new GetListsQuery(home.Value.Id), cancellationToken);
        return ToolResult.From(lists, all =>
        {
            var text = new StringBuilder();
            foreach (var list in all)
            {
                text.AppendLine(CultureInfo.InvariantCulture,
                    $"- {list.Name} ({(list.Visibility == ListVisibility.Shared ? "shared" : "private")}, {list.OpenTasks} open{(list.Archived ? ", archived" : string.Empty)}) id {list.Id}");
            }

            return text.Length == 0 ? $"No lists in {home.Value.Name}." : text.ToString().TrimEnd();
        });
    }
}
