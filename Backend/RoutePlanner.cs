// Backend/RoutePlanner.cs
namespace Backend;

/// <summary>
/// Plans the courier route (pickup and delivery problem).
///
/// 1. Exact part: Dijkstra from every relevant point (start + pickup/delivery locations)
///    gives the distance table and the paths. The rest of the algorithm only uses that table.
/// 2. Heuristic part (the order of the stops):
///    - Cheapest insertion: packages are added one by one, trying every valid position
///      for the pickup and the delivery (pickup first) and keeping the cheapest one.
///    - Local search: "relocate a package" (take out its pickup and delivery and insert
///      them again in the best place) and "move one stop", while the route keeps improving.
///    - Ruin and recreate: take out a few packages (random ones, or ones close to each other),
///      insert them again and polish with the local search. Keep the change only if it is shorter.
///    - Restarts: everything is repeated with different random package orders
///      (fixed seed, so the result is reproducible) and the best route is kept.
/// 3. Exact search (optional challenge 3): backtracking with pruning, only for small cases.
///
/// Every move respects "pickup before delivery", the capacity (if any) and, if requested,
/// the return to the starting position at the end.
/// </summary>
public class RoutePlanner
{
    /// <summary>The exact search is only allowed up to this number of packages.</summary>
    public const int MaxPackagesForExact = 8;

    private readonly IReadOnlyList<Package> _packages;
    private readonly string _start;
    private readonly RouteOptions _options;
    private readonly Dictionary<string, ShortestPaths> _paths = new();

    // Internal representation: stop s = 2 * packageIndex (+1 for the delivery).
    private readonly int[] _stopPoint;    // Stop -> index in the distance table.
    private readonly double[,] _distance; // Distance table between the relevant points (index 0 = start).
    private readonly int _packageCount;

    public RouteOptions Options => _options;
    public string Start => _start;

    public RoutePlanner(Graph<string> city, IReadOnlyList<Package> packages, string start, RouteOptions? options = null)
    {
        _options = options ?? new RouteOptions();
        if (_options.Capacity < 1)
        {
            throw new InputFileException("La capacidad de la moto debe ser un entero mayor que 0.");
        }
        if (!city.ContainsVertex(start))
        {
            throw new InputFileException($"La posición inicial \"{start}\" no existe en el mapa.");
        }
        foreach (var p in packages)
        {
            if (!city.ContainsVertex(p.Pickup) || !city.ContainsVertex(p.Delivery))
            {
                throw new InputFileException($"El paquete {p.Id} menciona una ubicación que no existe en el mapa.");
            }
        }

        _packages = packages;
        _start = start;
        _packageCount = packages.Count;

        // Relevant points: the start first, then every pickup/delivery location (no repetitions).
        var points = new List<string> { start };
        foreach (var p in packages)
        {
            if (!points.Contains(p.Pickup)) points.Add(p.Pickup);
            if (!points.Contains(p.Delivery)) points.Add(p.Delivery);
        }

        // One Dijkstra per relevant point.
        foreach (string point in points)
        {
            _paths[point] = new ShortestPaths(city, point);
        }

        ValidateReachability(points);

        _distance = new double[points.Count, points.Count];
        for (int i = 0; i < points.Count; i++)
            for (int j = 0; j < points.Count; j++)
                _distance[i, j] = _paths[points[i]].DistanceTo(points[j]);

        _stopPoint = new int[2 * _packageCount];
        for (int k = 0; k < _packageCount; k++)
        {
            _stopPoint[2 * k] = points.IndexOf(packages[k].Pickup);
            _stopPoint[2 * k + 1] = points.IndexOf(packages[k].Delivery);
        }
    }

    // ------------------------------------------------------------------ public API

    /// <summary>The best route the heuristic finds.</summary>
    public List<Stop> Plan()
    {
        var random = new Random(_options.Seed);

        // The nearest neighbor route, polished, is also a candidate.
        List<int> best = NearestNeighborInternal();
        double bestCost = LocalSearch(best, Cost(best));

        var order = Enumerable.Range(0, _packageCount).ToArray();
        for (int restart = 0; restart < _options.Restarts; restart++)
        {
            Shuffle(order, random);

            var route = new List<int>();
            foreach (int k in order) InsertBest(route, k);
            double cost = LocalSearch(route, Cost(route));

            for (int iteration = 0; iteration < _options.RuinIterations; iteration++)
            {
                var candidate = new List<int>(route);
                int[] removed = ChoosePackagesToRemove(random);
                candidate.RemoveAll(s => removed.Contains(s / 2));
                foreach (int k in removed) InsertBest(candidate, k);
                double candidateCost = LocalSearch(candidate, Cost(candidate));

                if (candidateCost < cost - 1e-9)
                {
                    route = candidate;
                    cost = candidateCost;
                }
            }

            if (cost < bestCost - 1e-9)
            {
                best = route;
                bestCost = cost;
            }
        }

        return CheckedStops(best);
    }

