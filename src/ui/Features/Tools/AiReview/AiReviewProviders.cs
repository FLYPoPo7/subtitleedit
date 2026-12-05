using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Nikse.SubtitleEdit.Features.Ocr;
using Nikse.SubtitleEdit.Features.Translate.LlamaCppAdvanced;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;
using Nikse.SubtitleEdit.UiLogic.AutoTranslate;

namespace Nikse.SubtitleEdit.Features.Tools.AiReview;

public enum AiReviewApiProtocol
{
    ChatCompletions,
    Gemini,
    Anthropic,
    Responses,
    Ollama,
}

public sealed record AiReviewConnection(string Url, string Model, string ApiKey);

/// <summary>Connection settings and model presets shared with auto-translate; prompts remain feature-specific.</summary>
public sealed record AiReviewProvider(
    string Name,
    string DefaultUrl,
    Func<Se, AiReviewConnection> Read,
    Action<Se, AiReviewConnection> Write,
    Func<Se, IReadOnlyList<string>> Models,
    AiReviewApiProtocol Protocol = AiReviewApiProtocol.ChatCompletions)
{
    public string ResolveUrl(string url) => AutoTranslateUrl.Complete(url, DefaultUrl);
}

public static class AiReviewProviders
{
    // Use the translators' names, endpoints and presets directly. The three original review engines
    // retain their own saved settings; these additional entries edit the auto-translate connection.
    public static IReadOnlyList<AiReviewProvider> All { get; } = new AiReviewProvider[]
    {
        new(ChatGptTranslate.StaticName, ChatGptTranslate.DefaultUrl,
            s => new(s.AutoTranslate.ChatGptUrl, s.AutoTranslate.ChatGptModel, s.AutoTranslate.ChatGptApiKey),
            (s, c) => (s.AutoTranslate.ChatGptUrl, s.AutoTranslate.ChatGptModel, s.AutoTranslate.ChatGptApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => ChatGptTranslate.Models),
        new(OpenAiCompatibleTranslate.StaticName, OpenAiCompatibleTranslate.DefaultUrl,
            s => new(s.AutoTranslate.OpenAiCompatibleUrl, s.AutoTranslate.OpenAiCompatibleModel, s.AutoTranslate.OpenAiCompatibleApiKey),
            (s, c) => (s.AutoTranslate.OpenAiCompatibleUrl, s.AutoTranslate.OpenAiCompatibleModel, s.AutoTranslate.OpenAiCompatibleApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => Array.Empty<string>()),
        new(OpenAiCompatibleAdvancedTranslate.StaticName, OpenAiCompatibleTranslate.DefaultUrl,
            s => new(s.AutoTranslate.OpenAiCompatibleAdvancedUrl, s.AutoTranslate.OpenAiCompatibleAdvancedModel, s.AutoTranslate.OpenAiCompatibleAdvancedApiKey),
            (s, c) => (s.AutoTranslate.OpenAiCompatibleAdvancedUrl, s.AutoTranslate.OpenAiCompatibleAdvancedModel, s.AutoTranslate.OpenAiCompatibleAdvancedApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => Array.Empty<string>()),
        new("OpenCode Go", OpenCodeGoTranslate.ChatCompletionsUrl,
            s => new(OpenCodeGoTranslate.ChatCompletionsUrl, s.AutoTranslate.OpenCodeGoModel, s.AutoTranslate.OpenCodeGoApiKey),
            (s, c) => (s.AutoTranslate.OpenCodeGoModel, s.AutoTranslate.OpenCodeGoApiKey) = (c.Model, c.ApiKey),
            _ => new[] { OpenCodeGoTranslate.DefaultModel }),
        new(OllamaTranslate.StaticName, OllamaTranslate.DefaultUrl,
            s => new(s.AutoTranslate.OllamaUrl, s.AutoTranslate.OllamaModel, s.AutoTranslate.OllamaApiKey),
            (s, c) => (s.AutoTranslate.OllamaUrl, s.AutoTranslate.OllamaModel, s.AutoTranslate.OllamaApiKey) = (c.Url, c.Model, c.ApiKey),
            s => s.AutoTranslate.OllamaModels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), AiReviewApiProtocol.Ollama),
        new(OllamaAdvancedTranslate.StaticName, OllamaAdvancedTranslate.DefaultUrl,
            s => new(s.AutoTranslate.OllamaAdvancedUrl, s.AutoTranslate.OllamaAdvancedModel, s.AutoTranslate.OllamaAdvancedApiKey),
            (s, c) => (s.AutoTranslate.OllamaAdvancedUrl, s.AutoTranslate.OllamaAdvancedModel, s.AutoTranslate.OllamaAdvancedApiKey) = (c.Url, c.Model, c.ApiKey),
            s => s.AutoTranslate.OllamaModels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
        new(LmStudioTranslate.StaticName, LmStudioTranslate.DefaultUrl,
            s => new(s.AutoTranslate.LmStudioApiUrl, s.AutoTranslate.LmStudioModel, s.AutoTranslate.LmStudioApiKey),
            (s, c) => (s.AutoTranslate.LmStudioApiUrl, s.AutoTranslate.LmStudioModel, s.AutoTranslate.LmStudioApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => Array.Empty<string>()),
        new(LmStudioAdvancedTranslate.StaticName, LmStudioAdvancedTranslate.DefaultUrl,
            s => new(s.AutoTranslate.LmStudioAdvancedUrl, s.AutoTranslate.LmStudioAdvancedModel, s.AutoTranslate.LmStudioAdvancedApiKey),
            (s, c) => (s.AutoTranslate.LmStudioAdvancedUrl, s.AutoTranslate.LmStudioAdvancedModel, s.AutoTranslate.LmStudioAdvancedApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => Array.Empty<string>()),
        new(AnthropicTranslate.StaticName, AnthropicTranslate.DefaultUrl,
            s => new(s.AutoTranslate.AnthropicApiUrl, s.AutoTranslate.AnthropicApiModel, s.AutoTranslate.AnthropicApiKey),
            (s, c) => (s.AutoTranslate.AnthropicApiUrl, s.AutoTranslate.AnthropicApiModel, s.AutoTranslate.AnthropicApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => AnthropicTranslate.Models, AiReviewApiProtocol.Anthropic),
        new(GeminiTranslate.StaticName, "https://generativelanguage.googleapis.com/v1beta/models",
            s => new("https://generativelanguage.googleapis.com/v1beta/models", s.AutoTranslate.GeminiModel, s.AutoTranslate.GeminiProApiKey),
            (s, c) => (s.AutoTranslate.GeminiModel, s.AutoTranslate.GeminiProApiKey) = (c.Model, c.ApiKey),
            _ => GeminiTranslate.Models, AiReviewApiProtocol.Gemini),
        new(GroqTranslate.StaticName, GroqTranslate.DefaultUrl,
            s => new(s.AutoTranslate.GroqUrl, s.AutoTranslate.GroqModel, s.AutoTranslate.GroqApiKey),
            (s, c) => (s.AutoTranslate.GroqUrl, s.AutoTranslate.GroqModel, s.AutoTranslate.GroqApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => GroqTranslate.Models),
        new(OpenRouterTranslate.StaticName, OpenRouterTranslate.DefaultUrl,
            s => new(s.AutoTranslate.OpenRouterUrl, s.AutoTranslate.OpenRouterModel, s.Providers.OpenRouterApiKey),
            (s, c) => (s.AutoTranslate.OpenRouterUrl, s.AutoTranslate.OpenRouterModel, s.Providers.OpenRouterApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => OpenRouterTranslate.Models),
        new(ApiRouteTranslate.StaticName, ApiRouteTranslate.DefaultUrl,
            s => new(s.AutoTranslate.ApiRouteUrl, s.AutoTranslate.ApiRouteModel, s.AutoTranslate.ApiRouteApiKey),
            (s, c) => (s.AutoTranslate.ApiRouteUrl, s.AutoTranslate.ApiRouteModel, s.AutoTranslate.ApiRouteApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => ApiRouteTranslate.Models),
        new(OpperTranslate.StaticName, OpperTranslate.DefaultUrl,
            s => new(s.AutoTranslate.OpperUrl, s.AutoTranslate.OpperModel, s.AutoTranslate.OpperApiKey),
            (s, c) => (s.AutoTranslate.OpperUrl, s.AutoTranslate.OpperModel, s.AutoTranslate.OpperApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => OpperTranslate.Models),
        new(PerplexityTranslate.StaticName, PerplexityTranslate.DefaultUrl,
            s => new(s.AutoTranslate.PerplexityUrl, s.AutoTranslate.PerplexityModel, s.AutoTranslate.PerplexityApiKey),
            (s, c) => (s.AutoTranslate.PerplexityUrl, s.AutoTranslate.PerplexityModel, s.AutoTranslate.PerplexityApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => PerplexityTranslate.Models, AiReviewApiProtocol.Responses),
        new(NvidiaTranslate.StaticName, NvidiaTranslate.DefaultUrl,
            s => new(s.AutoTranslate.NvidiaUrl, s.AutoTranslate.NvidiaModel, s.AutoTranslate.NvidiaApiKey),
            (s, c) => (s.AutoTranslate.NvidiaUrl, s.AutoTranslate.NvidiaModel, s.AutoTranslate.NvidiaApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => NvidiaTranslate.Models),
        new(MistralTranslate.StaticName, MistralTranslate.DefaultUrl,
            s => new(s.AutoTranslate.MistralUrl, s.AutoTranslate.MistralModel, s.Providers.MistralApiKey),
            (s, c) => (s.AutoTranslate.MistralUrl, s.AutoTranslate.MistralModel, s.Providers.MistralApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => MistralTranslate.Models),
        new(DeepSeekTranslate.StaticName, DeepSeekTranslate.DefaultUrl,
            s => new(s.AutoTranslate.DeepSeekUrl, s.AutoTranslate.DeepSeekModel, s.AutoTranslate.DeepSeekApiKey),
            (s, c) => (s.AutoTranslate.DeepSeekUrl, s.AutoTranslate.DeepSeekModel, s.AutoTranslate.DeepSeekApiKey) = (c.Url, c.Model, c.ApiKey),
            _ => DeepSeekTranslate.Models),
    };

    public static AiReviewProvider? Find(string? name) => All.FirstOrDefault(p => p.Name == name);

    public static async Task<string?> PickModelAsync(Window owner, IWindowService windowService, string engine, AiReviewConnection connection)
    {
        var provider = Find(engine);
        var url = provider?.ResolveUrl(connection.Url) ?? connection.Url.Trim();
        var result = await windowService.ShowDialogAsync<PickOllamaModelWindow, PickOllamaModelViewModel>(owner, vm =>
        {
            if (provider?.Protocol == AiReviewApiProtocol.Ollama || engine == OllamaAdvancedTranslate.StaticName)
            {
                vm.Initialize(Se.Language.General.PickOllamaModel, connection.Model, url, apiKey: connection.ApiKey);
            }
            else
            {
                vm.InitializeOpenAiCompatible(Se.Language.General.PickModel, connection.Model,
                    engine == "OpenCode Go" ? OpenCodeGoTranslate.ModelsUrl : url,
                    connection.ApiKey, modelType: engine == "OpenCode Go" ? "chat" : null);
            }
        });
        return result is { OkPressed: true, SelectedModel: not null } ? result.SelectedModel : null;
    }
}

/// <summary>Keeps edits per connection while switching engines, so one provider never inherits another's key.</summary>
internal sealed class AiReviewEngineSelection
{
    private readonly Se _settings;
    private readonly Dictionary<string, AiReviewConnection> _connections = new();
    public AiReviewConnection LegacyConnection { get; private set; }

    public AiReviewEngineSelection(Se settings)
    {
        _settings = settings;
        var review = settings.Tools.AiReview;
        LegacyConnection = new(review.OpenAiCompatibleUrl, review.OpenAiCompatibleModel, review.OpenAiCompatibleApiKey);
    }

    public void Remember(string? engine, AiReviewConnection connection)
    {
        connection = new(connection.Url.Trim(), connection.Model.Trim(), connection.ApiKey.Trim());
        if (engine == SeAiReview.EngineOpenAiCompatible)
        {
            LegacyConnection = connection;
        }
        else if (AiReviewProviders.Find(engine) != null)
        {
            _connections[engine!] = connection;
        }
    }

    public AiReviewConnection Load(string engine)
    {
        if (_connections.TryGetValue(engine, out var edited))
        {
            return edited;
        }

        var provider = AiReviewProviders.Find(engine);
        if (provider == null)
        {
            return LegacyConnection;
        }

        var connection = provider.Read(_settings);
        if (string.IsNullOrWhiteSpace(connection.Model))
        {
            connection = connection with
            {
                Model = engine == ChatGptTranslate.StaticName
                    ? ChatGptTranslate.DefaultModel
                    : provider.Models(_settings).FirstOrDefault() ?? string.Empty,
            };
        }

        return connection;
    }

    public void Save()
    {
        foreach (var (engine, connection) in _connections)
        {
            var provider = AiReviewProviders.Find(engine)!;
            if (provider.Read(_settings) != connection)
            {
                provider.Write(_settings, connection);
            }
        }
    }
}
