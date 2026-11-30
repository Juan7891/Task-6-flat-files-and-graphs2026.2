// Backend/ShortestPaths.cs
namespace Backend;

/// <summary>
/// Dijkstra from one source over a weighted graph (non-negative weights), using PriorityQueue.
/// BFS is not enough here: it minimizes the number of streets, not the meters.
/// </summary>
public class ShortestPaths
{
    private readonly Dictionary<string, double> _distance = new();
    private readonly Dictionary<string, string?> _previous = new();

    public string Source { get; }

    public ShortestPaths(Graph<string> graph, string source)
    {
        Source = source;
        var queue = new PriorityQueue<string, double>();

        _distance[source] = 0;
        _previous[source] = null;
        queue.Enqueue(source, 0);

        while (queue.TryDequeue(out string? current, out double currentDistance))
        {
            if (currentDistance > _distance[current]) continue; // Stale entry.

            foreach (var edge in graph.EdgesFrom(current))
            {
                double candidate = currentDistance + edge.Weight;
                if (!_distance.TryGetValue(edge.To, out double known) || candidate < known)
                {
                    _distance[edge.To] = candidate;
                    _previous[edge.To] = current;
                    queue.Enqueue(edge.To, candidate);
                }
            }
        }
    }

    public bool CanReach(string target) => _distance.ContainsKey(target);

    /// <summary>Minimum distance to the target, or PositiveInfinity if it cannot be reached.</summary>
    public double DistanceTo(string target) =>
        _distance.TryGetValue(target, out double d) ? d : double.PositiveInfinity;

    /// <summary>The vertices of the shortest path, from the source to the target (both included).</summary>
    public List<string> PathTo(string target)
    {
        if (!CanReach(target))
        {
            throw new InvalidOperationException($"No hay camino de {Source} a {target}.");
        }

        var path = new List<string>();
        for (string? at = target; at is not null; at = _previous[at])
        {
            path.Add(at);
        }
        path.Reverse();
        return path;
    }
}

