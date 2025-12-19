using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Framework;

public class DictionaryVec2iConverter<TValue> : JsonConverter<Dictionary<vec2i, TValue>> 
{
    public override Dictionary<vec2i, TValue> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var dictionary = new Dictionary<vec2i, TValue>();

        using (var doc = JsonDocument.ParseValue(ref reader))
        {
            foreach (var property in doc.RootElement.EnumerateObject())
            {
                var point = ParsePoint(property.Name);
                var value = JsonSerializer.Deserialize<TValue>(
                    property.Value.GetRawText(),
                    options);
                dictionary[point] = value;
            }
        }

        return dictionary;
    }

    public override void Write(
        Utf8JsonWriter writer,
        Dictionary<vec2i, TValue> value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        foreach (var kvp in value)
        {
            var keyString = $"{kvp.Key.X},{kvp.Key.Y}";
            writer.WritePropertyName(keyString);
            JsonSerializer.Serialize(writer, kvp.Value, options);
        }

        writer.WriteEndObject();
    }

    private static vec2i ParsePoint(string str)
    {
        var parts = str.Split(',');
        if (parts.Length == 2 &&
            int.TryParse(parts[0], out var x) &&
            int.TryParse(parts[1], out var y))
        {
            return new vec2i(x, y);
        }
        return vec2i.Zero;
    }
}