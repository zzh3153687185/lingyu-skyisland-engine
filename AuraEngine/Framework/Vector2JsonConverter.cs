using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraEngine.Framework;

public class Vector2JsonConverter : JsonConverter<vec2>
{
    public override vec2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.StartObject => ReadFromObject(ref reader),
            JsonTokenType.StartArray => ReadFromArray(ref reader),
            JsonTokenType.String => ReadFromString(reader.GetString()!),
            _ => throw new JsonException($"Cannot transform {reader.TokenType} to vec2"),
        };
    }

    public override void Write(Utf8JsonWriter writer, vec2 value, JsonSerializerOptions options)
    { 
        writer.WriteStartObject();
        writer.WriteNumber("x", value.X);
        writer.WriteNumber("y", value.Y);
        writer.WriteEndObject();
    }

    private vec2 ReadFromObject(ref Utf8JsonReader reader)
    {
        float x = 0, y = 0;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                return new vec2(x, y);

            if (reader.TokenType == JsonTokenType.PropertyName)
            {
                string propertyName = reader.GetString();
                reader.Read();

                switch (propertyName.ToLowerInvariant())
                {
                    case "x":
                        x = reader.GetSingle();
                        break;
                    case "y":
                        y = reader.GetSingle();
                        break; 
                    default:
                        reader.Skip();
                        break;
                }
            }
        }

        throw new JsonException("Invalid vec2 JSON format");
    }

    private vec2 ReadFromArray(ref Utf8JsonReader reader)
    {
        float[] values = new float[2];
        int index = 0;

        while (reader.Read() && index < 2)
        {
            if (reader.TokenType == JsonTokenType.EndArray)
                break;

            values[index++] = reader.GetSingle();
        }

        return new vec2(values[0], values[1]);
    }

    private vec2 ReadFromString(string str)
    { 
        var parts = str.Split(',');
        if (parts.Length == 2 &&
            float.TryParse(parts[0], out float x) &&
            float.TryParse(parts[1], out float y))
        {
            return new vec2(x, y);
        }

        throw new JsonException($"Cannot transform '{str}' to vec2");
    }
}