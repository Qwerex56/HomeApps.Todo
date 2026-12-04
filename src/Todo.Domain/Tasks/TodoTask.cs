using FluentResults;
using HomeApps.BuildingBlocks.Domain;
using Todo.Domain.Common;
using Todo.Domain.Events;
using Todo.Domain.Lists;

namespace Todo.Domain.Tasks;

/// <summary>
/// One task on a list (plan 4.2). A separate aggregate so long lists never load whole. Every change takes the task's
/// list and asks it whether the actor may change tasks there (<see cref="TodoList.CanChangeTasks"/>): shared lists
/// for everyone with <c>tasks.write</c>, private lists for their owner, archived lists for nobody.
/// </summary>
public sealed class TodoTask : IHasDomainEvents
{
    private readonly List<IDomainEvent> _domainEvents = [];

    private TodoTask() { }

    private TodoTask(Guid id, TodoList list, TaskTitle title, Guid createdBy, decimal position, DateTimeOffset now)
    {
        Id = id;
        HouseholdId = list.HouseholdId;
        ListId = list.Id;
        Title = title;
        Status = TodoStatus.Open;
        Priority = TaskPriority.Normal;
        Position = position;
        CreatedBy = createdBy;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid HouseholdId { get; private set; }

    public Guid ListId { get; private set; }

    public TaskTitle Title { get; private set; } = null!;

    public TaskNotes? Notes { get; private set; }

    public TaskDue? Due { get; private set; }

    /// <summary>A household member; names come from Households in the GUI (plan 4.2).</summary>
    public Guid? AssigneeId { get; private set; }

    public TaskPriority Priority { get; private set; }

    public TodoStatus Status { get; private set; }

    /// <summary>Manual order inside the list, ascending. A fraction, so a move between two tasks touches only the moved one.</summary>
    public decimal Position { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? CompletedBy { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Links the tasks of one recurring series; null for a task that does not repeat.</summary>
    public Guid? SeriesId { get; private set; }

    public RecurrenceRule? Rule { get; private set; }

    /// <summary>What the next due date counts from; set together with <see cref="Rule"/>.</summary>
    public RecurrenceAnchor? RecurrenceAnchor { get; private set; }

    public DateTimeOffset? LastRecurrenceCompletedAt { get; private set; }

    public DateTimeOffset? ReminderAt { get; private set; }

    public bool IsRecurring => Rule is not null;

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    public void ClearDomainEvents() => _domainEvents.Clear();

    public static Result<TodoTask> Create(
        TodoList list,
        Actor actor,
        string? title,
        string? notes,
        TaskDue? due,
        TaskPriority priority,
        Guid? assigneeId,
        decimal position,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(time);
        var allowed = list.CanChangeTasks(actor);
        if (allowed.IsFailed)
        {
            return allowed.ToResult<TodoTask>();
        }

        var validTitle = TaskTitle.Create(title);
        var validNotes = TaskNotes.Create(notes);
        var check = Result.Merge(validTitle, validNotes, CheckAssignee(list, assigneeId));
        if (check.IsFailed)
        {
            return check.ToResult<TodoTask>();
        }

        var now = time.GetUtcNow();
        var task = new TodoTask(Guid.CreateVersion7(now), list, validTitle.Value, actor.UserId, position, now)
        {
            Notes = validNotes.Value,
            Due = due,
            Priority = priority,
            AssigneeId = assigneeId,
        };
        task._domainEvents.Add(new TaskAdded(task.Id, task.HouseholdId, task.ListId, list.IsShared, actor.UserId, now));
        task.Assigned(list, actor, now);
        return task;
    }

    /// <summary>Changes what the task says and when it is due. Assignment, status and place have their own methods.</summary>
    public Result Edit(TodoList list, Actor actor, string? title, string? notes, TaskDue? due, TaskPriority priority, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var allowed = Allowed(list, actor);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var validTitle = TaskTitle.Create(title);
        var validNotes = TaskNotes.Create(notes);
        var check = Result.Merge(validTitle, validNotes);
        if (check.IsFailed)
        {
            return check;
        }

        Title = validTitle.Value;
        Notes = validNotes.Value;
        Due = due;
        Priority = priority;
        UpdatedAt = time.GetUtcNow();
        return Result.Ok();
    }

    /// <summary>
    /// Edits a recurring task with a scope (ADR 3.7). <c>ThisInstance</c>: the task leaves its series and stands alone.
    /// <c>ThisAndFuture</c>: the task starts a new series with the new rule. <c>All</c>: the rule of the series changes.
    /// A null <paramref name="rrule"/> makes the task stop repeating. The next instance after completion is P5.
    /// </summary>
    public Result EditRecurring(
        TodoList list,
        Actor actor,
        RecurrenceScope scope,
        string? title,
        string? notes,
        TaskDue? due,
        TaskPriority priority,
        string? rrule,
        RecurrenceAnchor anchor,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (!Enum.IsDefined(scope) || !Enum.IsDefined(anchor))
        {
            return Result.Fail(PlannerErrors.InvalidScope);
        }

        var rule = rrule is null ? null : RecurrenceRule.Create(rrule);
        if (rule is { IsFailed: true })
        {
            return rule.ToResult();
        }

        var edited = Edit(list, actor, title, notes, due, priority, time);
        if (edited.IsFailed)
        {
            return edited;
        }

        if (scope == RecurrenceScope.ThisInstance)
        {
            SeriesId = null;
            Rule = null;
            RecurrenceAnchor = null;
            return Result.Ok();
        }

        Rule = rule?.Value;
        RecurrenceAnchor = rule is null ? null : anchor;
        SeriesId = rule is null ? null : scope == RecurrenceScope.ThisAndFuture ? Guid.CreateVersion7(UpdatedAt) : SeriesId ?? Id;
        return Result.Ok();
    }

    /// <summary>Sets or clears the moment the reminder for this task fires.</summary>
    public Result SetReminder(TodoList list, Actor actor, DateTimeOffset? at, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var allowed = Allowed(list, actor);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        ReminderAt = at?.ToUniversalTime();
        UpdatedAt = time.GetUtcNow();
        return Result.Ok();
    }

    /// <summary>
    /// Assigns the task, or clears the assignment with null. On a shared list the Application layer checks that the
    /// person is a household member; on a private list only its owner can be assigned.
    /// </summary>
    public Result Assign(TodoList list, Actor actor, Guid? assigneeId, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var allowed = Result.Merge(Allowed(list, actor), CheckAssignee(list, assigneeId));
        if (allowed.IsFailed)
        {
            return allowed;
        }

        if (AssigneeId != assigneeId)
        {
            AssigneeId = assigneeId;
            UpdatedAt = time.GetUtcNow();
            Assigned(list, actor, UpdatedAt);
        }

        return Result.Ok();
    }

    /// <summary>Ticks the task off. Idempotent: a second tap (two people at the wall) changes nothing and raises nothing.</summary>
    public Result Complete(TodoList list, Actor actor, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var allowed = Allowed(list, actor);
        if (allowed.IsFailed || Status == TodoStatus.Done)
        {
            return allowed;
        }

        var now = time.GetUtcNow();
        Status = TodoStatus.Done;
        CompletedBy = actor.UserId;
        CompletedAt = UpdatedAt = now;
        if (IsRecurring)
        {
            LastRecurrenceCompletedAt = now;
        }

        _domainEvents.Add(new TaskCompleted(Id, HouseholdId, ListId, list.IsShared, Title.Value, actor.UserId, now));
        return Result.Ok();
    }

    /// <summary>
    /// ADR 3.7: the next open instance of a done recurring task, in the same series and list with the same content, or
    /// null when the task does not repeat, is not done or its rule has no further date. The next date counts from the due
    /// date or the completion date (<see cref="RecurrenceAnchor"/>); a task without a due date counts from completion.
    /// </summary>
    public TodoTask? NextInstance(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (Rule is null || RecurrenceAnchor is null || Status != TodoStatus.Done || CompletedAt is null)
        {
            return null;
        }

        var completed = DateOnly.FromDateTime(CompletedAt.Value.UtcDateTime);
        var basis = RecurrenceAnchor == Tasks.RecurrenceAnchor.FromDueDate && Due is not null ? Due.Date : completed;
        return Successor(basis, time);
    }

    /// <summary>
    /// ADR 3.7 (delete, <c>ThisInstance</c>): skips the current due date. Returns the next open instance of a recurring
    /// task counted from its due date (or today when it has none), without a completion record; null when the rule has no
    /// further date or the task does not repeat. The caller removes this task.
    /// </summary>
    public TodoTask? Skip(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return Rule is null ? null : Successor(Due?.Date ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime), time);
    }

    private TodoTask? Successor(DateOnly basis, TimeProvider time)
    {
        var rule = Rule!;
        var next = RecurrenceEvaluator.Dates(rule.Value, basis, null, basis.AddDays(1), basis.AddYears(5));
        if (next.Count == 0)
        {
            return null;
        }

        // COUNT is per series, so each instance carries what is left of it.
        var nextRule = rule;
        var parts = rule.Value.Split(';');
        var countIndex = Array.FindIndex(parts, p => p.StartsWith("COUNT=", StringComparison.Ordinal));
        if (countIndex >= 0 && int.TryParse(parts[countIndex]["COUNT=".Length..], out var count))
        {
            parts[countIndex] = $"COUNT={count - 1}";
            nextRule = RecurrenceRule.Create(string.Join(';', parts)).Value;
        }

        var now = time.GetUtcNow();
        return new TodoTask
        {
            Id = Guid.CreateVersion7(now),
            HouseholdId = HouseholdId,
            ListId = ListId,
            Title = Title,
            Notes = Notes,
            Due = new TaskDue(next[0], Due?.Time),
            AssigneeId = AssigneeId,
            Priority = Priority,
            Status = TodoStatus.Open,
            Position = Position,
            CreatedBy = CreatedBy,
            CreatedAt = now,
            UpdatedAt = now,
            SeriesId = SeriesId ?? Id,
            Rule = nextRule,
            RecurrenceAnchor = RecurrenceAnchor,
        };
    }

    /// <summary>Opens a done task again. Idempotent like <see cref="Complete"/>.</summary>
    public Result Reopen(TodoList list, Actor actor, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var allowed = Allowed(list, actor);
        if (allowed.IsFailed || Status == TodoStatus.Open)
        {
            return allowed;
        }

        Status = TodoStatus.Open;
        CompletedBy = null;
        CompletedAt = null;
        UpdatedAt = time.GetUtcNow();
        _domainEvents.Add(new TaskReopened(Id, HouseholdId, ListId, list.IsShared, actor.UserId, UpdatedAt));
        return Result.Ok();
    }

    /// <summary>
    /// Moves the task to <paramref name="position"/> on <paramref name="target"/> (its own list or another list of the
    /// household). The actor must be allowed to change tasks on both lists. Moving onto a private list drops an
    /// assignment to anyone but its owner.
    /// </summary>
    public Result Move(TodoList current, TodoList target, Actor actor, decimal position, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(time);
        var allowed = Allowed(current, actor);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        if (target.HouseholdId != HouseholdId)
        {
            return Result.Fail(TodoErrors.ListNotFound);
        }

        var check = target.CanChangeTasks(actor);
        if (check.IsFailed)
        {
            return check;
        }

        ListId = target.Id;
        Position = position;
        if (!target.IsShared && AssigneeId is { } assignee && assignee != target.OwnerId)
        {
            AssigneeId = null;
        }

        UpdatedAt = time.GetUtcNow();
        return Result.Ok();
    }

    /// <summary>
    /// A hard delete. On a shared list only the task's author or an admin; on a private list its owner. Only checks;
    /// the handler removes.
    /// </summary>
    /// <summary>Someone else now has the task: they are told (an assignment to oneself announces nothing).</summary>
    private void Assigned(TodoList list, Actor actor, DateTimeOffset at)
    {
        if (AssigneeId is { } assignee && assignee != actor.UserId)
        {
            _domainEvents.Add(new TaskAssigned(Id, HouseholdId, ListId, list.IsShared, assignee, actor.UserId, at));
        }
    }

    public Result CanDelete(TodoList list, Actor actor)
    {
        var allowed = Allowed(list, actor);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        return list.IsShared && CreatedBy != actor.UserId && !actor.Manages
            ? Result.Fail(TodoErrors.TaskForbidden)
            : Result.Ok();
    }

    /// <summary>Plan 4.2: someone left the household (<c>MemberLeft</c>); their assignments on shared lists go.</summary>
    public void AssigneeLeft(Guid userId, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (AssigneeId == userId)
        {
            AssigneeId = null;
            UpdatedAt = time.GetUtcNow();
        }
    }

    /// <summary>Open and due on <paramref name="today"/> or before: what "Na dziś" and the display show.</summary>
    public bool IsDueBy(DateOnly today) => Status == TodoStatus.Open && Due is not null && Due.IsDueBy(today);

    private Result Allowed(TodoList list, Actor actor)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(actor);
        if (list.Id != ListId)
        {
            throw new ArgumentException("The list is not the task's list.", nameof(list));
        }

        return list.CanChangeTasks(actor);
    }

    private static Result CheckAssignee(TodoList list, Guid? assigneeId) =>
        assigneeId == Guid.Empty || (!list.IsShared && assigneeId is { } id && id != list.OwnerId)
            ? Result.Fail(TodoErrors.AssigneeInvalid)
            : Result.Ok();
}
