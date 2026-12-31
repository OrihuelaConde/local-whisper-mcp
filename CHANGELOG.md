# Changelog

This file records the notable changes in each release of Local Whisper MCP. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). The release workflow publishes each
version's section as its release notes.

## [Unreleased]

### Added

- Cohere Transcribe 2 as an optional model: `model: "cohere-transcribe-2"` in `transcribe`, or
  `LOCAL_WHISPER_MODEL=cohere-transcribe-2` to make it the default. In our tests it made the fewest
  errors on general Spanish, on English, and on long recordings. It covers 14 languages (ar, de,
  el, en, es, fr, it, ja, ko, nl, pl, pt, vi, zh), ignores `hints` and `vad`, and tends to turn
  Rioplatense voseo into tú forms. The server downloads its 2.35 GB file on first use, with a
  pinned SHA-256. It uses about 4 GB of GPU memory. Whisper stays the default.
- TinyASR as an optional engine: `model: "tinyasr"` in `transcribe`, or
  `LOCAL_WHISPER_MODEL=tinyasr` to make it the default, transcribes with Telegram's TinyASR through
  its own library. It's for computers without a capable GPU: it runs only on the CPU, it's faster
  than the other engines there, and its models take about 40 MB per language group. It makes about
  twice as many errors as the default Whisper model, so Whisper stays the default. It covers about
  75 languages, detects the language, and ignores `hints` and `vad`. The server downloads only the
  model for the language of the audio, from a pinned commit and with a pinned SHA-256.
- The skill tells Claude when `cohere-transcribe-2` fits: the user asks for it, or for the best
  accuracy, on a computer with a GPU.
- The skill respects the default model that the user chose in the settings: Claude picks another one
  only when the user asks for it, or for a language that the default doesn't cover.
- Claude can use the server well without the skill: `status` returns a `guidance` field that says how
  to pass a chat attachment through the inbox and which model to choose. The server writes it for the
  computer, from the default model that the user set, the device, the installed models, and ffmpeg.

### Changed

- The build compiles TinyASR's library from a pinned commit with Cargo, so publishing the server
  requires Rust 1.85 or later. `-p:TinyAsrSkip=true` leaves TinyASR out.
- On Windows, the server asks to run at full speed, because Windows can slow down a process without
  a window. In a test with that mode forced, TinyASR took about six times longer.
- transcribe.cpp goes from 0.4.1 to 0.6.0.
- A model on transcribe.cpp that runs out of GPU memory falls back to the CPU.
- Transcripts in Chinese and Japanese have no spaces between segments in the `txt` format.

### Fixed

- The log no longer includes the phrase that a repetition loop repeated, only its length.

## [1.2.0] - 2026-11-10

### Added

- Parakeet as a second engine: `model: "parakeet-ultra"` in `transcribe`, or
  `LOCAL_WHISPER_MODEL=parakeet-ultra` to make it the default, transcribes with Moondream's
  Parakeet-ultra through transcribe.cpp. On the proof-of-concept machine it was 3 to 6 times faster
  than Whisper on a GPU and 11 times faster than Whisper `small` on a CPU, with fewer errors on
  long and noisy recordings. It covers 25 European languages and ignores `hints` and `vad`. The
  server downloads its 740 MB model on first use, with the same SHA-256 check as Whisper models.
  It runs on Windows x64, Linux x64 and arm64 (glibc 2.28 or later), and macOS: on Vulkan, on
  Metal on Apple Silicon, and on the CPU on Intel Macs and wherever no GPU is available.
  Whisper stays the default. The measurements are in `poc/TRANSCRIBE-CPP-RESULTS.md` on the
  `poc/transcribe-cpp-evaluation` branch.
- A guard against Parakeet's repetition loops: a stretch where the decoder gets stuck is
  transcribed again in two parts, and the log records each repair.
- `status` lists the engine of each installed model and of the loaded one.

### Changed

- The build downloads transcribe.cpp's libraries for the target platform from its pinned PyPI
  wheel, checks the wheel's SHA-256, and ships them in `runtimes/transcribe/<rid>/`.
- The build and release workflows also download Parakeet-ultra, run the tests that need it, and
  transcribe the sample with it on the CPU on every platform.
- The skill tells Claude when `parakeet-ultra` fits: no GPU, long or noisy audio, a European
  language, and no names to spell.
- The build requires the .NET SDK 10.0.403 or later, whose Native AOT compiler, 10.0.14, fixes
  GHSA-p3jp-9v83-76w9. An older SDK compiled the server with an affected version.

## [1.1.0] - 2026-11-04

### Added

- `hints` parameter in the `transcribe` tool: names and terms that the audio is likely to contain,
  up to 120 characters, which Whisper reads as a prompt so it spells them as given. The skill tells
  Claude when to pass them, and to pass them only to a server that lists the parameter. The
  measurements are in `poc/HINTS-RESULTS.md`.
- Claude Desktop extension (`.mcpb`) for Linux x64 and arm64, for the beta of Claude Desktop on
  Ubuntu and Debian. Linux needs the OpenMP runtime (`libgomp1`), which the README now lists.
