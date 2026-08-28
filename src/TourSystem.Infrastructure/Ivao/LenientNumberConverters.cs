using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TourSystem.Infrastructure.Ivao;

/// <summary>
/// Legge un numero opzionale dall'API IVAO senza farsi fermare da come è
/// scritto.
/// <para>
/// Non è pignoleria: <b>la stessa richiesta, ripetuta, torna diversa</b>. In una
/// chiamata a <c>/v2/airports/all</c> i campi mancanti sono <c>null</c>, in
/// quella dopo sono <c>""</c> — verificato il 28/08/2026 su due estrazioni a
/// un'ora di distanza. Un deserializzatore rigido fa fallire l'allineamento
/// dell'intero catalogo per un campo che non ci serviva.
/// </para>
/// <para>
/// Ciò che non si sa leggere diventa <c>null</c>, che è la verità: quel dato non
/// ce l'abbiamo.
/// </para>
/// </summary>
public sealed class LenientInt32Converter : JsonConverter<int?>
{
    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;

            case JsonTokenType.Number:
                return reader.TryGetInt32(out var value) ? value : null;

            case JsonTokenType.String:
                return int.TryParse(
                    reader.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : null;

            default:
                // Un array o un oggetto dove ci aspettavamo un numero: va
                // SALTATO, non ignorato. Restituire null lasciando il lettore
                // sulla parentesi aperta fa fallire l'intera deserializzazione
                // con «read too much or not enough» — cioe' esattamente il
                // danno che questo convertitore esiste per evitare.
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);

        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteNumberValue(value.Value);
        }
    }
}

/// <inheritdoc cref="LenientInt32Converter"/>
public sealed class LenientDoubleConverter : JsonConverter<double?>
{
    public override double? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;

            case JsonTokenType.Number:
                return reader.TryGetDouble(out var value) ? Finito(value) : null;

            case JsonTokenType.String:
                return double.TryParse(
                    reader.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                    ? Finito(parsed)
                    : null;

            default:
                // Vedi LenientInt32Converter: saltare, non ignorare.
                reader.Skip();
                return null;
        }
    }

    /// <summary>
    /// <c>double.TryParse</c> non fallisce in overflow: <c>"1e400"</c> torna
    /// <c>true</c> con ±∞. Un infinito in una colonna <c>DOUBLE</c> lo rifiuta
    /// MariaDB (1264), e a fallire sarebbe l'allineamento dell'intero catalogo —
    /// per un campo che non ci serviva. Un numero che non e' un numero e' un
    /// dato che non abbiamo.
    /// </summary>
    private static double? Finito(double value) =>
        double.IsFinite(value) ? value : null;

    public override void Write(Utf8JsonWriter writer, double? value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);

        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteNumberValue(value.Value);
        }
    }
}
