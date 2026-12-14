using System.Text.Json;
using System.Text.Json.Serialization;

namespace Winhance.Core.Features.Common.Converters;

// Backward compatibility: older config files serialized AppxPackageName as a plain string.
public class StringOrStringArrayConverter : JsonConverter<string[]?>
{
    public override string[]? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        if (reader.TokenType == JsonTokenType.String)
        {
            var value = reader.GetString();
            return value != null ? new[] { value } : null;
        }

        if (reader.TokenType == JsonTokenType.StartArray)
            return [.. JsonSerializer.Deserialize<string?[]>(ref reader, options)?.OfType<string>() ?? []];

        throw new JsonException($"Unexpected token type {reader.TokenType} when reading string array.");
    }

    public override void Write(Utf8JsonWriter writer, string[]? value, JsonSerializerOptions options)
    {
        if (value == null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        foreach (var item in value)
        {
            writer.WriteStringValue(item);
        }
        writer.WriteEndArray();
    }
}
