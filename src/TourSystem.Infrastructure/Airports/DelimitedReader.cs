namespace TourSystem.Infrastructure.Airports;

/// <summary>
/// Lettore CSV secondo RFC 4180: virgolette, virgole dentro i campi, virgolette
/// raddoppiate e a capo dentro un campo quotato — nei nomi degli aeroporti ci
/// sono tutti e quattro, e uno <c>Split(',')</c> sbaglierebbe silenziosamente.
/// Legge in streaming: il file degli aeroporti è 12 MB e non c'è motivo di
/// tenerlo tutto in memoria.
/// </summary>
public static class DelimitedReader
{
    /// <summary>
    /// Restituisce le righe come dizionari intestazione → valore. La prima riga
    /// del file è l'intestazione.
    /// </summary>
    public static IEnumerable<IReadOnlyDictionary<string, string>> ReadRows(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var header = ReadRecord(reader);
        if (header is null)
        {
            yield break;
        }

        while (ReadRecord(reader) is { } fields)
        {
            var row = new Dictionary<string, string>(header.Count, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < header.Count; i++)
            {
                row[header[i]] = i < fields.Count ? fields[i] : string.Empty;
            }

            yield return row;
        }
    }

    private static List<string>? ReadRecord(TextReader reader)
    {
        if (reader.Peek() < 0)
        {
            return null;
        }

        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        var quoted = false;

        while (true)
        {
            var read = reader.Read();

            if (read < 0)
            {
                fields.Add(field.ToString());
                return fields;
            }

            var c = (char)read;

            if (quoted)
            {
                if (c != '"')
                {
                    field.Append(c);
                    continue;
                }

                // Una virgoletta dentro un campo quotato si scrive doppia.
                if (reader.Peek() == '"')
                {
                    reader.Read();
                    field.Append('"');
                    continue;
                }

                quoted = false;
                continue;
            }

            switch (c)
            {
                case '"':
                    quoted = true;
                    break;

                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    break;

                case '\r':
                    break;      // il \n che segue chiude la riga

                case '\n':
                    fields.Add(field.ToString());
                    return fields;

                default:
                    field.Append(c);
                    break;
            }
        }
    }
}
