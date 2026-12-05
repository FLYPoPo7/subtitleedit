using System.Net;
using System.Text;
using System.Text.Json;
using Nikse.SubtitleEdit.Features.Tools.AiReview;

namespace UITests.Features.Tools.AiReview;

public class AiReviewNativeClientTests
{
    private sealed class ReplyHandler(string reply, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string Url = string.Empty;
        public string Body = string.Empty;
        public Dictionary<string, string> Headers = new(StringComparer.OrdinalIgnoreCase);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
            return new HttpResponseMessage(status) { Content = new StringContent(reply, Encoding.UTF8, "application/json") };
        }
    }

    [Theory]
    [InlineData(AiReviewApiProtocol.Gemini,
        "{\"candidates\":[{\"content\":{\"parts\":[{\"thought\":true,\"text\":\"reasoning\"},{\"text\":\"answer\"}]}}]}", "x-goog-api-key")]
    [InlineData(AiReviewApiProtocol.Anthropic,
        "{\"content\":[{\"type\":\"thinking\",\"thinking\":\"reasoning\"},{\"type\":\"text\",\"text\":\"answer\"}]}", "x-api-key")]
    [InlineData(AiReviewApiProtocol.Responses,
        "{\"output\":[{\"type\":\"search_results\"},{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"answer\"}]}]}", "Authorization")]
    [InlineData(AiReviewApiProtocol.Ollama, "{\"response\":\"answer\"}", "Authorization")]
    public async Task ChatAsync_UsesNativeEndpointAuthenticationAndAnswer(AiReviewApiProtocol protocol, string reply, string keyHeader)
    {
        var handler = new ReplyHandler(reply);
        using var client = new AiReviewClient(new HttpClient(handler)) { Protocol = protocol };
        var url = protocol == AiReviewApiProtocol.Gemini ? "https://test.example/v1beta/models" : "https://test.example/api/generate";

        var answer = await client.ChatAsync(url, "test-model", "校对字幕", "错字。", CancellationToken.None, "my-key");

        Assert.Equal("answer", answer);
        Assert.Equal(keyHeader == "Authorization" ? "Bearer my-key" : "my-key", handler.Headers[keyHeader]);
        if (keyHeader != "Authorization")
        {
            Assert.False(handler.Headers.ContainsKey("Authorization"));
        }

        using var request = JsonDocument.Parse(handler.Body);
        Assert.DoesNotContain("temperature", handler.Body);
        switch (protocol)
        {
            case AiReviewApiProtocol.Gemini:
                Assert.Equal(url + "/test-model:generateContent", handler.Url);
                Assert.Equal("校对字幕\n\n错字。", request.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
                break;
            case AiReviewApiProtocol.Anthropic:
                Assert.Equal("2023-06-01", handler.Headers["anthropic-version"]);
                Assert.Equal("校对字幕", request.RootElement.GetProperty("system").GetString());
                Assert.True(request.RootElement.GetProperty("max_tokens").GetInt32() > 0);
                break;
            case AiReviewApiProtocol.Responses:
                Assert.Equal("校对字幕", request.RootElement.GetProperty("instructions").GetString());
                Assert.Equal("错字。", request.RootElement.GetProperty("input").GetString());
                break;
            case AiReviewApiProtocol.Ollama:
                Assert.Equal("错字。", request.RootElement.GetProperty("prompt").GetString());
                Assert.False(request.RootElement.GetProperty("stream").GetBoolean());
                break;
        }
    }

    [Theory]
    [InlineData(AiReviewApiProtocol.Gemini, "{\"promptFeedback\":{\"blockReason\":\"SAFETY\"}}")]
    [InlineData(AiReviewApiProtocol.Anthropic, "{\"content\":[]}")]
    [InlineData(AiReviewApiProtocol.Responses, "{\"output\":[]}")]
    [InlineData(AiReviewApiProtocol.Ollama, "{\"error\":\"no model loaded\"}")]
    [InlineData(AiReviewApiProtocol.Gemini, "not json")]
    [InlineData(AiReviewApiProtocol.Anthropic, "{\"content\":null}")]
    public async Task ChatAsync_NoAnswer_IsAnErrorInsteadOfANoIssuesReview(AiReviewApiProtocol protocol, string reply)
    {
        using var client = new AiReviewClient(new HttpClient(new ReplyHandler(reply))) { Protocol = protocol };
        await Assert.ThrowsAsync<HttpRequestException>(() => client.ChatAsync("https://test.example/api", "model", "system", "user", CancellationToken.None));
        Assert.Equal(reply, client.Error);
    }

    [Fact]
    public async Task ChatAsync_AuthenticationFailure_ReportsProviderError()
    {
        const string reply = "{\"error\":\"invalid API key\"}";
        using var client = new AiReviewClient(new HttpClient(new ReplyHandler(reply, HttpStatusCode.Unauthorized))) { Protocol = AiReviewApiProtocol.Anthropic };
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.ChatAsync("https://test.example/api", "model", "system", "user", CancellationToken.None));
        Assert.Contains("invalid API key", error.Message);
        Assert.Equal(reply, client.Error);
    }
}
