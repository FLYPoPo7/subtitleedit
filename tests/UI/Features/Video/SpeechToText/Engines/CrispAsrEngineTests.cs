using Nikse.SubtitleEdit.UiLogic.AudioToText;
using Nikse.SubtitleEdit.Features.Video.SpeechToText;
using Nikse.SubtitleEdit.Features.Video.SpeechToText.Engines;
using Nikse.SubtitleEdit.Logic.Config;

namespace UITests.Features.Video.SpeechToText.Engines;

public class CrispAsrEngineTests
{
    [Fact]
    public void FreshSpeechToTextSettingsSelectParakeetUltraF16()
    {
        var settings = new SeAudioToText();
        var engine = new CrispAsrEngine();

        Assert.True(engine.TrySelectBackendChoice(settings.WhisperChoice));
        Assert.IsType<CrispAsrParakeet>(engine.SelectedBackend);
        Assert.Equal("parakeet-ultra-f16.gguf", engine.Models[0].Name);
    }

    [Theory]
    [InlineData(WhisperChoice.CrispAsrOmni, typeof(CrispAsrOmni), "omniasr")]
    [InlineData(WhisperChoice.CrispAsrQwen3, typeof(CrispAsrQwen3), "qwen3")]
    [InlineData(WhisperChoice.CrispAsrKyutai, typeof(CrispAsrKyutai), "kyutai-stt")]
    [InlineData(WhisperChoice.CrispAsrMega, typeof(CrispAsrMega), "mega-asr")]
    [InlineData(WhisperChoice.CrispAsrFunAsrNano, typeof(CrispAsrFunAsrNano), "funasr")]
    [InlineData(WhisperChoice.CrispAsrGigaAm, typeof(CrispAsrGigaAm), "gigaam")]
    [InlineData(WhisperChoice.CrispAsrVoxtral, typeof(CrispAsrVoxtral), "voxtral")]
    [InlineData(WhisperChoice.CrispAsrIndexEcho, typeof(CrispAsrIndexEcho), "index-echo")]
    [InlineData(WhisperChoice.CrispAsrMossDiarize, typeof(CrispAsrMossDiarize), "moss-diarize")]
    public void TrySelectBackendChoice_SelectsPersistedCrispBackendChoice(string choice, Type backendType, string backendName)
    {
        var engine = new CrispAsrEngine();

        Assert.True(engine.TrySelectBackendChoice(choice));

        Assert.IsType(backendType, engine.SelectedBackend);
        Assert.Equal(choice, engine.Choice);
        Assert.Equal(backendName, engine.BackendName);
    }

    [Fact]
    public void Members_DelegateToSelectedBackend()
    {
        var originalOmni = Se.Settings.Tools.AudioToText.CommandLineParameterCrispAsrOmni;

        try
        {
            var engine = new CrispAsrEngine();
            Assert.True(engine.TrySelectBackendChoice(WhisperChoice.CrispAsrOmni));

            var expectedBackend = engine.SelectedBackend;
            engine.CommandLineParameter = "--unit-test-crisp-asr";

            Assert.Equal(expectedBackend.Choice, engine.Choice);
            Assert.Equal(expectedBackend.Url, engine.Url);
            Assert.Equal(expectedBackend.BackendName, engine.BackendName);
            Assert.Equal(expectedBackend.DefaultLanguage, engine.DefaultLanguage);
            Assert.Equal(expectedBackend.IncludeLanguage, engine.IncludeLanguage);
            Assert.Equal(expectedBackend.Extension, engine.Extension);
            Assert.Equal(expectedBackend.UnpackSkipFolder, engine.UnpackSkipFolder);
            Assert.Equal(expectedBackend.CommandLineParameter, engine.CommandLineParameter);
            Assert.Equal(expectedBackend.Models.Select(p => p.Name), engine.Models.Select(p => p.Name));
            Assert.Equal(expectedBackend.Languages.Select(p => p.Code), engine.Languages.Select(p => p.Code));
        }
        finally
        {
            Se.Settings.Tools.AudioToText.CommandLineParameterCrispAsrOmni = originalOmni;
        }
    }

