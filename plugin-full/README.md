# Local Whisper

A skill that has Claude transcribe audio and video with Local Whisper, an MCP server that runs
Whisper on your own computer, so your recordings never leave it.

## What the plugin does

The plugin carries one skill and, for Claude Code, a small launcher that downloads and starts the
server. The skill tells Claude the following:

- When to use Local Whisper: whenever you ask for a transcript, subtitles, or a summary of a
  recording, or attach one.
- How to hand over a chat attachment: in a claude.ai chat linked to your computer, Claude copies
  the file into the server's inbox folder on that computer, and the server deletes the copy after
  transcribing it.
- What to tell you when the server isn't reachable: the steps to connect it, instead of
  transcribing the recording in the cloud.

## Install

The plugin doesn't include the server, so install Local Whisper on your computer first. Each
download is in the [install table](https://github.com/OrihuelaConde/local-whisper-mcp#install).

To use it in claude.ai or the Claude desktop app, follow these steps:

1. If your computer doesn't have the [Claude desktop app](https://claude.ai/download), install it
   and sign in.
2. Download the Local Whisper extension for your system, open the file, and click **Install** in
   Claude Desktop. If your system asks which app to open the file with, choose Claude.
3. For recordings other than WAV, Ogg Opus, and MP3, such as M4A or video, install
   [ffmpeg](https://ffmpeg.org): `winget install --id Gyan.FFmpeg` on Windows, or
   `brew install ffmpeg` on a Mac.
4. Start a new chat in Claude Desktop, attach the recording, and ask Claude to transcribe it. From
   a browser or the mobile app, link the chat to your computer first: click **+** in the message
   box, choose **Devices**, and pick your computer. For many recordings or a large video, give
   Claude the files' paths on your computer instead of attaching them.

To use it in Claude Code, run the following command in a session to add the plugin:

```text
/plugin install local-whisper --marketplace OrihuelaConde/claude-plugins
```

In Claude Code the plugin also starts the server. The first time, its launcher downloads the
server for your system from the
[GitHub release](https://github.com/OrihuelaConde/local-whisper-mcp/releases), 20 to 50 MB, checks
it against the SHA-256 that the plugin lists, and keeps it in the plugin's data folder,
`~/.claude/plugins/data/`. If you already registered the server with `claude mcp add`, remove that
registration with `claude mcp remove local-whisper` so that only one server runs. The Claude
desktop app and claude.ai don't start servers from plugins, so they still need the extension.

If you ask for a transcript before the server is reachable, Claude gives you these steps instead of
sending the recording anywhere else.

## Use

Ask Claude in your own words. For example:

- "Transcribe the voice note I just attached."
- "Transcribe `C:\Users\me\Recordings\meeting.m4a` and summarize the decisions."
- "Make Spanish subtitles for `~/Videos/class.mp4`."

## Data

In the Claude desktop app and claude.ai, the plugin runs nothing, makes no network requests, and
stores nothing: it only instructs Claude to call the Local Whisper tools on your computer. In Claude
Code, its launcher also downloads the server once from the project's GitHub releases. The server transcribes there: audio and transcripts
stay on your computer, and the server goes online only to download Whisper models from Hugging
Face. For details, see [Privacy](https://github.com/OrihuelaConde/local-whisper-mcp#privacy).

## License

Released under the [MIT License](LICENSE).
