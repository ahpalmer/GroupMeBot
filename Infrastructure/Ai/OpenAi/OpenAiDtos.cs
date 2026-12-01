using System.Text.Json.Serialization;

namespace GroupMeBot.Infrastructure.Ai.OpenAi;

// Internal wire-format DTOs for the OpenAI Images API (POST /v1/images/generations and
// POST /v1/images/edits). Kept internal so callers depend only on the provider-agnostic
// types in GroupMeBot.Infrastructure.Ai.

/// <summary>
/// Request body shared by generations and edits. <see cref="Images"/> is only set for
/// edits; null properties are omitted by the serializer's null-ignore policy.
/// </summary>
internal sealed class OpenAiImageRequest
{
    [JsonPropertyName("model")] public string Model { get; set; } = string.Empty;
    [JsonPropertyName("prompt")] public string Prompt { get; set; } = string.Empty;
    [JsonPropertyName("images")] public List<OpenAiImageInput>? Images { get; set; }
    [JsonPropertyName("size")] public string? Size { get; set; }
    [JsonPropertyName("quality")] public string? Quality { get; set; }
    [JsonPropertyName("output_format")] public string? OutputFormat { get; set; }
    [JsonPropertyName("output_compression")] public int? OutputCompression { get; set; }
    [JsonPropertyName("moderation")] public string? Moderation { get; set; }
    [JsonPropertyName("input_fidelity")] public string? InputFidelity { get; set; }
    [JsonPropertyName("n")] public int N { get; set; } = 1;
}

/// <summary>
/// A reference image for an edit, sent inline as a base64 data URL.
/// </summary>
internal sealed class OpenAiImageInput
{
    [JsonPropertyName("image_url")] public string ImageUrl { get; set; } = string.Empty;
}

internal sealed class OpenAiImageResponse
{
    [JsonPropertyName("data")] public List<OpenAiImageData>? Data { get; set; }
    [JsonPropertyName("output_format")] public string? OutputFormat { get; set; }
}

internal sealed class OpenAiImageData
{
    [JsonPropertyName("b64_json")] public string? B64Json { get; set; }
}

/// <summary>
/// Error envelope returned on a non-success status. Only the code is read, to tell a
/// moderation refusal apart from other failures.
/// </summary>
internal sealed class OpenAiErrorResponse
{
    [JsonPropertyName("error")] public OpenAiError? Error { get; set; }
}

internal sealed class OpenAiError
{
    [JsonPropertyName("code")] public string? Code { get; set; }
}