    [Fact]
    public void MossDiarize_OffersJapaneseWithoutInjectingLanguageHints()
    {
        var engine = new CrispAsrEngine();
        Assert.True(engine.TrySelectBackendChoice(WhisperChoice.CrispAsrMossDiarize));

        Assert.Contains(engine.Languages, language => language.Code == "ja");
        Assert.False(engine.IncludeLanguage);
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    [InlineData("zh")]
    [InlineData("auto")]
    [InlineData(null)]
    public void MossDiarize_DisablesExternalLidInsteadOfPromptingForItsModel(string? language)
    {
        var engine = new CrispAsrEngine();
        Assert.True(engine.TrySelectBackendChoice(WhisperChoice.CrispAsrMossDiarize));

        Assert.Equal("--lid-backend off ", SpeechToTextViewModel.BuildCrispAsrLanguageArguments(engine, language));
        Assert.Equal("--lid-backend off ", SpeechToTextViewModel.BuildCrispAsrLanguageArguments(engine.SelectedBackend, language));
    }

    [Theory]
    [InlineData(WhisperChoice.CrispAsrQwen3, "auto", "-l auto --auto-download ")]
    [InlineData(WhisperChoice.CrispAsrQwen3, "ja", "-l ja ")]
    [InlineData(WhisperChoice.CrispAsrIndexEcho, "ja", "--target-lang ja ")]
    public void OtherCrispBackends_KeepTheirLanguageArgumentSemantics(string choice, string language, string expected)
    {
        var engine = new CrispAsrEngine();
        Assert.True(engine.TrySelectBackendChoice(choice));

        Assert.Equal(expected, SpeechToTextViewModel.BuildCrispAsrLanguageArguments(engine.SelectedBackend, language));
    }

    [Fact]
    public async Task NonInteractiveEngine_ExitsAndReportsAPromptWithoutANewline()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var prompt = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var executable = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : "/bin/sh";
        var arguments = OperatingSystem.IsWindows()
            ? "/d /c \"set /p answer=Download now? [Y/n] & exit /b 0\""
            : "-c \"printf 'Download now? [Y/n]'; read answer; exit 0\"";
        using var process = SpeechToTextViewModel.StartEngineProcess(executable, arguments,
            (_, output) =>
            {
                if (output.Data?.Contains("Download now? [Y/n]", StringComparison.Ordinal) == true)
                {
                    prompt.TrySetResult(output.Data);
                }
            },
            startInfo => startInfo.RedirectStandardInput = true);

        try
        {
            await process.WaitForExitAsync(cancellationToken).WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            Assert.Equal(0, process.ExitCode);
            Assert.Contains("Download now? [Y/n]", await prompt.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken));
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }

    [Theory]
    [InlineData(WhisperChoice.CrispAsrMossDiarize, " --force-aligner")]
    [InlineData(WhisperChoice.CrispAsrParakeet, " --force-aligner")]
    [InlineData(WhisperChoice.CrispAsrQwen3, "")]
    public void ExplicitExternalAligner_OverridesNativeTimings(string choice, string expectedOverride)
    {
        var engine = new CrispAsrEngine();
        Assert.True(engine.TrySelectBackendChoice(choice));
        const string modelPath = "/models dir/wav2vec2-japanese.gguf";

        var arguments = SpeechToTextViewModel.BuildCrispAsrAlignerArguments(engine.SelectedBackend, modelPath);

        Assert.Equal($" -am \"{modelPath}\"{expectedOverride}", arguments);
    }

    /// <summary>
    /// crispasr's <c>-l auto</c> is a backend-agnostic flag (issue #14483): non-native backends
    /// pick a language-detect provider via <c>--lid-backend</c> (whisper/silero/probe/...), so
    /// every multi-language backend can offer "Auto detect" in its language dropdown. The lone
    /// documented exception is GigaAM, which is Russian-only and for which CrispASR explicitly
    /// skips language detection - see the comment on <see cref="CrispAsrGigaAm"/>.
    /// </summary>
    [Fact]
    public void Languages_OfferAutoDetectAsFirstEntry_ForEveryMultiLanguageBackend()
    {
        var engine = new CrispAsrEngine();

        foreach (var backend in engine.Backends)
        {
            if (backend is CrispAsrGigaAm || !backend.IncludeLanguage || backend.Languages.Count == 0)
            {
                continue;
            }

            var first = backend.Languages[0];
            Assert.True(first.Code == "auto", $"{backend.Name} is missing a leading \"auto\" language entry.");
            Assert.Equal("Auto Detect", first.Name);
        }
    }
}