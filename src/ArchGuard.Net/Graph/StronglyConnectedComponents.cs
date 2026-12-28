namespace ArchGuard.Graph;

/// <summary>
/// Tarjan strongly connected components and deterministic cycle-path recovery.
/// </summary>
internal static class StronglyConnectedComponents
{
    public static IReadOnlyList<IReadOnlyList<string>> Find(DependencyGraph graph)
    {
        var index = 0;
        var stack = new Stack<string>();
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowlink = new Dictionary<string, int>(StringComparer.Ordinal);
        var components = new List<IReadOnlyList<string>>();

        foreach (var node in graph.Nodes)
        {
            if (!indices.ContainsKey(node))
            {
                StrongConnect(node);
            }
        }

        return components
            .Select(c => (IReadOnlyList<string>)c.OrderBy(n => n, StringComparer.Ordinal).ToArray())
            .OrderBy(c => c[0], StringComparer.Ordinal)
            .ToList();

        void StrongConnect(string node)
        {
            indices[node] = index;
            lowlink[node] = index;
            index++;
            stack.Push(node);
            onStack.Add(node);

            foreach (var successor in graph.Successors(node))
            {
                if (!indices.ContainsKey(successor))
                {
                    StrongConnect(successor);
                    lowlink[node] = Math.Min(lowlink[node], lowlink[successor]);
                }
                else if (onStack.Contains(successor))
                {
                    lowlink[node] = Math.Min(lowlink[node], indices[successor]);
                }
            }

            if (lowlink[node] != indices[node])
            {
                return;
            }

            var component = new List<string>();
            string current;
            do
            {
                current = stack.Pop();
                onStack.Remove(current);
                component.Add(current);
            }
            while (!string.Equals(current, node, StringComparison.Ordinal));

            components.Add(component);
        }
    }

    public static bool IsCyclic(DependencyGraph graph, IReadOnlyList<string> component)
    {
        if (component.Count > 1)
        {
            return true;
        }

        if (component.Count == 1)
        {
            var node = component[0];
            return graph.Successors(node).Contains(node, StringComparer.Ordinal);
        }

        return false;
    }

    /// <summary>
    /// Finds a real closed path inside a cyclic component. The path is rotated so it starts
    /// at the lexicographically smallest node, then follows sorted successors.
    /// </summary>
    public static IReadOnlyList<string> FindClosedPath(DependencyGraph graph, IReadOnlyList<string> component)
    {
        var members = component.ToHashSet(StringComparer.Ordinal);
        foreach (var start in component.OrderBy(n => n, StringComparer.Ordinal))
        {
            var path = Search(start);
            if (path.Count > 0)
            {
                return RotateToSmallest(path);
            }
        }

        return [];

        List<string> Search(string start)
        {
            var stack = new List<string> { start };
            var visiting = new HashSet<string>(StringComparer.Ordinal) { start };

            bool Dfs(string node)
            {
                foreach (var next in graph.Successors(node).Where(members.Contains))
                {
                    if (string.Equals(next, start, StringComparison.Ordinal) && stack.Count >= 1)
                    {
                        stack.Add(start);
                        return true;
                    }

                    if (!visiting.Add(next))
                    {
                        continue;
                    }

                    stack.Add(next);
                    if (Dfs(next))
                    {
                        return true;
                    }

                    stack.RemoveAt(stack.Count - 1);
                    visiting.Remove(next);
                }

                return false;
            }

            return Dfs(start) ? stack : [];
        }
    }

    private static IReadOnlyList<string> RotateToSmallest(IReadOnlyList<string> closedPath)
    {
        if (closedPath.Count <= 1)
        {
            return closedPath;
        }

        var body = closedPath.Take(closedPath.Count - 1).ToList();
        var smallest = body.OrderBy(n => n, StringComparer.Ordinal).First();
        var index = body.FindIndex(n => string.Equals(n, smallest, StringComparison.Ordinal));
        var rotated = body.Skip(index).Concat(body.Take(index)).ToList();
        rotated.Add(rotated[0]);
        return rotated;
    }
}
