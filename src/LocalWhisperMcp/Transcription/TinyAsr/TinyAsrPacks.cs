namespace LocalWhisperMcp.TinyAsr;

/// <summary>Lists TinyASR's language packs and chooses the one for a language.</summary>
/// <remarks>
/// TinyASR isn't one model but a set of packs of 30 to 40 MB, each for one to seven languages. A
/// call names <see cref="ModelName"/>, and the server downloads and runs the pack that has the
/// language of the audio. The packs, the language detector, and the VAD model come from Telegram's
/// Hugging Face repository, under the Apache 2.0 license.
/// </remarks>
internal static class TinyAsrPacks
{
    /// <summary>The model name that calls and settings use, whatever the language.</summary>
    public const string ModelName = "tinyasr";

    /// <summary>The file name of the Silero VAD model, which every pack needs.</summary>
    public const string VadFileName = "tinyasr-silero_vad.onnx.gz";

    /// <summary>The file name of tinylid, the model that detects the language.</summary>
    public const string LidFileName = "tinyasr-tinylid.bin.gz";

    private const string Prefix = ModelName + "-";

    // A commit of the repository instead of main, so a later upload can't replace the files the
    // server was tested with. The SHA-256 of each file is pinned too.
    private const string Repository = "https://huggingface.co/TelegramMessenger/TinyASR/resolve/0b8ad96c026b90e3d47e20fa2b3d7b0c87a68239/models/";

