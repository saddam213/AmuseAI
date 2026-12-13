# Context and memory for language models

A language model reads the whole conversation every time it answers. The **context** is how much it can hold at once: your messages, its replies, attached documents and tool results. A bigger context needs more memory, so Amuse 4.2 starts small and grows the context as the conversation gets longer.

This page explains what you see while that happens, and the settings that control it.

---

## The context grows as you chat

- When you click **Load**, Amuse sets aside a small context, so the model loads quickly and uses less memory.
- When the conversation needs more room, the context is extended, up to the model's maximum or the limit you set.
- With tools, results are trimmed to fit, and when the context is full the model is asked to answer with what it has.

You don't have to do anything: a short chat stays small, and a long one keeps going.

## See the context and where its cache is

Under the conversation, **Tokens** counts the tokens in the conversation so far. Hover over it to see the size of the context and where its cache is kept:

![The context tooltip on the Tokens counter](../images/text/context-progress.png)

| Message | What it means |
|---|---|
| **Context: 8,192 of 1,048,576 tokens, the cache is in GPU memory** | 8,192 tokens are set aside so far, out of the most this model allows. The conversation's cache is on the graphics card. This is the fast case. |
| **Context: 32,768 of 1,048,576 tokens, the cache is in system memory and generation is slower** | The graphics card ran out of room for the cache as the context grew, so it moved to system memory. Replies still work but arrive more slowly. |

The first number steps up each time the context grows.

The progress bar under the conversation shows the same thing at a glance: the tokens the conversation uses, out of the most the context can grow to. It stays filled after each answer, so a nearly full bar means it's time to start a new conversation.

A token is a piece of a word. As a rough guide, 1,000 tokens is about 750 English words.

**If the cache moves to system memory** and replies get slow, any of these brings it back:

- Start a new conversation (the bin button), so the context is small again.
- Pick a smaller quality version of the model (for example Q4_K instead of Q8_0), which leaves more room on the card.
- Lower **Context Size**, or set **Cache Type** to **Q8_0** (see below).

## Memory: where the model runs

The **Memory** setting next to the model decides where the model and its cache are kept. **Auto** chooses from the model's size and your card, and shows its choice in brackets, for example **Auto (High)**.

| Memory | What it does |
|---|---|
| **High** | Runs the whole model on the graphics card and keeps the cache there too. The fastest. |
| **Medium** | Runs the model on the graphics card and keeps the cache in system memory. Saves graphics memory in long conversations. |
| **Low** | Runs the model on the processor and keeps the cache in system memory. The slowest. |
| **Balanced** | Uses the **GPU Layers** and **GPU Cache** values from the execution options. |

Change **Memory** before you click **Load**.

## Execution options

Click the **gear** button next to **Memory** to open the execution options for the selected model.

![The execution options for a language model](../images/text/execution-options.png)

| Option | What it does |
|---|---|
| **Context Size** | The most tokens the conversation and the reply may use. **0** uses the model's maximum. Memory is only taken as the conversation grows. |
| **Initial Context Size** | The tokens set aside when the model is loaded (2,048 or more). Raise it if you always start with long documents, so the context doesn't have to grow straight away. |
| **Context Growth** | The tokens added each time the conversation needs more (2,048 or more). Smaller steps use less memory but grow the context more often. |
| **Cache Type** | How the conversation's cache is stored. **Default** is Float16. **Q8_0** and **Q4_0** use less memory with some loss of quality. |
| **GPU Cache** | Keeps the conversation's cache in graphics memory (used when **Memory** is **Balanced**). |
| **GPU Layers** | How many of the model's layers run on the graphics card, **-1** for all of them (used when **Memory** is **Balanced**). |
| **Threads** | Processor threads for layers kept in system memory, **0** for one per core. |
| **Flash Attention** | A faster way of running the model that uses less memory. **Auto** lets the backend decide. |

Models that understand images start with a context of at least 8,192 tokens, because a picture takes a lot of them.

## Advice by graphics memory

| Your card | Suggestion |
|---|---|
| **8 GB or less** | Use a small model (see [Choosing a language model](choosing-a-language-model.md)) and leave everything on **Auto**. If long chats slow down, start a new conversation. |
| **12 to 16 GB** | A model a few GB smaller than your card leaves room for a long conversation in graphics memory. |
| **24 GB or more** | The large models fit at **Q4** quality with **Auto (High)**. For very long documents, set **Cache Type** to **Q8_0** before loading. |

---

## Troubleshooting

| Problem | Try this |
|---|---|
| Replies suddenly get slower in a long chat | The context line will say the cache is in system memory. Start a new conversation, or see the list above. |
| **Auto** shows **(Medium)** or **(Low)** | The model is larger than the card's memory. Choose a smaller quality version, or a smaller model. |
| A long conversation or a large document no longer fits | Set **Context Size** to **0** so the model's maximum is used, or start a new conversation with only the documents you need. |
| A model takes a long time to load | Lower **Initial Context Size** back to its default. |

**Related:** [Choosing a language model](choosing-a-language-model.md) · [Converse, Instruct and Image to Text](converse-and-instruct.md) · [Tool calls](tool-calls.md)
