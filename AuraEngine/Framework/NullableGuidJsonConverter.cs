namespace AuraEngine.Framework;

using System;
using System.Buffers;
using System.Buffers.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public class NullableGuidJsonConverter : JsonConverter<Guid?>
{ 
    private static readonly GuidJsonConverter _guidConverter = new();

    public override Guid? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    { 
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }
         
        if (reader.TokenType == JsonTokenType.String)
        {
            ReadOnlySpan<byte> span = reader.HasValueSequence
                ? reader.ValueSequence.ToArray()
                : reader.ValueSpan;
             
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

        throw new JsonException($"Invalid Guid format or null expected");
    }

    public override void Write(Utf8JsonWriter writer, Guid? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        { 
            Span<byte> buffer = stackalloc byte[32];

            if (value.Value.TryFormat(buffer, out int bytesWritten, "N"))
            {
                writer.WriteStringValue(buffer[..bytesWritten]);
            }
            else
            {
                writer.WriteStringValue(value.Value.ToString("N"));
            }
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
