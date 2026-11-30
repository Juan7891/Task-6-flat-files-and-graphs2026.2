// Backend/CityFile.cs
using System.Globalization;

namespace Backend;

/// <summary>Summary of the loaded map, used in the header of the output.</summary>
public record CityInfo(int Locations, int Streets, int OneWayStreets);

/// <summary>
/// Loads city.txt into a directed, weighted graph.
/// Line format: from,to,distance_in_meters,direction (TwoWay | OneWay).
/// A TwoWay street becomes two edges (one per direction); a OneWay street becomes one edge.
/// </summary>
public static class CityFile
{
    public static (Graph<string> Graph, CityInfo Info) Load(string path)
    {
        var graph = new Graph<string>(directed: true);
        var seenStreets = new Dictionary<string, int>(); // "A|B" (sorted) -> line where it appeared.
        int streets = 0, oneWay = 0;

        foreach (var (line, fields, raw) in FlatFile.ReadRecords(path))
        {
            if (fields.Length != 4)
            {
                throw new InputFileException(
                    $"Se esperaban 4 campos (from,to,distancia,sentido) y hay {fields.Length}: \"{raw}\".", path, line);
            }

            string from = fields[0], to = fields[1];
            if (from.Length == 0 || to.Length == 0)
            {
                throw new InputFileException($"El nombre de una ubicación está vacío: \"{raw}\".", path, line);
            }
            if (from == to)
            {
                throw new InputFileException($"La calle empieza y termina en la misma ubicación ({from}).", path, line);
            }

            if (!double.TryParse(fields[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double meters)
                || double.IsNaN(meters) || double.IsInfinity(meters) || meters <= 0)
            {
                throw new InputFileException(
                    $"La distancia \"{fields[2]}\" no es un número positivo.", path, line);
            }

            bool twoWay;
            if (fields[3].Equals("TwoWay", StringComparison.OrdinalIgnoreCase)) twoWay = true;
            else if (fields[3].Equals("OneWay", StringComparison.OrdinalIgnoreCase)) twoWay = false;
            else
            {
                throw new InputFileException(
                    $"El sentido \"{fields[3]}\" no es válido: debe ser TwoWay u OneWay.", path, line);
            }

            // A,B and B,A are the same street, whatever their direction.
            string key = string.CompareOrdinal(from, to) < 0 ? $"{from}|{to}" : $"{to}|{from}";
            if (seenStreets.TryGetValue(key, out int firstLine))
            {
                throw new InputFileException(
                    $"La calle entre {from} y {to} está repetida (ya aparece en la línea {firstLine}).", path, line);
            }
            seenStreets[key] = line;

            graph.AddEdge(from, to, meters);
            if (twoWay) graph.AddEdge(to, from, meters);
            else oneWay++;
            streets++;
        }

        if (streets == 0)
        {
            throw new InputFileException("El archivo no tiene ninguna calle.", path);
        }

        return (graph, new CityInfo(graph.VertexCount, streets, oneWay));
    }
}

