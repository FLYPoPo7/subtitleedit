using System.Collections.ObjectModel;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Nikse.SubtitleEdit.Features.Main.AiAssistant;
using Nikse.SubtitleEdit.Features.Tools.AiReview;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;
using Nikse.SubtitleEdit.UiLogic.AutoTranslate;

namespace UITests.Features.Tools.AiReview;

public class AiReviewProviderTests
{
    [Fact]
    public void EngineCombo_RestoresEveryTranslationProvider()
    {
        var engines = new ObservableCollection<string>();
        foreach (var provider in AiReviewProviders.All)
        {
            Assert.Equal(provider.Name, AiEngineCombo.Populate(engines, provider.Name));
            Assert.Single(engines, e => e == provider.Name);
        }

        Assert.Contains(ChatGptTranslate.StaticName, engines);
        Assert.Contains(AnthropicTranslate.StaticName, engines);
        Assert.Contains(GeminiTranslate.StaticName, engines);
        Assert.Contains(PerplexityTranslate.StaticName, engines);
        Assert.Equal(SeAiReview.EngineLlamaCpp, AiEngineCombo.Populate(engines, "removed provider"));
    }

    [Fact]
    public void ProviderConnections_ReadAndWriteTheAutoTranslateSettings()
    {
        var settings = new Se();
        var legacy = settings.Tools.AiReview.OpenAiCompatibleApiKey = "legacy-key";
        foreach (var provider in AiReviewProviders.All)
        {
            var before = provider.Read(settings);
            // Gemini and OpenCode Go have fixed addresses in auto-translate.
            var fixedAddress = provider.Protocol == AiReviewApiProtocol.Gemini || provider.Name == "OpenCode Go";
            var connection = new AiReviewConnection(fixedAddress ? before.Url : "https://proxy.example/custom", "custom-model", "key-" + provider.Name);
            provider.Write(settings, connection);
            Assert.Equal(connection, provider.Read(settings));
        }

        Assert.Equal(legacy, settings.Tools.AiReview.OpenAiCompatibleApiKey);
        Assert.Equal("key-" + OpenRouterTranslate.StaticName, settings.Providers.OpenRouterApiKey);
        Assert.Equal("key-" + MistralTranslate.StaticName, settings.Providers.MistralApiKey);
        Assert.Equal(ChatGptTranslate.Models, AiReviewProviders.Find(ChatGptTranslate.StaticName)!.Models(settings));
        Assert.Equal(GeminiTranslate.Models, AiReviewProviders.Find(GeminiTranslate.StaticName)!.Models(settings));
    }

    [Fact]
    public void SwitchingAndSaving_PreservesEachConnectionAndTranslationPrompt()
    {
        var settings = new Se();
        settings.AutoTranslate.ChatGptUrl = "https://openai.example/v1";
        settings.AutoTranslate.ChatGptModel = "custom-chat-model";
        settings.AutoTranslate.ChatGptApiKey = "openai-key";
        settings.AutoTranslate.GeminiProApiKey = "gemini-key";
        var translationPrompt = settings.AutoTranslate.ChatGptPrompt;
        var selection = new AiReviewEngineSelection(settings);
        var original = selection.Load(ChatGptTranslate.StaticName);
        var edited = original with { Model = "edited-model" };
        selection.Remember(ChatGptTranslate.StaticName, edited);

        Assert.Equal("gemini-key", selection.Load(GeminiTranslate.StaticName).ApiKey);
        Assert.Equal(edited, selection.Load(ChatGptTranslate.StaticName));
        selection.Save();

        Assert.Equal(edited, AiReviewProviders.Find(ChatGptTranslate.StaticName)!.Read(settings));
        Assert.Equal("gemini-key", settings.AutoTranslate.GeminiProApiKey);
        Assert.Equal(translationPrompt, settings.AutoTranslate.ChatGptPrompt);
        Assert.Equal("https://openai.example/v1/chat/completions",
            AiReviewProviders.Find(ChatGptTranslate.StaticName)!.ResolveUrl(edited.Url));
    }

    private sealed class NullServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    [Fact]
    public void EmptyModel_UsesTheSameDefaultAsAutoTranslate()
    {
        var settings = new Se();
        settings.AutoTranslate.ChatGptModel = string.Empty;
        var selection = new AiReviewEngineSelection(settings);
        Assert.Equal(ChatGptTranslate.DefaultModel, selection.Load(ChatGptTranslate.StaticName).Model);
        Assert.Equal(string.Empty, selection.Load(OpenAiCompatibleTranslate.StaticName).Model);
    }

    [AvaloniaFact]
    public void ReviewAndAssistant_RestoreModelsAndKeysWhenSwitchingProviders()
    {
        var originalSettings = Se.Settings;
        var settings = new Se();
        settings.AutoTranslate.ChatGptModel = "my-private-model";
        settings.AutoTranslate.ChatGptApiKey = "openai-key";
        settings.AutoTranslate.GeminiModel = "gemini-flash-lite-latest";
        settings.AutoTranslate.GeminiProApiKey = "gemini-key";
        settings.AutoTranslate.LlamaCppModel = "Qwen_Qwen3-8B-Q4_K_M.gguf";
        Se.Settings = settings;
        try
        {
            var service = new WindowService(new NullServiceProvider());
            var review = new AiReviewViewModel(service);
            var assistant = new AiAssistantViewModel(service);
            Assert.Equal(settings.AutoTranslate.LlamaCppModel, review.SelectedLlamaCppModel?.Model.FileName);
            Assert.Equal(settings.AutoTranslate.LlamaCppModel, assistant.SelectedLlamaCppModel?.Model.FileName);
            var window = new AiReviewWindow(review);
            window.Show();
            try
            {
                review.SelectedEngine = ChatGptTranslate.StaticName;
                Dispatcher.UIThread.RunJobs();
                Assert.True(review.IsOpenAiCompatibleVisible);
                Assert.False(review.IsLlamaCppVisible);
                Assert.Equal("my-private-model", review.OpenAiCompatibleModel);
                Assert.Equal("openai-key", review.OpenAiCompatibleApiKey);
                Assert.Contains(ChatGptTranslate.DefaultModel, review.ModelPresets);
                review.OpenAiCompatibleModel = "edited-model";

                review.SelectedEngine = GeminiTranslate.StaticName;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("gemini-flash-lite-latest", review.OpenAiCompatibleModel);
                Assert.Equal("gemini-key", review.OpenAiCompatibleApiKey);
                Assert.True(review.IsProviderUrlReadOnly);
                review.SelectedEngine = ChatGptTranslate.StaticName;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("edited-model", review.OpenAiCompatibleModel);
                Assert.Equal("openai-key", review.OpenAiCompatibleApiKey);

                assistant.SelectedEngine = GeminiTranslate.StaticName;
                Assert.Equal("gemini-key", assistant.OpenAiCompatibleApiKey);
                assistant.SelectedEngine = ChatGptTranslate.StaticName;
                Assert.Equal("my-private-model", assistant.OpenAiCompatibleModel);
                Assert.Equal("openai-key", assistant.OpenAiCompatibleApiKey);
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            Se.Settings = originalSettings;
        }
    }
}
