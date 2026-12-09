# Advanced tool use: files and the web

[![Advanced tool use](../images/text/video-12-thumbnail.jpg)](https://youtu.be/Yd83RBbv8Zc)

*Video: a language model that finds and reads your files, creates new ones, and researches the web.*

With tools switched on, a language model in Amuse can do real work on your PC: find and read your files, write new files such as a logo, a brand sheet or a web page, and look things up on the web. Everything runs locally; only the web tools reach the internet, and only after you allow it.

This page builds on [Tool calls](tool-calls.md), which covers the basics and every built-in tool.

---

## Before you start

- **Model:** tools need a model that supports them (Qwen 3 and Qwen 4, Gemma 4, GPT-OSS, Granite, Nemotron, LFM3, Mistral and others). Bigger models plan multi-step jobs better. We used **Qwen 4 - 35B A3B** (Q4_K) on an NVIDIA RTX PRO 4500 (32 GB), with **Memory** on **Auto (High)** so the whole model runs on the graphics card. See [Choosing a language model](choosing-a-language-model.md) and [Context and memory](context-and-memory.md).
- **Web search:** works without any setup (DuckDuckGo), but results are much better with a **Tavily** key. Add it in **Settings → General → Access Tokens → Tavily Access Token** and click **Save Changes**. Tavily also returns cleaner text when the model reads a web page.
- **Where new files go:** the **File Write** tool always saves into your **Workspace** folder (by default `Workspace` next to your History folder; change it in **Settings → General → Workspace**). File Read and File Search look there first when you name a file without a folder. It never overwrites a file: if the name is taken it saves `name (2).ext`.

## Switch on the tools for the job

1. Open **Text → Converse**, choose your graphics card under **Device**, pick the model and click **Load**.
2. Turn on **Tool Calls Enabled**.
3. Click the tools you want in the grid. Hover over an icon to see its name. Fewer tools means fewer wrong choices, so switch on only what the job needs.
4. To keep a set of tools, save a **Preset**; the tools you picked are saved with it, and **Last Used** remembers them per model.

![Tool Calls Enabled and the tool grid](../images/text/advanced-tools-grid.png)

The grid, left to right:

| Row | Tools |
|---|---|
| 1 | Date & Time, Calculator, System Info, Screenshot, **File Search**, **File Read**, **File Write** |
| 2 | Application, **Web Search**, **Web Page**, World News, **Weather**, **Wikipedia** |

For this page we switched on the tools in bold, plus Date & Time, which is on by default.

---

## Example 1: find and read your own files

```text
Use File Search to look in E:\AmuseDemo for my notes about a trip to Kyoto, then read them and give me the plan in five short bullet points.
```

The model calls **File Search** with the folder you named, finds `kyoto-trip-ideas.txt`, then asks to read it with **File Read**. Amuse asks first and shows exactly which file:

![The Dangerous Action prompt before reading a file](../images/text/advanced-tools-permission.png)

Click **Yes**, and the answer is built from your own notes. Click a **Tool Call** block to see what the model asked for and what came back.

![The plan, with the File Search and File Read calls](../images/text/advanced-tools-read.png)

## Example 2: create a brand kit and a web page

```text
Use the File Write tool to create a small brand kit for a new café called Moonbean: a simple SVG logo in cream and gold, saved as moonbean-logo.svg, a brand sheet saved as moonbean-brand.md with the colours, fonts and tone of voice, a one page website saved as moonbean-index.html that uses the brand colours and shows the logo, and a README.md that explains the files.
```

The model calls **File Write** once per file. Each saved file gets a card under the answer:

- **SVG and image files** show a preview first.
- Click the file's **name** to show it in File Explorer.
- **⧉ Copy Path** copies the full path; **↗ Open** opens it in its default app (an `.html` file opens in your browser).

![The brand kit: a logo preview and file cards](../images/text/advanced-tools-files.png)

This took Qwen 4 about 30 seconds for four files, at around 130 tokens a second. Here's the web page it wrote, opened in a browser:

![The Moonbean web page](../images/text/advanced-tools-site.png)

> **Start a new conversation for each job, and check the Tool Call blocks.** Every saved file has a **Tool Call: File Write Tool** block above the answer. In our tests on Amuse 4.2, Qwen 4 saved all four files every time when the request opened a new conversation. When the same request followed an earlier job in the same conversation, it answered "Here's your brand kit" without calling File Write in about half the runs, so nothing was saved. Click the **bin** button under the conversation before a new job, and if an answer has no Tool Call block above it, ask again.

## Example 3: research the web and save a report

```text
Use Web Search to find when Kyoto's cherry blossoms are usually in full bloom and the best places to see them, read the most useful page with the Web Page tool, then use File Write to save a short report with the sources as kyoto-blossom.md.
```

Three tools in a row: **Web Search** (with a Tavily key), **Web Page** to read the best result, and **File Write** for the report with its source links. Web tools ask for **External Access** before they go online.

![A web search, a web page and a saved report](../images/text/advanced-tools-web.png)

> Ask for what's usually true, or give the year. When we asked about "next spring", the model assumed the wrong year: it doesn't know today's date unless it calls the Date & Time tool.

## Example 4: weather and Wikipedia

```text
Use the Weather tool to get the forecast for Kyoto for the next three days, and the Wikipedia tool to tell me about Kinkaku-ji. Keep it short.
```

![Weather and Wikipedia answers](../images/text/advanced-tools-weather.png)

**Name the tools.** When we asked the same question without naming them, Qwen 4 (with thinking off) answered straight away without calling any tool, and made up the forecast and some of the history. With the tools named, it called both and the answer matched the real forecast and the Wikipedia article. If you see an answer with no **Tool Call** blocks where you expected one, don't trust it: ask again and name the tool.

---

## Permissions

Tools that read your files, write files, run programs or go online ask first:

| Tool | Dialog | What it shows |
|---|---|---|
| File Read, File Write, MCP tools | **Dangerous Action** | `Read file: …`, `Write file: …` |
| Application (start a program, open a link) | **Dangerous Action** | `Run program or script: …`, `Open link: …` |
| Web Search, Web Page, Wikipedia, Weather, World News | **External Access** | which tool will send data online |

Click **Yes** to allow it once. Tick **Don't Ask Again** to remember your answer for that kind of tool; you can change it any time in **Settings → LLM Tools** (**Enable External Tools**, **Enable Dangerous Tools**, **Enable Execute Tools**). If you answer **No**, the model is told and carries on without it.

## Settings → LLM Tools

| Setting | What it does |
|---|---|
| **Max Tool Rounds** | How many rounds of tool calls the model may make for one answer (default 16). When it's reached, the model is asked to answer with what it has. |
| **Enable External Tools / Dangerous Tools / Execute Tools** | Your saved answers to the tool permission prompts. |
| **Enable External Links** | Your saved answer to the prompt shown when you click a web link in an answer. |
| **Blocked File Types** | File types the **Open** button on a file card won't open (programs and scripts, by default). |
| **MCP Servers** | Add more tools from MCP servers. See [Tool calls](tool-calls.md#more-tools-with-mcp-servers). |

## Tips

- **Say where to look.** "Find my notes in E:\Notes" is faster and more reliable than searching the whole PC.
- **Name the files you want.** "Save it as kyoto-blossom.md" gives you a predictable file name.
- **Name the tools you want used** ("use File Search…", "use the Weather tool…"). It's the single biggest help.
- **Ask for one job at a time** with smaller models; big models like Qwen 4 can plan several steps in one request.
- **Click a Tool Call block** in the answer to see exactly what the model asked for and what came back.
- **Long web pages are cut** to fit the model's context, and the model is told when that happens. Ask a follow-up question for more detail.

## Troubleshooting

| Problem | Try this |
|---|---|
| **Tool Calls Enabled** is greyed out | The model doesn't support tools. Pick another model. |
| The model answers without using a tool | Switch on the tool in the grid, and ask for it by name: "search the web for…". |
| Web search results are poor | Add a Tavily key in Settings → General → Access Tokens. |
| **Open** on a file card says **File Blocked** | That file type is in **Blocked File Types** (Settings → LLM Tools). |
| You can't find a saved file | Click its name on the file card to show it in File Explorer. New files are in your Workspace folder (**Settings → General → Workspace → Open**). |

---

**Related:** [Tool calls](tool-calls.md) · [Converse, Instruct and Image to Text](converse-and-instruct.md) · [Settings](../settings.md)
