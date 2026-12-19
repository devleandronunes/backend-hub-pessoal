using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HubPessoal.Api.Json;

public class TimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    private const string OutputFormat = "HH:mm";
    private static readonly string[] InputFormats = ["HH:mm", "HH:mm:ss"];

    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (TimeOnly.TryParseExact(text, InputFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return value;
        }

        throw new JsonException("Horário inválido. Use o formato HH:mm.");
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(OutputFormat, CultureInfo.InvariantCulture));
}
