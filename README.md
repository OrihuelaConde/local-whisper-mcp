<h1 align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo-on-dark.svg">
    <img src="assets/logo-on-light.svg" alt="Local Whisper MCP" width="400">
  </picture>
</h1>

Private, local audio transcription for Claude. Local Whisper is a Model Context Protocol (MCP)
server that transcribes audio files with Whisper on your own computer, so voice notes, meetings,
and lectures never leave it. It works in Claude Desktop, in Claude Code, and in claude.ai chats
that run on your computer.

https://github.com/user-attachments/assets/dc71b178-b60d-457e-8f33-732696671c02

## Features

- Transcribes WAV, Ogg Opus (WhatsApp and Telegram voice notes), and MP3 files with no extra
  software. With [ffmpeg](https://ffmpeg.org) on the `PATH`, it also reads M4A and FLAC.
- Transcribes videos, such as MP4 and WebM files, when ffmpeg is installed: the server takes the
  audio track and ignores the picture. Turn a recorded meeting or class into text or subtitles
  without extracting the audio first.
- Runs on the GPU through Vulkan on Windows and Linux and through Metal on Apple Silicon, and falls
  back to the CPU on its own. With the default model, `large-v3-turbo-q8_0`, an NVIDIA GeForce
  RTX 3080 transcribes a minute of audio in about one second.
- Downloads the model the first time it's needed, checks it against the hash that Hugging Face
  publishes, and frees its memory, including GPU memory, after 5 minutes without use.
- Offers a second engine, [Parakeet-ultra](https://huggingface.co/handy-computer/parakeet-ultra-gguf)
  on transcribe.cpp, for 25 European languages. It's several times faster than the default Whisper
  model, above all on a computer without a GPU, and makes fewer errors on long and noisy
  recordings. Choose it with the model name `parakeet-ultra`. Version 1.1.0 and earlier don't
  have it.
- Offers [Cohere Transcribe 2](https://huggingface.co/handy-computer/cohere-transcribe-2.0-gguf),
  on the same engine, for the best accuracy in 14 languages: Arabic, Chinese, Dutch, English,
  French, German, Greek, Italian, Japanese, Korean, Polish, Portuguese, Spanish, and Vietnamese. In
  our tests it made the fewest errors on general Spanish, on English, and on long recordings. It's
  a 2.35 GB download, it needs about 4 GB of GPU memory, and it tends to turn the voseo of
  Rioplatense Spanish into tú forms ("podés" becomes "puedes"). Choose it with the model name
  `cohere-transcribe-2`. Version 1.2.0 and earlier don't have it.
- Offers a third engine, Telegram's [TinyASR](https://github.com/dkaraush/tinyasr), for computers
  without a capable GPU or with little disk space. It runs only on the CPU, covers about 75
  languages with a download of about 40 MB per language group, and is the fastest of the three. In
  exchange, it makes about twice as many errors as the default Whisper model. Choose it with the
  model name `tinyasr`. Version 1.2.0 and earlier don't have it.
- Returns plain text, SubRip subtitles (SRT), or JSON segments with timestamps.
- Skips silence with voice activity detection on clean recordings, which keeps timestamps exact,
  and transcribes everything when background noise could hide quiet speech.
- Ships as one native executable per platform: there's no Python or .NET runtime to install.

## Install

Find your system in the following table, and download the file for the app where you use Claude.
Each link downloads the file from the latest release.

| System | Claude Desktop | Claude Code |
|--------|----------------|-------------|
| Windows (x64) | [Download (.mcpb)][win-x64-mcpb] | [Download (.zip)][win-x64-zip] |
| macOS with Apple Silicon | [Download (.mcpb)][osx-arm64-mcpb] | [Download (.tar.gz)][osx-arm64-tgz] |
| macOS with an Intel processor | [Download (.mcpb)][osx-x64-mcpb] | [Download (.tar.gz)][osx-x64-tgz] |
| Linux (x64) | [Download (.mcpb)][linux-x64-mcpb] | [Download (.tar.gz)][linux-x64-tgz] |
| Linux (arm64) | [Download (.mcpb)][linux-arm64-mcpb] | [Download (.tar.gz)][linux-arm64-tgz] |
| Any system: the skill (optional) | [Download (.zip)][skill-zip] | [Install the plugin](#the-skill) |

The skill helps Claude when a chat can't reach the server. For more information, see
[The skill](#the-skill).

To check which Mac you have, choose **Apple menu > About This Mac**. A **Chip** line that starts
with Apple, such as Apple M2, means Apple Silicon. A **Processor** line that names Intel means an
Intel processor.

Claude Desktop for Linux is a beta for Ubuntu and Debian.

To verify a download, compare its SHA-256 hash with the one in `SHA256SUMS.txt`, on the
[releases page](https://github.com/OrihuelaConde/local-whisper-mcp/releases/latest).

[win-x64-mcpb]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-win-x64.mcpb
[win-x64-zip]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-win-x64.zip
[osx-arm64-mcpb]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-osx-arm64.mcpb
[osx-arm64-tgz]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-osx-arm64.tar.gz
[osx-x64-mcpb]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-osx-x64.mcpb
[osx-x64-tgz]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-osx-x64.tar.gz
[linux-x64-mcpb]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-linux-x64.mcpb
[linux-x64-tgz]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-linux-x64.tar.gz
[linux-arm64-mcpb]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-linux-arm64.mcpb
[linux-arm64-tgz]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-mcp-1.2.0-linux-arm64.tar.gz
[skill-zip]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/download/v1.2.0/local-whisper-skill.zip

### Claude Desktop

To add Local Whisper to Claude Desktop, install its extension:

1. Download the extension for your system from the table in [Install](#install).
2. Open the file. Claude Desktop shows the extension's details.
3. Click **Install**.
4. Optional: In the extension's settings, choose the folders with your audio, the model, and the
   language.

### Claude Code

To add Local Whisper to Claude Code, register the executable as an MCP server:

1. Download the archive for your system from the table in [Install](#install), and extract it to a
   folder that you keep.
2. Run the following command:

   ```bash
   claude mcp add local-whisper -- PATH_TO_EXECUTABLE
   ```

   Replace `PATH_TO_EXECUTABLE` with the full path of `local-whisper-mcp` (or
   `local-whisper-mcp.exe` on Windows) in that folder.

To change a setting, add it to the command as an environment variable, for example
`claude mcp add local-whisper -e LOCAL_WHISPER_LANGUAGE=es -- PATH_TO_EXECUTABLE`.

### claude.ai chats on your computer

A claude.ai chat reaches the server through the Claude desktop app on your computer:

1. Install the extension in Claude Desktop, as described in [Claude Desktop](#claude-desktop).
2. When you start a chat in claude.ai, click **+** in the message box, choose **Devices**, and pick
   your computer under **Run tasks on**. The computer has to be on, with the Claude desktop app
   open.
3. Attach the audio and ask Claude to transcribe it. Claude copies the file into the server's inbox
   folder, and the server deletes the copy after transcribing it.

### The skill

The skill is optional. With the extension alone, Claude knows when to use the server, how to pass it
a chat attachment, and which model to choose on your computer: the server's `status` tool tells it.

The skill adds what the server can't do: it tells Claude what to say when the server isn't reachable.
Without the skill, a claude.ai chat that isn't linked to your computer can't see the server, and may
try to transcribe the audio in the cloud instead of telling you how to connect it.

To add the skill to claude.ai and Claude Desktop, download [`local-whisper-skill.zip`][skill-zip] and
upload it in **Settings > Capabilities**, under **Skills**.

To add the skill to Claude Code, install the `local-whisper` plugin from the `orihuelaconde`
marketplace. First, add the marketplace:

```bash
claude plugin marketplace add OrihuelaConde/claude-plugins
```

Then install the plugin:

```bash
claude plugin install local-whisper@orihuelaconde
```

The plugin carries only the skill; register the server as described in [Claude Code](#claude-code).

## Use

Ask Claude in your own words. For example:

- "Transcribe the voice note I just attached."
- "Transcribe `C:\Users\me\Recordings\meeting.m4a` and summarize the decisions."
- "Make Spanish subtitles for `~/Videos/class.mp4`."
- "Transcribe the interview with Mirtha Legrand from her lunch show."

Video files are much larger than audio files. When a video is already on your computer, give
Claude its path instead of attaching it to the chat, so it doesn't have to travel through the chat
and back.

The server provides three tools:

| Tool | What it does |
|------|--------------|
| `transcribe` | Transcribes an audio or video file. Its parameters are `path` (absolute), `model`, `language`, `format` (`txt`, `srt`, or `json`), `vad`, and `hints`. |
| `status` | Tells Claude how to pass the audio and which model to choose on this computer. Also reports the device in use, the installed models and their sizes, downloads in progress, the inbox, the allowed folders, and the log folder. |
| `delete_models` | Deletes downloaded models to free disk space. Its description tells Claude to confirm with you first. |

When you name the people, places, or products in a recording, Claude can pass up to about eight of
them to `transcribe` as `hints`, and Whisper spells them the way you wrote them. Hints help most
with uncommon names, which Whisper otherwise spells by ear. The server takes hints from version
1.1.0.

## Configure

The Claude Desktop extension shows these settings on its page. For Claude Code and other MCP
clients, set them as environment variables:

| Variable | Default | Description |
|----------|---------|-------------|
| `LOCAL_WHISPER_MODEL` | `large-v3-turbo-q8_0` | Any model from [whisper.cpp's model list](https://huggingface.co/ggerganov/whisper.cpp/tree/main), by name (`base`) or file name (`ggml-base.bin`). `parakeet-ultra` runs [Parakeet-ultra](https://huggingface.co/handy-computer/parakeet-ultra-gguf) on transcribe.cpp instead: faster, above all without a GPU, but only for 25 European languages and without hints. `cohere-transcribe-2` runs [Cohere Transcribe 2](https://huggingface.co/handy-computer/cohere-transcribe-2.0-gguf), also without hints: the most accurate in its 14 languages except for voseo, but slow without a GPU. `tinyasr` runs [TinyASR](https://huggingface.co/TelegramMessenger/TinyASR): the smallest and fastest, on the CPU alone, with about twice the errors and without hints. |
| `LOCAL_WHISPER_LANGUAGE` | `auto` | A language code such as `en` or `es`, or `auto` to detect it. |
| `LOCAL_WHISPER_USE_GPU` | `true` | `false` runs only on the CPU. |
| `LOCAL_WHISPER_RUNTIME` | `auto` | `auto`, `cpu`, or `vulkan`. A runtime that can't load falls back to the CPU. |
| `LOCAL_WHISPER_IDLE_MINUTES` | `5` | Minutes without use before the model leaves memory. `0` frees it after every transcription. |
| `LOCAL_WHISPER_ALLOWED_ROOTS` | Your user folder | Folders the server may read audio from, separated by `;` on Windows and `:` elsewhere. The `--allowed-roots DIR...` option replaces it. |
| `LOCAL_WHISPER_INBOX_DIR` | `~/.local-whisper-mcp/inbox` | Folder for audio that clients copy to the computer. The server deletes each file there after transcribing it. |
| `LOCAL_WHISPER_MODELS_DIR` | `~/.local-whisper-mcp/models` | Folder for the downloaded models. |
| `LOCAL_WHISPER_AUTO_DOWNLOAD` | `true` | `false` stops the server from downloading missing models. |
| `LOCAL_WHISPER_THREADS` | Up to 8 | CPU threads for transcription. |
| `LOCAL_WHISPER_FFMPEG` | Found automatically | Full path of the ffmpeg executable. Without it, the server looks on the `PATH` and in the folders of winget, Scoop, Chocolatey, Homebrew, and MacPorts. |

To download a model before its first use, for example on a slow connection, run the executable with
the `download` command:

```bash
local-whisper-mcp download large-v3-turbo-q8_0
```

TinyASR has one model per language group, and the server picks it from the language of the audio.
`download tinyasr` gets the one for `LOCAL_WHISPER_LANGUAGE`; if that's `auto`, it gets only the
language detector, and the first transcription downloads the rest.

## Privacy

- Transcription runs on your computer. The server goes online only to download models from
  Hugging Face, which you can turn off with `LOCAL_WHISPER_AUTO_DOWNLOAD=false`.
- The server reads audio only inside the allowed folders and the inbox, and it deletes only files in
  the inbox: each one after transcribing it, and any left there for more than a day.
- The log in `~/.local-whisper-mcp/logs` records timings, settings, and errors, never transcripts.
  Routine entries leave out file names, but an error entry can include the path of the file that
  failed, so review the log before you share it. The server keeps a week of logs.

## Requirements

- Windows 10 or later (x64), macOS (Apple Silicon or Intel), or Linux (x64 or arm64).
- On x64, a processor with AVX2.
- For the GPU: a Vulkan driver on Windows and Linux x64, or Apple Silicon for Metal. Without one,
  the server uses the CPU. Parakeet-ultra and Cohere Transcribe 2 also use Vulkan on Linux arm64,
  and run on the CPU on a Mac with an Intel processor. TinyASR always runs on the CPU.
- For Cohere Transcribe 2: about 4 GB of free GPU memory. With less, or without a GPU, it runs on
  the CPU, about three times slower than Parakeet-ultra there, with about 2.4 GB of RAM.
- On Linux, the OpenMP runtime: `sudo apt install libgomp1` on Debian and Ubuntu. Parakeet-ultra
  and Cohere Transcribe 2 need glibc 2.28 or later, which Ubuntu 18.10, Debian 10, and later releases have.
- Optional: ffmpeg, for formats other than WAV, Ogg Opus, and MP3.

The release files aren't signed. On macOS, if Gatekeeper blocks the executable from the archive,
allow it with `xattr -dr com.apple.quarantine FOLDER`, where `FOLDER` is the extracted folder.

## Troubleshoot

- **The first transcription takes minutes.** The server is downloading the model, about 900 MB for
  the default one. Claude can follow the download with the `status` tool.
- **The first transcription on a Mac with Apple Silicon takes about 15 seconds more.** macOS
  compiles the GPU shaders once per computer.
- **The first transcriptions with `parakeet-ultra` or `cohere-transcribe-2` on a GPU take 10
  seconds more or longer.** The driver compiles its shaders once, and later transcriptions skip
  that step.
- **A transcript in Rioplatense Spanish says "puedes" where the speaker said "podés".**
  `cohere-transcribe-2` does this often. Use the default model, which keeps more of the voseo.
- **Parts of a recording are missing.** Ask Claude to transcribe it again with `vad` set to
  `false`.
- **A long recording repeats a phrase over and over in the transcript.** If Claude passed
  `hints`, ask it to transcribe the recording again without them.
- **Something else fails.** Check today's file in `~/.local-whisper-mcp/logs`.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and the
[Native AOT prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites)
for your system. To run the tests, publish the server, and pack the Claude Desktop extension, run
these commands from the repository root:

```bash
dotnet test --project tests/LocalWhisperMcp.Tests
```

```bash
dotnet publish src/LocalWhisperMcp -c Release -r win-x64 -o out
```

```bash
pwsh packaging/mcpb/pack.ps1 -Rid win-x64 -PublishDir out
```

Replace `win-x64` with the runtime identifier of your system: `osx-arm64`, `osx-x64`, `linux-x64`,
or `linux-arm64`. Native AOT builds only for the system it runs on.

The build downloads transcribe.cpp's libraries for that system from a pinned wheel on PyPI, once
per version, and checks the wheel's SHA-256. To build without a network connection, add
`-p:TranscribeCppSkip=true`; that build can't run Parakeet or Cohere
Transcribe models.

TinyASR's library is written in Rust and has no published binaries, so the build compiles it from a
pinned commit. That takes [Rust](https://rustup.rs) 1.85 or later and Git on the `PATH`. Without
Rust, `dotnet build` and `dotnet test` leave TinyASR out with a warning, and `dotnet publish` stops
with an error. To publish without TinyASR, add `-p:TinyAsrSkip=true`.

## Design notes

The measurements behind the server's design are in the repository:

- [Proof-of-concept results](poc/RESULTS.md): why the server is a C# Native AOT executable with
  Whisper.net, and how the default model, the GPU backend, and the audio decoders were chosen.
- [Gemma 4 as an alternative engine](poc/GEMMA-RESULTS.md): Gemma 4 E2B, E4B, and 12B compared
  with Whisper on public test sets with reference transcripts. Gemma 4 didn't become an engine:
  Whisper makes fewer errors, and on computers without a GPU the Whisper `small` model matches it.
- [Parakeet-ultra and Cohere Transcribe](https://github.com/OrihuelaConde/local-whisper-mcp/blob/poc/transcribe-cpp-evaluation/poc/TRANSCRIBE-CPP-RESULTS.md):
  the measurements behind the second engine, on short, long, and noisy recordings, and the
  repetition loops that its guard repairs.
- [Hints](poc/HINTS-RESULTS.md): what passing the names in a recording as a Whisper prompt does to
  the transcript, and why the list is limited to 120 characters.

## License

Local Whisper is released under the [MIT License](LICENSE). It includes components under their own
licenses, listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

Local Whisper is an independent project, not affiliated with or endorsed by Anthropic or OpenAI.
Claude is a trademark of Anthropic, PBC, and this project uses the name only to say which apps it
works with.