    /// <summary>Greedy route: always go to the nearest valid stop (section 8.3). Used for comparison.</summary>
    public List<Stop> PlanNearestNeighbor() => CheckedStops(NearestNeighborInternal());

    /// <summary>
    /// Optimal route by backtracking (optional challenge 3): tries every valid order of the stops,
    /// cutting a branch as soon as its partial distance reaches the best complete route found.
    /// The heuristic route is used as the first "best" so the pruning starts strong.
    /// </summary>
    public List<Stop> PlanExact()
    {
        if (_packageCount > MaxPackagesForExact)
        {
            throw new InvalidOperationException(
                $"La búsqueda exacta solo se permite hasta {MaxPackagesForExact} paquetes.");
        }

        var heuristic = Plan();
        var bestRoute = heuristic.Select(ToInternal).ToList();
        double bestCost = Cost(bestRoute);

        var current = new List<int>();
        var state = new int[_packageCount]; // 0 = waiting, 1 = carried, 2 = delivered.

        void Search(int point, double partial, int load)
        {
            if (partial >= bestCost - 1e-9) return; // Pruning: this branch cannot win.

            if (current.Count == 2 * _packageCount)
            {
                double total = partial + (_options.ReturnToStart ? Leg(point, 0) : 0);
                if (total < bestCost - 1e-9)
                {
                    bestCost = total;
                    bestRoute = new List<int>(current);
                }
                return;
            }

            for (int k = 0; k < _packageCount; k++)
            {
                int stop;
                if (state[k] == 0 && load < _options.Capacity) stop = 2 * k;   // Pick it up.
                else if (state[k] == 1) stop = 2 * k + 1;                       // Deliver it.
                else continue;

                int next = _stopPoint[stop];
                state[k]++;
                current.Add(stop);
                Search(next, partial + Leg(point, next), stop % 2 == 0 ? load + 1 : load - 1);
                current.RemoveAt(current.Count - 1);
                state[k]--;
            }
        }

        Search(0, 0, 0);
        return CheckedStops(bestRoute);
    }

    /// <summary>
    /// Sum of the shortest distances between consecutive stops, starting at the start position
    /// (plus the way back to the start if ReturnToStart is on).
    /// </summary>
    public double TotalDistance(List<Stop> route)
    {
        double total = 0;
        string current = _start;
        foreach (var stop in route)
        {
            total += Distance(current, stop.Location);
            current = stop.Location;
        }
        if (_options.ReturnToStart) total += Distance(current, _start);
        return total;
    }

    /// <summary>
    /// Every package is picked up exactly once and delivered exactly once, after its pickup,
    /// at the right locations, and the motorcycle never carries more than the capacity.
    /// </summary>
    public bool IsValid(List<Stop> route)
    {
        var byId = _packages.ToDictionary(p => p.Id);
        var picked = new HashSet<int>();
        var delivered = new HashSet<int>();
        int load = 0;

        foreach (var stop in route)
        {
            if (!byId.TryGetValue(stop.PackageId, out var package)) return false;

            if (stop.Kind == StopKind.Pickup)
            {
                if (stop.Location != package.Pickup || !picked.Add(stop.PackageId)) return false;
                if (++load > _options.Capacity) return false;
            }
            else
            {
                if (stop.Location != package.Delivery
                    || !picked.Contains(stop.PackageId)
                    || !delivered.Add(stop.PackageId)) return false;
                load--;
            }
        }
        return picked.Count == _packages.Count && delivered.Count == _packages.Count;
    }

    /// <summary>Shortest distance in meters between two relevant points.</summary>
    public double Distance(string from, string to) => _paths[from].DistanceTo(to);

    /// <summary>The locations of the shortest path between two relevant points.</summary>
    public List<string> PathBetween(string from, string to) => _paths[from].PathTo(to);

    // ------------------------------------------------------------------ validation

    private void ValidateReachability(List<string> points)
    {
        foreach (string from in points)
        {
            foreach (string to in points)
            {
                if (from == to) continue;
                if (to == _start && !_options.ReturnToStart) continue; // Only needed to come back.
                if (!_paths[from].CanReach(to))
                {
                    string reason = from == _start
                        ? $"El punto {to} no es alcanzable desde la posición inicial {from}"
                        : $"Desde el punto {from} no se puede llegar a {to}";
                    throw new InputFileException($"{reason} respetando el sentido de las calles.");
                }
            }
        }
    }

