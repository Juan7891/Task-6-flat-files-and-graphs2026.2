// Backend/RoutePrinter.cs
using System.Globalization;
using System.Text;

namespace Backend;

/// <summary>
/// Turns a route into the text of section 5: consecutive tasks at the same location are grouped
/// in one numbered stop (deliveries first, then pickups), with the leg distance and the path.
/// </summary>
public class RoutePrinter
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private readonly RoutePlanner _planner;
    private readonly string _start;

    public RoutePrinter(RoutePlanner planner, string start)
    {
        _planner = planner;
        _start = start;
    }

    /// <summary>A group of tasks done at the same location, reached from the previous one.</summary>
    public record Visit(string From, string Location, double Meters, List<Stop> Tasks);

    public List<Visit> GroupVisits(List<Stop> route)
    {
        var visits = new List<Visit>();
        string current = _start;

        foreach (var stop in route)
        {
            if (visits.Count > 0 && visits[^1].Location == stop.Location)
            {
                visits[^1].Tasks.Add(stop);
                continue;
            }
            visits.Add(new Visit(current, stop.Location, _planner.Distance(current, stop.Location), new List<Stop> { stop }));
            current = stop.Location;
        }
        return visits;
    }

    public string Format(List<Stop> route, CityInfo city, int packageCount)
    {
        var text = new StringBuilder();
        text.AppendLine($"Posición inicial: {_start}");
        text.AppendLine($"Paquetes: {packageCount}   Ubicaciones: {city.Locations}   " +
                        $"Calles: {city.Streets} ({city.OneWayStreets} de un solo sentido)");
        if (_planner.Options.HasCapacityLimit)
        {
            text.AppendLine($"Capacidad de la moto: {_planner.Options.Capacity} paquetes");
        }
        if (_planner.Options.ReturnToStart)
        {
            text.AppendLine($"La ruta termina regresando a {_start}");
        }
        text.AppendLine();

        var visits = GroupVisits(route);
        bool comesBack = _planner.Options.ReturnToStart && visits.Count > 0 && visits[^1].Location != _start;
        int lines = visits.Count + (comesBack ? 1 : 0);
        int width = lines.ToString().Length;
        double total = 0;

        for (int i = 0; i < visits.Count; i++)
        {
            var visit = visits[i];
            string number = (i + 1).ToString().PadLeft(width);
            string actions = DescribeTasks(visit.Tasks);

            if (visit.From == visit.Location)
            {
                text.AppendLine($"{number}. En {visit.Location}: {actions}.");
                continue;
            }

            total += visit.Meters;
            text.AppendLine($"{number}. Ir de {visit.From} a {visit.Location} ({Meters(visit.Meters)} m): {actions}.");
            string path = string.Join(" -> ", _planner.PathBetween(visit.From, visit.Location));
            text.AppendLine($"{new string(' ', width + 2)}   Camino: {path}");
        }

        if (comesBack)
        {
            string last = visits[^1].Location;
            double back = _planner.Distance(last, _start);
            total += back;
            text.AppendLine($"{(visits.Count + 1).ToString().PadLeft(width)}. Regresar de {last} a {_start} ({Meters(back)} m).");
            text.AppendLine($"{new string(' ', width + 2)}   Camino: {string.Join(" -> ", _planner.PathBetween(last, _start))}");
        }

        text.AppendLine();
        text.AppendLine("Todos los paquetes fueron recogidos y entregados.");
        text.AppendLine($"Recorrido total: {Kilometers(total)} km");
        return text.ToString();
    }

    /// <summary>Optional challenge 5: one task per line (order,location,action,package,meters).</summary>
    public void Export(List<Stop> route, string path)
    {
        var lines = new List<string> { "# order,location,action,package,meters" };
        int order = 0;
        foreach (var visit in GroupVisits(route))
        {
            bool firstTask = true;
            foreach (var task in OrderTasks(visit.Tasks))
            {
                double meters = firstTask ? visit.Meters : 0;
                lines.Add($"{++order},{task.Location},{task.Kind},{task.PackageId},{Meters(meters)}");
                firstTask = false;
            }
        }
        var visits = GroupVisits(route);
        if (_planner.Options.ReturnToStart && visits.Count > 0 && visits[^1].Location != _start)
        {
            lines.Add($"{++order},{_start},Return,0,{Meters(_planner.Distance(visits[^1].Location, _start))}");
        }
        File.WriteAllLines(path, lines);
    }

    /// <summary>Optional challenge 4: table with the total and the running time of each strategy.</summary>
    public static string FormatComparison(IEnumerable<(string Strategy, double Meters, double Seconds)> rows)
    {
        var text = new StringBuilder();
        text.AppendLine("Comparación de estrategias:");
        text.AppendLine($"  {"Estrategia",-44} {"Total",10} {"Tiempo",9}");
        foreach (var (strategy, meters, seconds) in rows)
        {
            text.AppendLine($"  {strategy,-44} {Kilometers(meters) + " km",10} {seconds.ToString("0.00", Invariant) + " s",9}");
        }
        return text.ToString();
    }

    public static string Kilometers(double meters) => (meters / 1000).ToString("0.00", Invariant);

    private static string Meters(double meters) => meters.ToString("0.##", Invariant);

    /// <summary>
    /// Deliveries first, then pickups. A delivery whose pickup happens in this same stop
    /// (pickup and delivery at the same location) goes after that pickup.
    /// </summary>
    private static List<Stop> OrderTasks(List<Stop> tasks)
    {
        var pickedHere = tasks.Where(t => t.Kind == StopKind.Pickup).Select(t => t.PackageId).ToHashSet();
        var deliveries = tasks.Where(t => t.Kind == StopKind.Delivery).OrderBy(t => t.PackageId).ToList();
        var pickups = tasks.Where(t => t.Kind == StopKind.Pickup).OrderBy(t => t.PackageId).ToList();

        return deliveries.Where(d => !pickedHere.Contains(d.PackageId))
            .Concat(pickups)
            .Concat(deliveries.Where(d => pickedHere.Contains(d.PackageId)))
            .ToList();
    }

    private static string DescribeTasks(List<Stop> tasks)
    {
        // Consecutive tasks of the same kind are described together: "entregar paquetes 14 y 15".
        var parts = new List<string>();
        foreach (var group in GroupByKind(OrderTasks(tasks)))
        {
            string verb = group.Kind == StopKind.Delivery ? "entregar" : "recoger";
            string noun = group.Ids.Count == 1 ? "paquete" : "paquetes";
            parts.Add($"{verb} {noun} {JoinSpanish(group.Ids.Select(id => id.ToString()).ToList())}");
        }
        return JoinSpanish(parts);
    }

    private static IEnumerable<(StopKind Kind, List<int> Ids)> GroupByKind(List<Stop> tasks)
    {
        int i = 0;
        while (i < tasks.Count)
        {
            var kind = tasks[i].Kind;
            var ids = new List<int>();
            while (i < tasks.Count && tasks[i].Kind == kind) ids.Add(tasks[i++].PackageId);
            yield return (kind, ids);
        }
    }

    private static string JoinSpanish(List<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        _ => string.Join(", ", items.Take(items.Count - 1)) + " y " + items[^1],
    };
}

