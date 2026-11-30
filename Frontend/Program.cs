// Program.cs  (Workshop 5: courier route with pickups and deliveries)
// Usage: dotnet run -- <city.txt> <packages.txt> <start> [capacity] [--return]
using System.Diagnostics;
using Backend;

string cityPath, packagesPath, start;
int capacity = int.MaxValue;
bool returnToStart = false;

var positional = args.Where(a => !a.StartsWith("--")).ToList();
var flags = args.Where(a => a.StartsWith("--")).Select(a => a.ToLowerInvariant()).ToList();

if (flags.Any(f => f != "--return" && f != "--regreso") || positional.Count is not (0 or 3 or 4))
{
    Console.WriteLine("Uso: dotnet run -- <city.txt> <packages.txt> <posición inicial> [capacidad] [--regreso]");
    Console.WriteLine("     (o sin argumentos para escribir los datos por consola)");
    return 1;
}

if (positional.Count == 0)
{
    cityPath = Ask("Ruta del archivo del mapa (city.txt): ");
    packagesPath = Ask("Ruta del archivo de paquetes (packages.txt): ");
    start = Ask("Posición inicial del domiciliario: ");
    string capacityText = Ask("Capacidad de la moto (Enter = sin límite): ");
    if (capacityText.Length > 0 && !TryReadCapacity(capacityText, out capacity)) return 1;
    returnToStart = Ask("¿Debe regresar a la posición inicial al final? (s/N): ").StartsWith("s", StringComparison.OrdinalIgnoreCase);
}
else
{
    (cityPath, packagesPath, start) = (positional[0], positional[1], positional[2].Trim());
    if (positional.Count == 4 && !TryReadCapacity(positional[3], out capacity)) return 1;
    returnToStart = flags.Count > 0;
}

try
{
    var (city, info) = CityFile.Load(ResolvePath(cityPath));
    var packages = PackageFile.Load(ResolvePath(packagesPath), city);

    var clock = Stopwatch.StartNew();
    var planner = new RoutePlanner(city, packages, start, new RouteOptions(capacity, returnToStart));
    var greedy = planner.PlanNearestNeighbor();
    var comparison = new List<(string, double, double)>
    {
        ("Vecino más cercano (sin mejoras)", planner.TotalDistance(greedy), clock.Elapsed.TotalSeconds),
    };

    clock.Restart();
    var route = planner.Plan();
    comparison.Add(("Inserción + búsqueda local + reinicios", planner.TotalDistance(route), clock.Elapsed.TotalSeconds));

    if (packages.Count <= RoutePlanner.MaxPackagesForExact)
    {
        clock.Restart();
        var exact = planner.PlanExact();
        comparison.Add(("Exacta (backtracking con poda)", planner.TotalDistance(exact), clock.Elapsed.TotalSeconds));
    }

    // Final checks (section 8.5): the route is valid and the printed total is the sum of the legs.
    if (!planner.IsValid(route)) throw new InvalidOperationException("La ruta calculada no es válida.");

    var printer = new RoutePrinter(planner, start);
    Console.WriteLine(printer.Format(route, info, packages.Count));
    Console.WriteLine(RoutePrinter.FormatComparison(comparison));

    printer.Export(route, "route.txt");
    Console.WriteLine("La ruta también se guardó en route.txt");
    return 0;
}
catch (InputFileException ex)
{
    Console.WriteLine($"Error en los datos: {ex.Message}");
    return 2;
}

static string Ask(string prompt)
{
    Console.Write(prompt);
    return Console.ReadLine()?.Trim() ?? "";
}

static bool TryReadCapacity(string text, out int capacity)
{
    if (int.TryParse(text, out capacity) && capacity > 0) return true;
    Console.WriteLine($"Error en los datos: la capacidad \"{text}\" no es un entero mayor que 0.");
    return false;
}

// Relative paths are looked up in the current folder and, if not there, next to the executable
// (the .txt files are copied to the output folder), so the program also runs from the solution root.
static string ResolvePath(string path)
{
    if (File.Exists(path) || Path.IsPathRooted(path)) return path;
    string besideExe = Path.Combine(AppContext.BaseDirectory, path);
    return File.Exists(besideExe) ? besideExe : path;
}
Console.WriteLine("Hello, World!");