    // ------------------------------------------------------------------ heuristic internals

    private double Leg(int fromPoint, int toPoint) => _distance[fromPoint, toPoint];

    /// <summary>Point that comes after the last stop: the start if we must return, otherwise none (-1).</summary>
    private int EndPoint => _options.ReturnToStart ? 0 : -1;

    /// <summary>Cost of going a -> x -> b instead of a -> b (b = -1 means "x is the end of the route").</summary>
    private double Detour(int a, int x, int b) => Leg(a, x) + (b >= 0 ? Leg(x, b) - Leg(a, b) : 0);

    private double Cost(List<int> route)
    {
        double total = 0;
        int current = 0;
        foreach (int s in route)
        {
            total += Leg(current, _stopPoint[s]);
            current = _stopPoint[s];
        }
        if (_options.ReturnToStart) total += Leg(current, 0);
        return total;
    }

    /// <summary>True if the load never goes above the capacity along the route.</summary>
    private bool RespectsCapacity(List<int> route)
    {
        if (!_options.HasCapacityLimit) return true;
        int load = 0;
        foreach (int s in route)
        {
            load += s % 2 == 0 ? 1 : -1;
            if (load > _options.Capacity) return false;
        }
        return true;
    }

    private List<int> NearestNeighborInternal()
    {
        var route = new List<int>();
        var waiting = new HashSet<int>(Enumerable.Range(0, _packageCount));
        var carried = new HashSet<int>();
        int current = 0;

        while (waiting.Count > 0 || carried.Count > 0)
        {
            // Valid stops: pickups (if there is room on the motorcycle) and deliveries of carried packages.
            var candidates = carried.Select(k => 2 * k + 1);
            if (carried.Count < _options.Capacity) candidates = candidates.Concat(waiting.Select(k => 2 * k));

            int next = candidates
                .OrderBy(s => Leg(current, _stopPoint[s]))
                .ThenBy(s => s)
                .First();

            int k = next / 2;
            if (next % 2 == 0)
            {
                waiting.Remove(k);
                carried.Add(k);
            }
            else
            {
                carried.Remove(k);
            }
            route.Add(next);
            current = _stopPoint[next];
        }
        return route;
    }

    /// <summary>
    /// Inserts the pickup and delivery of package k where they make the route grow the least.
    /// The pickup goes before position i and the delivery right after it or after any later stop,
    /// as long as the load in between stays within the capacity.
    /// </summary>
    private void InsertBest(List<int> route, int k)
    {
        int pickup = _stopPoint[2 * k], delivery = _stopPoint[2 * k + 1];
        int n = route.Count;

        // loadAfter[t] = packages on the motorcycle right after stop t.
        var loadAfter = new int[n];
        int load = 0;
        for (int t = 0; t < n; t++)
        {
            load += route[t] % 2 == 0 ? 1 : -1;
            loadAfter[t] = load;
        }

        double bestDelta = double.PositiveInfinity;
        int bestI = 0, bestJ = 0;

        for (int i = 0; i <= n; i++)
        {
            int loadBefore = i == 0 ? 0 : loadAfter[i - 1];
            if (loadBefore + 1 > _options.Capacity) continue; // No room to pick it up here.

            int a = i == 0 ? 0 : _stopPoint[route[i - 1]];
            int b = i < n ? _stopPoint[route[i]] : EndPoint;

            // Delivery right after the pickup: a -> pickup -> delivery -> b.
            double together = Leg(a, pickup) + Leg(pickup, delivery) + (b >= 0 ? Leg(delivery, b) - Leg(a, b) : 0);
            if (together < bestDelta)
            {
                bestDelta = together;
                bestI = i;
                bestJ = i;
            }

            // Pickup between a and b; delivery after the stop route[j] (j >= i).
            double addPickup = Detour(a, pickup, b);
            for (int j = i; j < n; j++)
            {
                if (loadAfter[j] + 1 > _options.Capacity) break; // Carrying it past here is too much.

                int x = _stopPoint[route[j]];
                int y = j + 1 < n ? _stopPoint[route[j + 1]] : EndPoint;
                double total = addPickup + Detour(x, delivery, y);

                if (total < bestDelta)
                {
                    bestDelta = total;
                    bestI = i;
                    bestJ = j + 1;
                }
            }
        }

        route.Insert(bestI, 2 * k);
        route.Insert(bestJ + 1, 2 * k + 1);
    }

