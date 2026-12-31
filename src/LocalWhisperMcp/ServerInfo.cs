using System.Reflection;

namespace LocalWhisperMcp;

/// <summary>Identifies the server to MCP clients and on the command line.</summary>
internal static class ServerInfo
{
    /// <summary>The server name.</summary>
    public const string Name = "local-whisper-mcp";

    /// <summary>Gets the server version, from the assembly's informational version.</summary>
    public static string Version { get; } =
        typeof(ServerInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    /// <summary>Gets the instructions that tell the client when to use the server and how to start.</summary>
    /// <remarks>
    /// Not every client gives them to Claude, and Claude Code cuts them at 2 KB, so they only repeat what the
    /// tool descriptions say. The detailed advice is in the status reply; see <see cref="UsageGuidance"/>.
    /// </remarks>
    public const string Instructions =
        "Transcribes audio and video files on this computer with Whisper, Parakeet, Cohere Transcribe, or TinyASR; the audio never leaves it. " +
        "Use it whenever the user wants a recording, voice note, or video turned into text, subtitles, or a summary, or attaches one, even if they don't name Local Whisper. " +
        "Call status before the first transcription of a conversation and follow its guidance, which says how to pass a chat attachment through the inbox and which model to choose on this computer. " +
        "Then call transcribe with the absolute path of the file. " +
        "The first call downloads the model if it's missing, which can take a few minutes.";
}
