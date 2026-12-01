using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace GroupMeBot.Infrastructure.Ai.OpenAi;

/// <summary>
/// OpenAI implementation of <see cref="IAiImageClient"/> backed by the Images API.
/// Requests with a reference photo go to /v1/images/edits so the model can keep the
/// person's likeness; requests without one go to /v1/images/generations. Register via
/// <c>OpenAiServiceCollectionExtensions.AddOpenAiImageClient</c>.
/// </summary>
public sealed class OpenAiImageClient : IAiImageClient
{
    private const string GenerationsPath = "/v1/images/generations";
    private const string EditsPath = "/v1/images/edits";

    /// <summary>
    /// The edits endpoint accepts up to 16 input images. We only ever send one (the
    /// crawler's headshot), but clamp so a caller bug can't turn into a 400.
    /// </summary>
    private const int MaxReferenceImages = 16;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly OpenAiOptions _options;

    public OpenAiImageClient(HttpClient httpClient, IOptions<OpenAiOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;

        _httpClient.BaseAddress ??= new Uri(_options.BaseUrl);
        _httpClient.Timeout = _options.Timeout;
        _httpClient.DefaultRequestHeaders.Authorization ??=
            new AuthenticationHeaderValue("Bearer", _options.ApiKey);
    }

    public async Task<AiImageResponse> GenerateImageAsync(
        AiImageRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            throw new ArgumentException("An image prompt is required.", nameof(request));
        }

        var model = request.Model ?? _options.DefaultImageModel;
        var isEdit = request.References.Count > 0;

        var payload = new OpenAiImageRequest
        {
            Model = model,
            Prompt = request.Prompt,
            Size = MapSize(request.AspectRatio) ?? _options.DefaultSize,
            Quality = _options.Quality,
            OutputFormat = _options.OutputFormat,
            OutputCompression = _options.OutputFormat is "jpeg" or "webp" ? _options.OutputCompression : null,
            Moderation = _options.Moderation,
            Images = isEdit
                ? request.References
                    .Take(MaxReferenceImages)
                    .Select(r => new OpenAiImageInput
                    {
                        ImageUrl = $"data:{r.MediaType};base64,{Convert.ToBase64String(r.Data)}"
                    })
                    .ToList()
                : null,
            InputFidelity = isEdit && !string.IsNullOrWhiteSpace(_options.InputFidelity)
                ? _options.InputFidelity
                : null
        };

        using var response = await _httpClient.PostAsJsonAsync(
            isEdit ? EditsPath : GenerationsPath,
            payload,
            JsonOptions,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            // The body is kept in the message so it shows up in the logs.
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var message = $"OpenAI image request failed ({(int)response.StatusCode} {response.ReasonPhrase}): {body}";

            if (IsModerationBlocked(body))
            {
                throw new AiImageModerationException(message, response.StatusCode);
            }

            throw new HttpRequestException(message, inner: null, statusCode: response.StatusCode);
        }

        var result = await response.Content.ReadFromJsonAsync<OpenAiImageResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("OpenAI returned an empty response body.");

        var b64 = result.Data?.FirstOrDefault(d => !string.IsNullOrEmpty(d.B64Json))?.B64Json
            ?? throw new InvalidOperationException("OpenAI returned no image data.");

        return new AiImageResponse(
            Data: Convert.FromBase64String(b64),
            MediaType: MediaTypeFor(result.OutputFormat ?? _options.OutputFormat),
            ModelUsed: model);
    }

    /// <summary>
    /// Maps a provider-agnostic aspect ratio onto one of OpenAI's supported sizes.
    /// Returns null for anything unrecognized so the configured default applies.
    /// </summary>
    internal static string? MapSize(string? aspectRatio) => aspectRatio switch
    {
        "1:1" => "1024x1024",
        "3:2" => "1536x1024",
        "2:3" => "1024x1536",
        _ => null
    };

    /// <summary>
    /// A safety refusal, on either the prompt or the generated image, arrives as a 400
    /// with error.code "moderation_blocked".
    /// </summary>
    private static bool IsModerationBlocked(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<OpenAiErrorResponse>(body, JsonOptions)?.Error?.Code
                == "moderation_blocked";
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string MediaTypeFor(string outputFormat) => outputFormat switch
    {
        "png" => "image/png",
        "webp" => "image/webp",
        _ => "image/jpeg"
    };
}
