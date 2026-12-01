namespace GroupMeBot.Infrastructure.Ai.OpenAi;

/// <summary>
/// Configuration for the OpenAI implementation of <see cref="IAiImageClient"/>.
/// Bind from configuration (e.g. "OpenAI" section) or configure via DI extension.
/// </summary>
public sealed class OpenAiOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.openai.com";

    /// <summary>
    /// Model id used when <see cref="AiImageRequest.Model"/> is not set. Sunburst is
    /// OpenAI's detail-oriented image tier; gpt-image-2.6-flare is the faster one.
    /// </summary>
    public string DefaultImageModel { get; set; } = "gpt-image-2.6-sunburst";

    /// <summary>
    /// Output format requested from the API: "jpeg", "png" or "webp". GroupMe's image
    /// service accepts JPEG and PNG; JPEG keeps the upload small.
    /// </summary>
    public string OutputFormat { get; set; } = "jpeg";

    /// <summary>
    /// JPEG/WebP compression level, 0-100. Ignored for PNG.
    /// </summary>
    public int OutputCompression { get; set; } = 90;

    /// <summary>
    /// Rendering quality: "low", "medium", "high" or "auto". The main cost lever —
    /// "high" renders the in-image achievement title most reliably.
    /// </summary>
    public string Quality { get; set; } = "high";

    /// <summary>
    /// Size used when <see cref="AiImageRequest.AspectRatio"/> is not set or not
    /// recognized.
    /// </summary>
    public string DefaultSize { get; set; } = "1024x1024";

    /// <summary>
    /// Content moderation strictness: "auto" (default) or "low".
    /// </summary>
    public string Moderation { get; set; } = "auto";

    /// <summary>
    /// Optional input_fidelity for reference-image edits ("high" or "low"). OpenAI
    /// documents it for gpt-image-1.5 only and says to omit it for gpt-image-2, so it is
    /// left out of the request unless set. Pair "high" with gpt-image-1.5 if likenesses
    /// come out weak on the default model.
    /// </summary>
    public string? InputFidelity { get; set; }

    /// <summary>
    /// HTTP timeout for a single generation. High-quality renders can exceed
    /// HttpClient's default 100 seconds.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(3);
}
