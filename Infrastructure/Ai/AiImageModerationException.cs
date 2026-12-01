using System.Net;

namespace GroupMeBot.Infrastructure.Ai;

/// <summary>
/// Thrown by an <see cref="IAiImageClient"/> when the provider's safety system refuses
/// the request or its output. Provider-agnostic so callers can react to a refusal (e.g.
/// retry with a tamer prompt) without parsing provider-specific error bodies.
/// </summary>
public sealed class AiImageModerationException : HttpRequestException
{
    public AiImageModerationException(string message, HttpStatusCode? statusCode)
        : base(message, inner: null, statusCode: statusCode)
    {
    }
}
