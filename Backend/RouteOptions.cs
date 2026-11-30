// Backend/RouteOptions.cs
namespace Backend;

/// <summary>
/// Settings of the planner.
/// Capacity: how many packages the motorcycle can carry at once (int.MaxValue = no limit).
/// ReturnToStart: the route must end back at the starting position.
/// Seed, Restarts, RuinIterations: control the heuristic (fixed seed = reproducible result).
/// </summary>
public record RouteOptions(
    int Capacity = int.MaxValue,
    bool ReturnToStart = false,
    int Seed = 2024,
    int Restarts = 60,
    int RuinIterations = 80)
{
    public bool HasCapacityLimit => Capacity != int.MaxValue;
}
