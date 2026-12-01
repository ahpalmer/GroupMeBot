using System.Net;
using System.Text;
using System.Text.Json;
using GroupMeBot.Infrastructure.Ai;
using GroupMeBot.Infrastructure.Ai.OpenAi;
using Microsoft.Extensions.Options;

namespace GroupMeBot.Tests;

[TestClass]
public class OpenAiImageClientTests
{
    private static readonly byte[] GeneratedImage = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x01 };
    private static readonly byte[] Headshot = new byte[] { 0x10, 0x20, 0x30 };

    private static string SuccessJson =>
        $$"""{"created":1,"data":[{"b64_json":"{{Convert.ToBase64String(GeneratedImage)}}"}],"output_format":"jpeg"}""";

    [TestMethod]
    public async Task Generate_WithoutReference_PostsToGenerationsWithBearerAuth()
    {
        var handler = new CapturingHandler(HttpStatusCode.OK, SuccessJson);
        var client = CreateClient(handler);

        var result = await client.GenerateImageAsync(new AiImageRequest { Prompt = "a trophy" });

        Assert.AreEqual("https://api.openai.com/v1/images/generations", handler.RequestUri!.ToString());
        Assert.AreEqual("Bearer test-key", handler.Authorization);

        var body = handler.Body!.RootElement;
        Assert.AreEqual("gpt-image-2.6-sunburst", body.GetProperty("model").GetString());
        Assert.AreEqual("a trophy", body.GetProperty("prompt").GetString());
        Assert.AreEqual("1024x1024", body.GetProperty("size").GetString());
        Assert.AreEqual("high", body.GetProperty("quality").GetString());
        Assert.AreEqual("jpeg", body.GetProperty("output_format").GetString());
        Assert.IsFalse(body.TryGetProperty("images", out _));
        Assert.IsFalse(body.TryGetProperty("response_format", out _), "GPT image models reject response_format");

        CollectionAssert.AreEqual(GeneratedImage, result.Data);
        Assert.AreEqual("image/jpeg", result.MediaType);
    }

    [TestMethod]
    public async Task Generate_WithReference_PostsToEditsWithDataUrl()
    {
        var handler = new CapturingHandler(HttpStatusCode.OK, SuccessJson);
        var client = CreateClient(handler);

        await client.GenerateImageAsync(new AiImageRequest
        {
            Prompt = "caricature",
            References = new[] { new AiImageReference(Headshot, "image/jpeg") }
        });

        Assert.AreEqual("https://api.openai.com/v1/images/edits", handler.RequestUri!.ToString());

        var images = handler.Body!.RootElement.GetProperty("images");
        Assert.AreEqual(1, images.GetArrayLength());
        Assert.AreEqual(
            "data:image/jpeg;base64," + Convert.ToBase64String(Headshot),
            images[0].GetProperty("image_url").GetString());

        // Not supported on every model, so it's only sent when configured
        Assert.IsFalse(handler.Body.RootElement.TryGetProperty("input_fidelity", out _));
    }

    [TestMethod]
    public async Task Generate_InputFidelityConfigured_SentOnEditsOnly()
    {
        var editHandler = new CapturingHandler(HttpStatusCode.OK, SuccessJson);
        await CreateClient(editHandler, o => o.InputFidelity = "high").GenerateImageAsync(new AiImageRequest
        {
            Prompt = "caricature",
            References = new[] { new AiImageReference(Headshot, "image/jpeg") }
        });
        Assert.AreEqual("high", editHandler.Body!.RootElement.GetProperty("input_fidelity").GetString());

        var generateHandler = new CapturingHandler(HttpStatusCode.OK, SuccessJson);
        await CreateClient(generateHandler, o => o.InputFidelity = "high")
            .GenerateImageAsync(new AiImageRequest { Prompt = "a trophy" });
        Assert.IsFalse(generateHandler.Body!.RootElement.TryGetProperty("input_fidelity", out _));
    }

    [TestMethod]
    public async Task Generate_AspectRatio_MapsToSupportedSize()
    {
        var handler = new CapturingHandler(HttpStatusCode.OK, SuccessJson);
        await CreateClient(handler).GenerateImageAsync(new AiImageRequest { Prompt = "wide", AspectRatio = "3:2" });

        Assert.AreEqual("1536x1024", handler.Body!.RootElement.GetProperty("size").GetString());
    }

    [TestMethod]
    public async Task Generate_ModerationBlocked_ThrowsModerationExceptionWithBodyInMessage()
    {
        const string error = """{"error":{"type":"image_generation_user_error","code":"moderation_blocked","moderation_details":{"moderation_stage":"output","categories":["sexual"]}}}""";
        var client = CreateClient(new CapturingHandler(HttpStatusCode.BadRequest, error));

        var ex = await Assert.ThrowsExactlyAsync<AiImageModerationException>(
            () => client.GenerateImageAsync(new AiImageRequest { Prompt = "something spicy" }));

        StringAssert.Contains(ex.Message, "moderation_blocked");
        Assert.AreEqual(HttpStatusCode.BadRequest, ex.StatusCode);
    }

    [TestMethod]
    [DataRow("""{"error":{"type":"invalid_request_error","code":"invalid_value"}}""")]
    [DataRow("not json")]
    public async Task Generate_OtherError_ThrowsPlainHttpRequestException(string error)
    {
        var client = CreateClient(new CapturingHandler(HttpStatusCode.BadRequest, error));

        var ex = await Assert.ThrowsExactlyAsync<HttpRequestException>(
            () => client.GenerateImageAsync(new AiImageRequest { Prompt = "a trophy" }));

        Assert.AreEqual(HttpStatusCode.BadRequest, ex.StatusCode);
    }

    [TestMethod]
    public async Task Generate_NoImageData_Throws()
    {
        var client = CreateClient(new CapturingHandler(HttpStatusCode.OK, """{"created":1,"data":[]}"""));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => client.GenerateImageAsync(new AiImageRequest { Prompt = "a trophy" }));
    }

    private static OpenAiImageClient CreateClient(HttpMessageHandler handler, Action<OpenAiOptions>? configure = null)
    {
        var options = new OpenAiOptions { ApiKey = "test-key" };
        configure?.Invoke(options);
        return new OpenAiImageClient(new HttpClient(handler), Options.Create(options));
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _responseJson;

        public CapturingHandler(HttpStatusCode status, string responseJson)
        {
            _status = status;
            _responseJson = responseJson;
        }

        public Uri? RequestUri { get; private set; }
        public string? Authorization { get; private set; }
        public JsonDocument? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            Body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));

            return new HttpResponseMessage(_status)
            {
                Content = new StringContent(_responseJson, Encoding.UTF8, "application/json")
            };
        }
    }
}
