using Nikse.SubtitleEdit.UiLogic.LlamaCpp;

namespace LibUiLogicTests.AutoTranslate;

public class LlamaCppReviewModelTests
{
    [Fact]
    public void ReviewCatalog_SharesTranslationModelsAndKeepsReviewDefaultAndSpecialists()
    {
        Assert.Equal("Qwen_Qwen3.5-4B-Q4_K_M.gguf", LlamaCppServerManager.ReviewModels[0].FileName);
        Assert.Contains(LlamaCppServerManager.ReviewModels, m => m.FileName == "Bonsai-27B-Q1_0.gguf");
        Assert.DoesNotContain(LlamaCppServerManager.ReviewModels, m => m.CompletionOnly);
        Assert.Equal(LlamaCppServerManager.ReviewModels.Count,
            LlamaCppServerManager.ReviewModels.Select(m => m.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var model in LlamaCppServerManager.TranslateModels.Where(m => !m.CompletionOnly))
        {
            var review = Assert.Single(LlamaCppServerManager.ReviewModels, m => m.FileName == model.FileName);
            Assert.Same(model, review);
        }
    }

    [Fact]
    public void CustomReviewModels_RejectCompletionOnlyModelsAndKeepCustomChatModels()
    {
        var folder = Path.Combine(Path.GetTempPath(), "se-review-models-" + Guid.NewGuid().ToString("N"));
        var original = LlamaCppServerManager.FolderOverride;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "models"));
            File.WriteAllText(Path.Combine(folder, "models", "milmmt-46-custom.gguf"), "fake gguf");
            File.WriteAllText(Path.Combine(folder, "models", "plamo-3-translate-custom.gguf"), "fake gguf");
            File.WriteAllText(Path.Combine(folder, "models", "my-chat-model.gguf"), "fake gguf");
            LlamaCppServerManager.FolderOverride = folder;

            var models = LlamaCppServerManager.GetAllReviewModels();

            Assert.DoesNotContain(models, m => m.CompletionOnly);
            Assert.Contains(models, m => m.FileName == "my-chat-model.gguf");
        }
        finally
        {
            LlamaCppServerManager.FolderOverride = original;
            Directory.Delete(folder, recursive: true);
        }
    }
}