- When Whisper's native library doesn't load, `transcribe` returns the loader's error and how to
  fix it, such as installing `libgomp1` on Linux, instead of a generic error.
- The Local Whisper logo and a short demo video at the start of the README, and the logo's icon in
  the Claude Desktop extension, the Claude Code plugin's listing, and the MCP Registry entry.
- A "Design notes" section in the README that links the measurements behind the design: the
  proof-of-concept results and an evaluation of Gemma 4 as an alternative engine, which keeps
  Whisper as the only one.

### Changed

- When Local Whisper isn't reachable from a chat, the skill gives a short numbered setup that works
  from claude.ai in a browser, the mobile app, and the Claude desktop app: install the desktop app,
  install the extension from the README's install table, and attach the recording in a new chat, in
  the desktop app or in a claude.ai chat linked to the computer, which also works from the mobile
  app. It adds the ffmpeg step only for formats that need it, links the install table instead of
  the releases page, and says that the first transcription downloads the model once.
- When the server can't read a chat attachment, the skill asks for the file's path on the computer
  and says how to copy it on Windows and macOS. In a chat linked to the computer, it suggests paths
  instead of attachments for many recordings or a large video.
- The plugin's listing says that it works with the Local Whisper extension or server, and its README
  gives the setup steps for claude.ai and the Claude desktop app.
- The Claude Desktop extension's description matches the plugin's: audio and video on your own
  computer, on the GPU or the CPU, as text, SRT subtitles, or JSON.
- The Claude Code plugin lives in the `plugin` folder, so installing it brings the skill without
  the server's source code.
- The README's install section is a table with a direct download for each system and app, and for
  the skill. When a release is published, a workflow points those links at its files.

## [1.0.0] - 2026-10-09

The first public release. Versions before 1.0.0 were internal test builds.

### Added

- MCP server over stdio that transcribes audio files on the user's computer with Whisper
  (whisper.cpp through Whisper.net), published as a Native AOT executable for `win-x64`,
  `linux-x64`, `linux-arm64`, `osx-arm64`, and `osx-x64`.
- `transcribe` tool with the parameters `path`, `model`, `language`, `format` (`txt`, `srt`, or
  `json`), and `vad`. Plain text breaks into paragraphs at pauses of 2 seconds or more.
- `status` tool that reports the device in use, the installed models and their sizes, downloads in
  progress, the inbox, the allowed folders, and the log folder.
- `delete_models` tool that deletes the named models, or all of them, to free disk space.
- GPU transcription through Vulkan on Windows and Linux x64 and through Metal on Apple Silicon,
  with automatic fallback to the CPU.
- Decoding of WAV (8- to 32-bit integer, floating point, and `WAVE_FORMAT_EXTENSIBLE`), Ogg Opus,
  and MP3 without ffmpeg, matching ffmpeg's output. Other formats and the audio of video files go
  through ffmpeg, which the server finds on the `PATH`, in package manager folders, or at
  `LOCAL_WHISPER_FFMPEG`.
- Model downloads from Hugging Face on first use, checked against the published SHA-256, that
  continue in the background when a call returns first, and a `download` command to fetch models
  ahead of time. The default model is `large-v3-turbo-q8_0`.
- Voice activity detection with Silero VAD on clean recordings, decided from the spread between the
  recording's loud and quiet moments, with the loudness evened out before detection.
- The model leaves memory, including GPU memory, after 5 idle minutes by default.
- Allowed folders for reading audio, and an inbox at `~/.local-whisper-mcp/inbox` for audio that
  clients copy to the computer, which the server deletes after transcribing it.
- Daily log files in `~/.local-whisper-mcp/logs`, kept for a week, that never contain transcripts
  and leave file names out of routine entries.
- Claude Desktop extension (`.mcpb`) for Windows and macOS, with a folder picker for the folders
  with audio, checkboxes for the GPU and automatic downloads, a number field for the idle minutes,
  and an optional file picker for ffmpeg.
- Local Whisper skill, as a zip for claude.ai and as a Claude Code plugin in the `orihuelaconde`
  marketplace (`OrihuelaConde/claude-plugins`). It tells Claude how to use the server in each kind
  of chat, and how to connect the server from Claude Code, claude.ai, or the Claude desktop app
  when it isn't reachable.
- Settings through environment variables: `LOCAL_WHISPER_MODEL`, `LOCAL_WHISPER_LANGUAGE`,
  `LOCAL_WHISPER_USE_GPU`, `LOCAL_WHISPER_RUNTIME`, `LOCAL_WHISPER_IDLE_MINUTES`,
  `LOCAL_WHISPER_ALLOWED_ROOTS`, `LOCAL_WHISPER_INBOX_DIR`, `LOCAL_WHISPER_MODELS_DIR`,
  `LOCAL_WHISPER_AUTO_DOWNLOAD`, `LOCAL_WHISPER_THREADS`, and `LOCAL_WHISPER_FFMPEG`.

[Unreleased]: https://github.com/OrihuelaConde/local-whisper-mcp/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/OrihuelaConde/local-whisper-mcp/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/OrihuelaConde/local-whisper-mcp/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/OrihuelaConde/local-whisper-mcp/releases/tag/v1.0.0