    /// <summary>Relocate-package and move-one-stop until neither improves the route. Returns the new cost.</summary>
    private double LocalSearch(List<int> route, double cost)
    {
        bool improved = true;
        while (improved)
        {
            improved = false;

            // 1) Relocate a whole package (pickup + delivery).
            for (int k = 0; k < _packageCount; k++)
            {
                var candidate = new List<int>(route);
                candidate.Remove(2 * k);
                candidate.Remove(2 * k + 1);
                InsertBest(candidate, k);
                double candidateCost = Cost(candidate);
                if (candidateCost < cost - 1e-9)
                {
                    route.Clear();
                    route.AddRange(candidate);
                    cost = candidateCost;
                    improved = true;
                }
            }

            // 2) Move a single stop, keeping "pickup before delivery" (first improvement).
            if (MoveOneStop(route, ref cost)) improved = true;
        }
        return cost;
    }

    private bool MoveOneStop(List<int> route, ref double cost)
    {
        int n = route.Count;
        var rest = new List<int>(n);

        for (int i = 0; i < n; i++)
        {
            int stop = route[i];
            int point = _stopPoint[stop];

            // What we save by taking the stop out: prev -> stop -> next becomes prev -> next.
            int prev = i == 0 ? 0 : _stopPoint[route[i - 1]];
            int next = i + 1 < n ? _stopPoint[route[i + 1]] : EndPoint;
            double saving = Detour(prev, point, next);

            rest.Clear();
            rest.AddRange(route);
            rest.RemoveAt(i);

            int partner = rest.IndexOf(stop ^ 1); // The other stop of the same package.
            bool isPickup = stop % 2 == 0;
            int first = isPickup ? 0 : partner + 1;
            int last = isPickup ? partner : rest.Count;

            for (int j = first; j <= last; j++)
            {
                if (j == i) continue; // Same place it was.

                // What it costs to put the stop between rest[j - 1] and rest[j].
                int a = j == 0 ? 0 : _stopPoint[rest[j - 1]];
                int b = j < rest.Count ? _stopPoint[rest[j]] : EndPoint;
                double added = Detour(a, point, b);

                if (added - saving < -1e-9)
                {
                    rest.Insert(j, stop);
                    if (RespectsCapacity(rest))
                    {
                        route.Clear();
                        route.AddRange(rest);
                        cost = Cost(route);
                        return true;
                    }
                    rest.RemoveAt(j);
                }
            }
        }
        return false;
    }

    /// <summary>Half of the time random packages; the other half, packages close to a random one.</summary>
    private int[] ChoosePackagesToRemove(Random random)
    {
        int count = Math.Min(random.Next(2, Math.Min(8, _packageCount) + 1), _packageCount);

        if (random.NextDouble() < 0.5)
        {
            var all = Enumerable.Range(0, _packageCount).ToArray();
            Shuffle(all, random);
            return all.Take(count).ToArray();
        }

        int seedPackage = random.Next(_packageCount);
        var related = Enumerable.Range(0, _packageCount)
            .OrderBy(k => Relatedness(seedPackage, k))
            .ThenBy(k => k)
            .Take(count)
            .ToArray();
        Shuffle(related, random);
        return related;
    }

    /// <summary>How far apart two packages are (round trip between their closest locations).</summary>
    private double Relatedness(int p, int q)
    {
        double best = double.PositiveInfinity;
        foreach (int a in new[] { _stopPoint[2 * p], _stopPoint[2 * p + 1] })
            foreach (int b in new[] { _stopPoint[2 * q], _stopPoint[2 * q + 1] })
                best = Math.Min(best, Leg(a, b) + Leg(b, a));
        return best;
    }

    private static void Shuffle(int[] items, Random random)
    {
        for (int i = items.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private int ToInternal(Stop stop)
    {
        int k = _packages.Select((p, index) => (p, index)).First(x => x.p.Id == stop.PackageId).index;
        return 2 * k + (stop.Kind == StopKind.Delivery ? 1 : 0);
    }

    /// <summary>Converts the internal route to stops and checks it before handing it out.</summary>
    private List<Stop> CheckedStops(List<int> route)
    {
        var stops = route
            .Select(s =>
            {
                var p = _packages[s / 2];
                return s % 2 == 0
                    ? new Stop(p.Pickup, StopKind.Pickup, p.Id)
                    : new Stop(p.Delivery, StopKind.Delivery, p.Id);
            })
            .ToList();

        if (!IsValid(stops))
        {
            throw new InvalidOperationException("The planner produced an invalid route.");
        }
        return stops;
    }
}

