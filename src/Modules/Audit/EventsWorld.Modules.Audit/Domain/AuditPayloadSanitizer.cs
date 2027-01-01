using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EventsWorld.Modules.Audit.Domain;

/// <summary>
/// Serializes audit <c>before</c>/<c>after</c> snapshots to JSON while removing secrets and file storage keys
/// (passwords, tokens, API keys, object/R2 keys, signed URLs). Participant profile fields such as email,
/// full name, phone, and form answers are intentionally preserved for FR-03.7 traceability.
/// </summary>
internal static partial class AuditPayloadSanitizer
{
    public const string Redacted = "[REDACTED]";
    public const string RedactedToken = "[REDACTED_TOKEN]";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    /// <summary>
    /// Normalized fragments (lowercase, without separators) that identify secret or file-key properties.
    /// </summary>
    private static readonly string[] SensitiveKeyFragments =
    [
        "password",
        "passwd",
        "token",
        "secret",
        "authorization",
        "apikey",
        "cookie",
        "objectkey",
        "r2key",
        "filekey",
        "accesskey",
        "signedurl",
        "credential",
        "privatekey",
    ];

    [GeneratedRegex(@"(?i)\b(bearer\s+)[A-Za-z0-9\-._~+/]+=*")]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*")]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"(?i)(""?(?:access_token|refresh_token|token|password|passwd|secret|authorization|api_?key|object_?key|r2_?key|file_?key|signed_?url)""?\s*[:=]\s*""?)[^""\s,;&]+(""?)")]
    private static partial Regex SecretKeyValueRegex();

    public static string? SanitizeToJson(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            try
            {
                var parsed = JsonNode.Parse(raw);
                if (parsed is null)
                {
                    return null;
                }

                SanitizeNode(parsed);
                return parsed.ToJsonString(SerializerOptions);
            }
            catch (JsonException)
            {
                return JsonSerializer.Serialize(MaskString(raw), SerializerOptions);
            }
        }

        var node = value as JsonNode ?? JsonSerializer.SerializeToNode(value, value.GetType(), SerializerOptions);
        if (node is null)
        {
            return null;
        }

        SanitizeNode(node);
        return node.ToJsonString(SerializerOptions);
    }

    internal static bool IsSensitiveKey(string propertyName)
    {
        var normalized = propertyName
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);

        return SensitiveKeyFragments.Any(fragment =>
            normalized.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }

    private static void SanitizeNode(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(pair => pair.Key).ToList())
                {
                    if (IsSensitiveKey(key))
                    {
                        obj[key] = Redacted;
                        continue;
                    }

                    if (obj[key] is { } child)
                    {
                        if (child is JsonValue childValue && childValue.TryGetValue<string>(out var stringValue))
                        {
                            obj[key] = MaskString(stringValue);
                        }
                        else
                        {
                            SanitizeNode(child);
                        }
                    }
                }

                break;

            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is { } item)
                    {
                        if (item is JsonValue itemValue && itemValue.TryGetValue<string>(out var stringItem))
                        {
                            array[i] = MaskString(stringItem);
                        }
                        else
                        {
                            SanitizeNode(item);
                        }
                    }
                }

                break;
        }
    }

    private static string MaskString(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return input;
        }

        var masked = BearerTokenRegex().Replace(input, $"$1{RedactedToken}");
        masked = JwtRegex().Replace(masked, RedactedToken);
        masked = SecretKeyValueRegex().Replace(masked, $"$1{RedactedToken}$2");
        return masked;
    }
}
