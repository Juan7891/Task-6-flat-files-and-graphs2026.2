// Backend/PackageFile.cs
namespace Backend;

/// <summary>
/// Loads packages.txt (location,action,package) and groups the tasks by package.
/// The lines may come in any order: a delivery can appear before its pickup.
/// </summary>
public static class PackageFile
{
    public static List<Package> Load(string path, Graph<string> city)
    {
        // Package id -> (pickup location, line) and (delivery location, line).
        var pickups = new Dictionary<int, (string Location, int Line)>();
        var deliveries = new Dictionary<int, (string Location, int Line)>();

        foreach (var (line, fields, raw) in FlatFile.ReadRecords(path))
        {
            if (fields.Length != 3)
            {
                throw new InputFileException(
                    $"Se esperaban 3 campos (ubicación,acción,paquete) y hay {fields.Length}: \"{raw}\".", path, line);
            }

            string location = fields[0];
            if (!city.ContainsVertex(location))
            {
                throw new InputFileException($"La ubicación \"{location}\" no existe en el mapa.", path, line);
            }

            if (!int.TryParse(fields[2], out int id) || id <= 0)
            {
                throw new InputFileException(
                    $"El número de paquete \"{fields[2]}\" no es un entero mayor que 0.", path, line);
            }

            Dictionary<int, (string, int)> target;
            string actionName;
            if (fields[1].Equals("Pickup", StringComparison.OrdinalIgnoreCase))
            {
                target = pickups;
                actionName = "recogida";
            }
            else if (fields[1].Equals("Delivery", StringComparison.OrdinalIgnoreCase))
            {
                target = deliveries;
                actionName = "entrega";
            }
            else
            {
                throw new InputFileException(
                    $"La acción \"{fields[1]}\" no es válida: debe ser Pickup o Delivery.", path, line);
            }

            if (target.TryGetValue(id, out var previous))
            {
                throw new InputFileException(
                    $"El paquete {id} tiene dos líneas de {actionName} (la otra está en la línea {previous.Item2}).",
                    path, line);
            }
            target[id] = (location, line);
        }

        foreach (int id in deliveries.Keys.Where(id => !pickups.ContainsKey(id)).Order())
        {
            throw new InputFileException($"Al paquete {id} le falta la línea de recogida (Pickup).", path, deliveries[id].Line);
        }
        foreach (int id in pickups.Keys.Where(id => !deliveries.ContainsKey(id)).Order())
        {
            throw new InputFileException($"Al paquete {id} le falta la línea de entrega (Delivery).", path, pickups[id].Line);
        }
        if (pickups.Count == 0)
        {
            throw new InputFileException("El archivo no tiene ningún paquete.", path);
        }

        return pickups.Keys
            .Order()
            .Select(id => new Package(id, pickups[id].Location, deliveries[id].Location))
            .ToList();
    }
}

