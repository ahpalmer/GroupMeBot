using GroupMeBot.Infrastructure.Ai;
using GroupMeBot.Infrastructure.Ai.OpenAi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GroupMeBot.Infrastructure.DependencyInjection;

/// <summary>
/// DI registration helpers for the OpenAI image provider. Kept separate from
/// <see cref="InfrastructureServiceCollectionExtensions"/> so the text and image
/// providers can be swapped independently.
/// </summary>
public static class OpenAiServiceCollectionExtensions
{
    /// <summary>
    /// Registers the OpenAI implementation of <see cref="IAiImageClient"/> using an
    /// inline options configuration callback.
    /// </summary>
    public static IServiceCollection AddOpenAiImageClient(
        this IServiceCollection services,
        Action<OpenAiOptions> configure)
    {
        services.AddOptions<OpenAiOptions>()
            .Configure(configure)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ApiKey),
                "OpenAI:ApiKey is not configured.")
            .ValidateOnStart();
        services.AddHttpClient<IAiImageClient, OpenAiImageClient>();
        return services;
    }

    /// <summary>
    /// Registers the OpenAI implementation of <see cref="IAiImageClient"/> using a
    /// configuration section (defaults to "OpenAI").
    /// </summary>
    public static IServiceCollection AddOpenAiImageClient(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = "OpenAI")
    {
        services.AddOptions<OpenAiOptions>()
            .Bind(configuration.GetRequiredSection(sectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ApiKey),
                $"{sectionName}:ApiKey is not configured.")
            .ValidateOnStart();
        services.AddHttpClient<IAiImageClient, OpenAiImageClient>();
        return services;
    }
}