    /// <summary>Gets the packs, with the language codes that each one's file declares, in its order.</summary>
    public static IReadOnlyList<TinyAsrPack> Packs { get; } =
    [
        new("am", "51a75b6df8bdc1b1d220015c5a9849499dfe63b8e1c59b7e9d4fa5777f6bb827", ["am"]),
        new("ar", "ab77dcb6a17fd2b4b0d0ecf1534f6b1147ab28dbabcd6e5a4c4340bdd5eeb4e3", ["ar", "ar-EG", "ar-Levantine", "ar-Gulf", "ar-IQ", "ar-MA", "ar-DZ", "ar-TN", "ar-LY", "ar-SD", "ar-YE", "ar-MR"]),
        new("be", "550c75a2e67f7d9a8f9a294a30d174ea3d4e6823035ce7905581f034c406f744", ["be"]),
        new("bg-sr-hr-bs-sl-mk", "5a0818f88129b4ca15a6e5684901329a056661d9b8b8025d69ac8bb242d9d189", ["bg", "sr", "sr_latn", "hr", "bs", "sl", "mk"]),
        new("bn", "acf676cdf33b97072f83224a5af7af105f1a4d86d7e448b6a4afc5d387cba791", ["bn"]),
        new("el", "d3f8672c1908d2bcc34c92ee33b32ea89deea0c0e94559b923d5b4a7f3cc2361", ["el"]),
        new("en-es-it-pt", "7f2dcfcf16abd076769291aff538afa48ae08697c1ec69b90c7b9896f28b2e20", ["en", "es", "it", "pt"]),
        new("en-fa", "026ec5da9f9eede7619f2c18e1fe2766a389dd6368f998572d2edc7cb9e36411", ["en", "fa"]),
        new("en-km", "3c967ecf85208ef859f8610084df306b844f01a82f072aeda1413f960774d590", ["en", "km"]),
        new("en-ru-uk", "5215d4e6c90b9c119f1267862d83833ba5b6ea9c28c5df4ebefe4265e26f2f53", ["en", "ru", "uk"]),
        new("fa", "88dce8f9af55e337f325834222808017fe5764a35e5a8ac52375b4779808e71f", ["fa"]),
        new("fr-de", "bad824503ae2250abab9004e36e863746e540209e01200a2294314e185a6b226", ["fr", "de"]),
        new("gu-bn-pa-si-or-as", "5199fb8981ed019731d7baa1b078043607814b9c10ee76f0ef741a4583d9c83d", ["gu", "bn", "pa", "si", "or", "as"]),
        new("he", "dcda824d137c690816796803af6dfccaab82beb3a1d9387e446803b12aa2d365", ["he"]),
        new("hi-mr-ur", "e3e961db0dfb0fc7508b70015280a1e7aae97d5a458840ca08b7d475e59a94ed", ["hi", "hi-Deva", "mr", "mr-Deva", "ur"]),
        new("hu-fi-et", "1a9748a89206e1dd0d34111d36e9c26e6ce81118da9258287601adcaaebca353", ["hu", "fi", "et"]),
        new("id-ms", "5f4dc3a9a59b4ffbac3dfcef3cbd487c1859cb3967f38c1400e7a85230ae7eac", ["id", "ms"]),
        new("ja", "a45ae9ceefd835f445129186d305162ee40a2c7603b2c8bd762e4a51cbb303d7", ["ja", "ja-Hira", "ja-Kana"]),
        new("ka-hy", "28977ea8f4dae34968e1bc8f717dc8c34773fdbad97e5991c4fa369e22e5d73b", ["ka", "hy"]),
        new("kk-ky", "9af0bc3bb49824d7c5e02a9f81118b19d5d8984af75479a8ab18e8e0ccc7bd12", ["kk", "ky"]),
        new("ko", "90628502ceb88b0d06f7d47a0d01f2a2c5be7ff5df940050c8a58837396a24f0", ["ko"]),
        new("ku", "142e1985f19571e75761fecd7d40d27d67f6c21090e4245cdebbb28205b08ae8", ["ku-Kurmanji", "ku-Sorani"]),
        new("lt-lv", "908d833e27a77289c20ff114b9567e45836d33eb7b79af037df649906b7d6991", ["lt", "lv"]),
        new("mn", "4ad0c074a4996f2e7de27a96504b5967fb53dc218b1c701c7c7b34d87f50f295", ["mn"]),
        new("my", "d0deec7b8c745e5f66424c3b98e745d300b0c5f881372a040216dfcbdffda7ce", ["my"]),
        new("nl-sv-no-da-is-af", "f3953e13b986071c11fc333ae6d9ca973fc0a67e9364fb5203e4ac7082e8d234", ["nl", "sv", "no-Bokmål", "no-Nynorsk", "da", "is", "af"]),
        new("pl-cs-sk", "66ecf9a7b787e9dc77e8b1eb56357e38f309101ea8c531825b34961f8da891fd", ["pl", "cs", "sk"]),
        new("ro-sq", "3ded1e7a2330cf38ebabbf1521d90f91ab6f3c32fbf01be009910fc190546d91", ["ro", "sq"]),
        new("ta-te-kn-ml", "650a602c38c3472f0edc7aed79419fa059dc1b8887dc2e49e2333503add04853", ["ta", "te", "kn", "ml"]),
        new("tg", "362f72d70df36b7c7dfeb78b440165d2c3035468dcb39eed0997aa371ebe2f69", ["tg"]),
        new("th-lo", "0293cfe94a3a344c308365e348570427d6436f7bcc737da961d69eedc4c2b7d8", ["th", "lo"]),
        new("tk", "17c8a03f92f6a80f3d20536fea81b685b8fe801f7b2226c767cf0f27fb27c967", ["tk"]),
        new("tr-az", "8c24de3262e4615cb0734a32be7ebf9e48eaddf60d9a9bfd4f95d16bb0691a78", ["tr", "az"]),
        new("tt-ba", "3417ec872ce7cd9fff0935534a01d788d05b66d5c3e1b6c84f2b46d020442052", ["tt", "ba"]),
        new("uz", "28593eb4d94907077162a508c3953913e25ee1ae7e1c49888812e86e4a955546", ["en", "uz-Latn", "uz-Latin-Russian", "uz-Cyrl"]),
        new("vi", "57435cb0ccc03aabd571b15fe550dcb5474f7abc75d4e7f541aaa7d5cf6d25fe", ["vi"]),
        new("yue", "8e7cce5aed5c546930259bb7f0eb5073b72194c2a403775b5b30e00c32fec29e", ["yue"]),
        new("zh", "533cd1ccf30fc6f4e0308dfa81f80f0323bacc51a927c1850a24e7a8e176bb59", ["zh-Hans", "zh-Hant"]),
    ];

    /// <summary>Gets the packs as catalog models, named <c>tinyasr-PACK</c>.</summary>
    public static IReadOnlyList<CatalogModel> Models { get; } =
        [.. Packs.Select(pack => new CatalogModel(Prefix + pack.Id, SpeechEngine.TinyAsr, $"{Prefix}{pack.Id}.tzf.gz", new Uri($"{Repository}{pack.Id}.tzf.gz"), pack.Sha256))];

