using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Framework;

using System;
using System.Buffers;
using System.Buffers.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public class GuidJsonConverter : JsonConverter<Guid>
{
    public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        ReadOnlySpan<byte> span = reader.HasValueSequence
            ? reader.ValueSequence.ToArray()
            : reader.ValueSpan;

        if (reader.TokenType == JsonTokenType.String)
        { 
            if (span.Length == 32 && IsHexSpan(span))
            { 
                if (Utf8Parser.TryParse(span, out Guid guid, out _, 'N'))
                    return guid;
            } 
            else if (Guid.TryParse(span, out Guid guid))
            {
                return guid;
            }
        }

        throw new JsonException($"Invalid Guid format");
    }

    public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options)
    { 
        Span<byte> buffer = stackalloc byte[32];
         
        if (value.TryFormat(buffer, out int bytesWritten, "N"))
        {
            writer.WriteStringValue(buffer[..bytesWritten]);
        }
        else
        { 
            writer.WriteStringValue(value.ToString("N"));
        }
    }

    private static bool IsHexSpan(ReadOnlySpan<byte> span)
    { 
        for (int i = 0; i < span.Length; i++)
        {
            byte b = span[i];
            if (!((b >= '0' && b <= '9') ||
                  (b >= 'A' && b <= 'F') ||
                  (b >= 'a' && b <= 'f')))
            {
                return false;
            }
        }
        return true;
    }
}