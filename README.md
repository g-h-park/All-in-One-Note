# All in One Note

A Windows notebook for research with AI. Clip a paragraph, capture a diagram, and keep the source alongside it. Organize your work in local Markdown folders and turn selected project notes into a portfolio or CV.

**[Download for Windows](https://github.com/g-h-park/All-in-One-Note/raw/refs/heads/main/All-in-One-Note-Windows.zip)** · [한국어 안내](README.ko.md) · v0.4.0 · Windows 10/11 · .NET Framework 4.8

![All in One Note with the default dark theme and lime accent](reader.png)

## Start in a minute

1. Download the Windows ZIP above, extract it, and run **AllInOneNote.exe**. If you used GitHub’s **Code → Download ZIP**, extract the **All-in-One-Note-Windows.zip** inside it as well. The executable is unsigned. You can also build from source.
2. Click **+** next to **Projects**, name a project, and open a note. Keep the app running in the background.
3. Copy text or an image from a paper or chat and press **Ctrl + Alt + V**. To capture a diagram, press **Ctrl + Alt + S** and drag across it. Press **Esc** to cancel.
4. Enter a paper title, page number or link in **Source or URL**. Subsequent clips in this note include that source. Switching notes clears the field.

No account or API key is required for local note-taking. A connected AI client handles summaries. The notebook does not monitor your conversations or continuously collect clipboard data.

## Choose your language and theme

Open **Appearance** with **Ctrl + ,**. The language menu at the top switches between English, 한국어, 日本語 and 简体中文. The first launch follows your Windows UI language, with English as the fallback. Switching languages leaves your Markdown, filenames and shared instructions intact.

The default theme is **Dark** with **Lime** (`#95E33F`). Pick Light or Paper, tune hue, saturation and brightness, or enter a HEX color. Choose page, sidebar and text colors individually. Adjust the font, size, spacing, text width, header artwork and list density. Select **Save changes** to keep your choices or **Esc** to cancel. Upgrading preserves your saved appearance. **Reset → Save changes** applies the new defaults and keeps your language.

![Appearance settings with the language selector and live color controls](design.png)

## Connect your AI client

Start with a test project. Open **AI connection**, select **Read** or **Read + append**, then click **Save access**. All projects start with access turned off. Copying a configuration alone does not enable sharing.

### Codex

Use **one** of these methods.

- In **Settings → MCP servers**, add a STDIO server named `all-in-one-note`. Set the command to the full path of the executable and add `--mcp` as an argument.
- In All in One Note, click **Codex · TOML → Open Codex config**. Paste the copied block at the end of `%USERPROFILE%\.codex\config.toml` and save. If the section already exists, update it in place. If the file does not exist, use Codex settings. The app opens the default configuration in Notepad without writing to it.

For example, if your executable is at `D:\AllInOneNote.exe`, the TOML is

```toml
[mcp_servers.all-in-one-note]
command = "D:\\AllInOneNote.exe"
args = ["--mcp"]
```

Keep the executable at the configured path. If you use a custom vault, copy the generated configuration to include its location. Restart Codex and open a new conversation.

> Use All in One Note to list the projects I shared. Read my instructions and summarize the open questions in my project. Do not save anything yet.

If you enabled append access, try a second request.

> Append only the confirmed results to the current project’s “Lab notes” note. Include the source and tell me which note you updated.

If you see no projects, check **Save access** and the vault path. If no tool appears, check the executable path, duplicate TOML sections and the client's MCP settings. [Codex MCP documentation](https://developers.openai.com/codex/mcp/)

### Other clients

| Client | Setup |
| --- | --- |
| [Claude Desktop](https://support.claude.com/en/articles/10949351-getting-started-with-local-mcp-servers-on-claude-desktop) | Install `AI/All-in-One-Note-Claude.mcpb` in a compatible desktop client, or merge the copied JSON into `claude_desktop_config.json`. |
| [Gemini CLI](https://google-gemini.github.io/gemini-cli/docs/tools/mcp-server.html) | Merge the server entry from **Claude / Gemini CLI · JSON** into `mcpServers` in `~/.gemini/settings.json`. |
| [ChatGPT Desktop](https://help.openai.com/en/articles/20001256-plugins-in-chatgpt) | The bundled `AI/All-in-One-Note-ChatGPT.zip` requires support for local Windows plugins and personal ZIP installation. Availability depends on the client and account. |
| Web chats and other clients | **Copy for AI** sends your selection or the whole note plus shared instructions to the clipboard. Paste it into the chat. Attach files separately. |

The server uses local STDIO. This package does not provide a remote MCP endpoint. Bundled extensions use the default vault. Client support and live account installation have not been tested for every product.

## Notes and portfolios

| Action | Shortcut |
| --- | --- |
| New note / search current project | Ctrl + N / Ctrl + K |
| Toggle reading and editing / save | Ctrl + E / Ctrl + S |
| Toggle sidebar | Ctrl + Shift + F |
| Insert clipboard content while editing | Ctrl + V |
| Clip to the open note / capture a region | Ctrl + Alt + V / Ctrl + Alt + S |

Use **Attach** or drag in files. Notes support headings, lists, quotes, code blocks, tables, links, images and bar charts. LaTeX and Mermaid are preserved as source for compatible external viewers. Edits save automatically after a short pause.

Choose **Portfolio · CV → New entry** to record dates, your role, contributions, evidence and limitations. Select entries across projects and choose **Export CV**. The HTML embeds selected text, tables, charts and linked PNG, JPEG or GIF images up to 8 MiB each. Review it before sharing. Open it in a browser and press **Ctrl + P** to print to PDF. Keep the `CV · ` or Korean `이력 · ` filename prefix to retain an entry in the list.

To make a chart, use **Edit → Chart**. Use one unit per chart and one label and value per line.

```chart
Runtime (ms)
Baseline | 12.4
Revised | 9.6
```

## Storage and privacy

- Notes live in `%LOCALAPPDATA%\AllInOneNote\Notes`. Back up this folder. Projects use `Projects/<project>/<note>.md` with attachments in `assets/`. To restore a trashed note, move it out of the project's `.trash` folder.
- `INSTRUCTIONS.md` holds shared instructions. `.appearance.json` stores the layout and language. For a custom vault, pass the same `--vault "D:\MyNotes"` to the desktop app and MCP server.
- Connected clients share project permissions. Clients with read access can read shared instructions, notes and linked PNG, JPEG and GIF images up to 5 MiB. A client may transmit content to its AI provider. Local files are plaintext. Turn off sharing before replacing a project folder with another of the same name.
- Append access permits new notes, appending content, adding portfolio entries and attaching PNGs. MCP tools cannot replace or delete existing text. Add `--read-only` to a client's arguments to disable writes for that client.
- Notes have a 4 MiB limit. The reader previews up to 320,000 characters. There is no built-in cloud sync, phone history import, PDF text extraction, OCR or transcription.

## Build and test

Run in PowerShell from the repository root on Windows.

```powershell
.\build.cmd test
.\package.ps1
```

The build uses the .NET Framework C# compiler. The executable is in `bin/` and distribution ZIPs are in `dist/`. Tests use temporary vaults under `bin/`. They cover local MCP calls, permissions, concurrent edits, rendering, portfolio export and the four UI languages. The packaging script includes only explicit distribution files.