    /// <summary>Gets the files that aren't speech models: the VAD model and the language detector.</summary>
    public static IReadOnlyList<CatalogModel> SupportFiles { get; } =
    [
        new("TinyASR voice activity detection", SpeechEngine.TinyAsr, VadFileName, new Uri(Repository + "silero_vad.onnx.gz"), "4f4fd094f7d05a852d037c5c190c91fd2c0b87047f4f788da63ad7322e7fbc13"),
        new("TinyASR language detection", SpeechEngine.TinyAsr, LidFileName, new Uri(Repository + "tinylid.bin.gz"), "40237963d6012b31ac8a62a3efe887f0a1a1a07ed6dd99bf0b3e48b739029876"),
    ];

    /// <summary>Gets the language codes to choose from when the language is detected.</summary>
    /// <remarks>Script and regional variants sound the same, so only the two Kurdish languages keep theirs.</remarks>
    public static IReadOnlyList<string> DetectableLanguages { get; } = [.. Packs.SelectMany(GetDetectableLanguages).Distinct()];

    /// <summary>Gets the pack that recognizes a language best.</summary>
    /// <param name="language">A language code, such as <c>es</c>.</param>
    /// <returns>The pack's model name, such as <c>tinyasr-en-es-it-pt</c>, or <see langword="null"/> if no pack has the language.</returns>
    /// <remarks>
    /// Five packs have English. On 300 FLEURS recordings, en-ru-uk made 8.0% word errors and
    /// en-es-it-pt 9.8%, and on 200 the others made 9.6% or more. Persian and Bengali have packs
    /// of their own, which the authors' benchmark uses.
    /// </remarks>
    public static string? FindModel(string language)
    {
        var id = language switch
        {
            "en" => "en-ru-uk",
            "fa" => "fa",
            "bn" => "bn",
            _ => Packs.FirstOrDefault(pack => FindCode(pack, language) is not null)?.Id,
        };
        return id is null ? null : Prefix + id;
    }

    /// <summary>Gets the code that a pack uses for a language.</summary>
    /// <param name="modelName">The pack's model name, such as <c>tinyasr-zh</c>.</param>
    /// <param name="language">A language code, such as <c>zh</c>.</param>
    /// <returns>The code, such as <c>zh-Hans</c>, or <see langword="null"/> if the pack doesn't have the language.</returns>
    public static string? GetLanguageCode(string modelName, string language) => FindPack(modelName) is { } pack ? FindCode(pack, language) : null;

    /// <summary>Gets the languages to choose from when a call names a pack and lets the server detect the language.</summary>
    /// <param name="modelName">The pack's model name.</param>
    /// <returns>The codes; empty if the name isn't a pack's.</returns>
    public static IReadOnlyList<string> GetDetectableLanguages(string modelName) => FindPack(modelName) is { } pack ? [.. GetDetectableLanguages(pack).Distinct()] : [];

    /// <summary>Gets a language code without its script or region.</summary>
    /// <param name="code">A code, such as <c>zh-Hans</c>.</param>
    /// <returns>The base code, such as <c>zh</c>.</returns>
    public static string GetBaseCode(string code) => code.Split('-', '_')[0];

    private static TinyAsrPack? FindPack(string modelName) => Packs.FirstOrDefault(pack => modelName == Prefix + pack.Id);

    private static IEnumerable<string> GetDetectableLanguages(TinyAsrPack pack) => pack.Languages.Select(code => GetBaseCode(code) == "ku" ? code : GetBaseCode(code));

    private static string? FindCode(TinyAsrPack pack, string language)
    {
        // Whisper calls Bokmal "no" and Nynorsk "nn"; TinyASR calls both "no".
        language = language switch { "nn" => "no-Nynorsk", "nb" => "no", _ => language };
        return pack.Languages.FirstOrDefault(code => code.Equals(language, StringComparison.OrdinalIgnoreCase))
            ?? pack.Languages.FirstOrDefault(code => GetBaseCode(code) == language);
    }
}

/// <summary>Describes a language pack.</summary>
/// <param name="Id">The name of the pack's file, without its extension.</param>
/// <param name="Sha256">The SHA-256 of the file, in lowercase hexadecimal.</param>
/// <param name="Languages">The language codes that the pack recognizes.</param>
internal sealed record TinyAsrPack(string Id, string Sha256, IReadOnlyList<string> Languages);
