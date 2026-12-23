namespace WorkingHours;

/// <summary>
/// A task marked CountsAlone (support, diagnostics) counts only when the ticket has no ordinary task.
/// Includes lists the tasks that are already part of this one: an OS install includes installing the programs.
/// </summary>
public sealed record TaskRule(bool CountsAlone, IReadOnlyCollection<Guid> Includes)
{
    public static readonly TaskRule Plain = new(false, []);
}

/// <summary>
/// Adds up the times of a ticket's tasks. Picking several similar tasks for one job must not buy more time,
/// so the longest task counts in full and every other one half.
/// </summary>
public sealed class TaskRuleBook(IReadOnlyDictionary<Guid, TaskRule> rules)
{
    public TaskRule RuleOf(Guid taskId) => rules.TryGetValue(taskId, out var rule) ? rule : TaskRule.Plain;

    public int TargetMinutes(IReadOnlyList<(Guid Id, int Minutes)> tasks)
    {
        var excluded = Excluded([.. tasks.Select(task => task.Id)]);
        var counting = tasks.Where(task => !excluded.Contains(task.Id)).Select(task => task.Minutes).OrderDescending().ToList();
        // Half minutes are rounded up
        return counting.Count == 0 ? 0 : counting[0] + (int)Math.Ceiling(counting.Skip(1).Sum() / 2m);
    }

    private HashSet<Guid> Excluded(IReadOnlyList<Guid> ids)
    {
        var excluded = new HashSet<Guid>();

        // Alone-only tasks go first. If they stayed, one of them that includes an ordinary task would take it out too
        // and the ticket could end up with nothing
        if (ids.Any(id => !RuleOf(id).CountsAlone))
        {
            excluded.UnionWith(ids.Where(id => RuleOf(id).CountsAlone));
        }

        var remaining = ids.Where(id => !excluded.Contains(id)).ToList();
        excluded.UnionWith(remaining.Where(id => remaining.Any(other => other != id && RuleOf(other).Includes.Contains(id))));
        return excluded;
    }
}
