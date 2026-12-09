# Long videos: a one minute short film with scenes and dialogue

[![Long videos with chunking](../images/video/video-11-thumbnail.jpg)](https://youtu.be/thEiabMAupY)

*Video: a one minute film with three characters, four scenes and spoken lines, step by step.*

A video model makes a few seconds of video in one pass. **Chunking** lets Amuse make a much longer video as a series of chunks of about five seconds, each one starting from the last frame of the one before, and join them into one video.

On its own, that gives one long continuous shot, and a shot that runs for a minute slowly loses quality: colours grow harsher and details drift. Films don't work that way. They **cut**. This page shows how to write a prompt that cuts from scene to scene, with people who talk to each other, so one generation gives you a short film:

- a **cast** described once, with a voice for each person,
- **one spoken line per chunk**,
- a **cut at the end of every chunk**: to whoever speaks next, or to the next place.

Everything here uses **MiniMax H3 Video**, which makes picture and sound together and follows dialogue well. Every example lists its full prompt and settings, so you can make the same video yourself.

| Example | Length | What it shows |
|---|---|---|
| [Starter: two people, two places](#starter-two-people-two-places-15-seconds) | 15 seconds, 3 chunks | The smallest test of a cut: a cafe, a cut to a park, and three spoken lines. About 11 minutes to make. |
| [A. The camping trip](#a-the-camping-trip-61-seconds) | 61 seconds, 12 chunks | Three friends, four places, twelve lines, a cut in every chunk. This is the film from the video. |
| [B. Coming home](#b-coming-home-61-seconds) | 61 seconds, 12 chunks | A quieter family story: a front door, a kitchen, a dinner table and a porch, in warm evening light. |
| [C. Landing day](#c-landing-day-61-seconds) | 61 seconds, 12 chunks | Science fiction: a starship bridge, an engine room, an airlock and an alien valley, with a big change of light at the end. |

For the basics of chunking and chunk tags, see [Long videos with chunking](chunking.md).

---

## Before you start

- Chunking works in **Text → Video** and **Image → Video**. It does not work with **MiniMax H3 Reference** in Media → Video.
- **Latent Upscale** on the Advanced tab must be **None**, or chunking is turned off.
- Long videos take a while: a one minute video took about 45 minutes on an NVIDIA RTX PRO 4500 (32 GB), around 3 minutes 40 seconds for each chunk. Memory use stays the same however long the video is, because each chunk is written out as soon as it's finished.
- We used the **Q8_0** version of the model for the best quality. The smaller **Q4_K** version works the same way and needs less memory.
- Try the [15 second starter](#starter-two-people-two-places-15-seconds) first. It takes about 11 minutes and shows whether your prompt style works before you commit to a full minute.

---

## How a cut carries into the next chunk

Each chunk starts from the last frame of the chunk before it. So if a chunk **ends** in a new place, the next chunk **starts** there:

```text
Chunk 1   The man talks to the woman in the cafe.
Chunk 2   She answers. Then the shot cuts to the park.     <- transition chunk
Chunk 3   Starts in the park, because that is where chunk 2 ended.
```

MiniMax H3 understands cuts written like this, with a time counted from the start of that chunk:

```text
[Shot 2] At 00:03.500, the camera cuts to a wide shot of a green city park...
```

A chunk is a little over 5 seconds, so a cut at 3.5 seconds leaves about a second and a half of the new scene. That is enough for the next chunk to pick it up.

![The starter example: the cafe, the cut to the park, and the bench](../images/video/long-starter.jpg)

---

## 1. Set the length

1. Open **Video → Text → Video**, choose your graphics card under **Device**, pick **MiniMax H3 Video** and click **Load**.
2. Switch on **Allow Chunking**. The length is no longer limited to a single pass.
3. Type the length in **Seconds**. Amuse snaps it to a frame count the model accepts and shows it under **Frames**.
4. Leave **Chunk Size** at its default: 124 frames, a little over 5 seconds.

| Length you want | Type | Frames | Chunks |
|---|---|---|---|
| 15 seconds | 15 | 362 | 3 |
| 30 seconds | 30.5 | 736 | 6 |
| 60 seconds | 61 | 1467 | 12 |

![Allow Chunking, Seconds and Chunk Size](../images/video/long-length.png)

## 2. Describe the cast once, at the top

The text **before the first chunk tag** is sent with every chunk. Put everything there that must stay the same:

```text
non_diegetic_music: N/A

overall_soundscape: Natural ambience that fits each location, with clear close voices. No music.

integrated_multimodal_description: Live-action, cinematic, bright natural daylight. Three people appear throughout: Ben, a big man in his thirties with curly brown hair, a beard and a red flannel shirt, who has a deep, cheerful voice (S1); Maya, a woman in her thirties with black hair in a ponytail and a green rain jacket, who has a dry, confident voice (S2); and Leo, a slim man in his twenties with blond hair, glasses and a yellow hoodie, who has a light, nervous voice (S3).
```

- **Give each person clothes and hair that are easy to tell apart.** The description is what keeps them the same from scene to scene.
- **Describe each voice**, and give each speaker a label: **(S1)**, **(S2)**, **(S3)**. Use the same label every time that person speaks.
- **`non_diegetic_music: N/A`** asks for no background music. Each chunk makes its own sound, so music would start again at every join. Voices and natural sounds carry across much better.

## 3. One line per chunk

Each `[ChunkN]` tag is the next five seconds of the story. Say where we are, who does what, and what they say:

```text
[Chunk1]
[Shot 1] A medium shot at a sunny forest car park beside an old blue station wagon. Ben (S1) heaves a huge backpack onto his shoulders, grins and says: <d>[English] I packed everything we could possibly need.</d> Maya and Leo stand beside him. Birdsong and a light breeze.
```

- **One short line per chunk**, about ten words at most. Sound is made chunk by chunk, so a line has to finish inside its chunk.
- Write the spoken words inside `<d>[English] ... </d>`, with the speaker's label just before it.
- Add a few words of sound for the place (birdsong, a crackling fire).
- Say the place again in each chunk ("At the car…", "On the jetty…"). Each chunk only sees the text at the top and its own section.

## 4. End every chunk with a cut

This is what keeps a long video looking fresh. After the line, cut to a new shot, so the chunk ends on a picture the model has just made from scratch:

- **Inside a scene**, cut to a close-up of whoever speaks next.
- **At the end of a scene**, cut to a wide shot of the next place.

```text
[Chunk2]
[Shot 1] A close-up of Maya. At the car, Maya (S2) holds up one small bag, raises an eyebrow and says: <d>[English] Everything? Ben, where is the tent?</d> Ben stops smiling. Birdsong and a light breeze. [Shot 2] At 00:03.500, the camera cuts to a close-up of Leo's face in the same place.
[Chunk3]
[Shot 1] A close-up of Leo. Ben stands frozen. Leo (S3) pushes up his glasses and says: <d>[English] Please tell me you're joking.</d> Birdsong and a light breeze. [Shot 2] At 00:03.500, the camera cuts to a wide shot of a forest clearing, where the three stand around a pile of branches and a blue tarp. Rustling leaves and creaking branches.
[Chunk4]
[Shot 1] A medium shot in the forest clearing. Leo (S3) ties the blue tarp between two trees and says: <d>[English] It's fine. I watched a video about this.</d> Ben and Maya watch.
```

- **Start the next chunk with the shot the last one cut to**: "A close-up of Leo." after a cut to Leo, "A medium shot in the forest clearing." after a cut to the clearing.
- Keep the line short enough to finish before the cut at 3.5 seconds.
- Describe a new place as a **wide shot** with the people in it.
- The last chunk of the video needs no cut.

![A prompt with the cast at the top and a section for each chunk](../images/video/long-prompt.png)

## 5. Set a seed and generate

Set a **Seed** so you can make exactly the same video again. Each chunk uses the next seed in turn: chunk 1 uses your seed, chunk 2 uses seed + 1, and so on.

Click **Generate**. Each chunk runs its own 20 steps, and the progress bar shows which chunk and step it is on.

![Generating chunk by chunk](../images/video/long-generating.png)

---

## Starter: two people, two places (15 seconds)

Three chunks: a line in the cafe, a reply and a cut to the park, then a line on the park bench. Make this first to check that cuts and voices work on your PC.

[![Starter: two people, two places](../images/video/long-starter.jpg)](https://youtu.be/jk7w--af3GA)

*Click the picture to watch the result.*

| Setting | Value |
|---|---|
| View | Video → Text → Video |
| Model | MiniMax H3 Video (Q8_0) |
| Device | NVIDIA RTX PRO 4500 (32 GB), Memory: Auto |
| Resolution | 864 x 480 |
| Seconds / Frames | 15.08 s / 362 frames |
| Frame Rate | 24 fps |
| Allow Chunking | On |
| Chunk Size | 5.17 s / 124 frames (3 chunks) |
| Seed | 1001 |
| Steps | 20 |
| Guidance | 1 |
| Sampler | Euler |
| Negative Prompt | (empty) |
| Generation time | 11 min 8 s |

Prompt:

```text
non_diegetic_music: N/A

overall_soundscape: Quiet natural ambience that fits each location, with clear close voices. No music.

integrated_multimodal_description: Live-action, cinematic, soft natural daylight. Two people appear throughout: a man in his forties with short grey hair and a navy jacket, who has a deep, warm voice (S1), and a woman in her thirties with long red hair and a mustard-yellow coat, who has a bright, clear voice (S2).
[Chunk1]
[Shot 1] A medium two-shot inside a sunlit cafe. The man (S1) and the woman (S2) sit facing each other at a small wooden table by the window, two coffee cups between them. The camera holds a static shot. The man leans forward and says: <d>[English] I found the old map in my grandfather's attic.</d> The woman raises her eyebrows.
[Chunk2]
[Shot 1] In the same cafe two-shot, the woman (S2) smiles, taps the table and says: <d>[English] Then let's go and find it.</d> [Shot 2] At 00:03.500, the camera cuts to a wide shot of a green city park in daylight, where the same man and woman walk side by side along a gravel path toward a wooden bench under a large oak tree.
[Chunk3]
[Shot 1] A medium two-shot in the green city park. The man (S1) and the woman (S2) sit side by side on the wooden bench under the large oak tree. The camera holds a static shot. The man unfolds a paper map, points at it and says: <d>[English] It should be right under this tree.</d> The woman laughs.
```

**What we saw**

- The cut to the park came 3.4 seconds into chunk 2, as asked, and chunk 3 opened on the bench with the same two people.
- All three lines were spoken word for word, the man's voice at the same pitch in chunks 1 and 3.
- No music.

---

## A. The camping trip (61 seconds)

Three friends arrive at a forest car park, discover nobody packed the tent, build a shelter, go fishing and end up around a campfire. Every chunk has one line and ends with a cut.

[![A. The camping trip](../images/video/long-example-a.jpg)](https://youtu.be/uV19b-MIP-s)

*Click the picture to watch the result.*

| Setting | Value |
|---|---|
| View | Video → Text → Video |
| Model | MiniMax H3 Video (Q8_0) |
| Device | NVIDIA RTX PRO 4500 (32 GB), Memory: Auto |
| Resolution | 864 x 480 |
| Seconds / Frames | 61.12 s / 1467 frames |
| Frame Rate | 24 fps |
| Allow Chunking | On |
| Chunk Size | 5.17 s / 124 frames (12 chunks) |
| Seed | 2101 |
| Steps | 20 |
| Guidance | 1 |
| Sampler | Euler |
| Negative Prompt | (empty) |
| Generation time | 44 min 35 s |

Prompt:

```text
non_diegetic_music: N/A

overall_soundscape: Natural ambience that fits each location, with clear close voices. No music.

integrated_multimodal_description: Live-action, cinematic, bright natural daylight. Three people appear throughout: Ben, a big man in his thirties with curly brown hair, a beard and a red flannel shirt, who has a deep, cheerful voice (S1); Maya, a woman in her thirties with black hair in a ponytail and a green rain jacket, who has a dry, confident voice (S2); and Leo, a slim man in his twenties with blond hair, glasses and a yellow hoodie, who has a light, nervous voice (S3).
[Chunk1]
[Shot 1] A medium shot at a sunny forest car park beside an old blue station wagon. Ben (S1) heaves a huge backpack onto his shoulders, grins and says: <d>[English] I packed everything we could possibly need.</d> Maya and Leo stand beside him. Birdsong and a light breeze. [Shot 2] At 00:03.500, the camera cuts to a close-up of Maya's face in the same place.
[Chunk2]
[Shot 1] A close-up of Maya. At the car, Maya (S2) holds up one small bag, raises an eyebrow and says: <d>[English] Everything? Ben, where is the tent?</d> Ben stops smiling. Birdsong and a light breeze. [Shot 2] At 00:03.500, the camera cuts to a close-up of Leo's face in the same place.
[Chunk3]
[Shot 1] A close-up of Leo. Ben stands frozen. Leo (S3) pushes up his glasses and says: <d>[English] Please tell me you're joking.</d> Birdsong and a light breeze. [Shot 2] At 00:03.500, the camera cuts to a wide shot of a forest clearing, where the three stand around a pile of branches and a blue tarp. Rustling leaves and creaking branches.
[Chunk4]
[Shot 1] A medium shot in the forest clearing. Leo (S3) ties the blue tarp between two trees and says: <d>[English] It's fine. I watched a video about this.</d> Ben and Maya watch. Rustling leaves and creaking branches. [Shot 2] At 00:03.500, the camera cuts to a close-up of Maya's face in the same place.
[Chunk5]
[Shot 1] A close-up of Maya. The blue tarp sags in the middle. Maya (S2) folds her arms and says: <d>[English] Was the video about building a hammock?</d> Leo looks at the tarp. Rustling leaves and creaking branches. [Shot 2] At 00:03.500, the camera cuts to a close-up of Ben's face in the same place.
[Chunk6]
[Shot 1] A close-up of Ben. Ben (S1) laughs, pats the sagging tarp and says: <d>[English] I love it. It has character.</d> Rustling leaves and creaking branches. [Shot 2] At 00:03.500, the camera cuts to a wide shot of a calm mountain lake with a wooden jetty, where the three sit side by side holding fishing rods. Water lapping against the jetty.
[Chunk7]
[Shot 1] A medium shot on the wooden jetty at the lake. Maya (S2) holds her fishing rod, looks at the others and says: <d>[English] Okay. Dinner depends on this. No pressure.</d> Ben and Leo nod. Water lapping against the jetty. [Shot 2] At 00:03.500, the camera cuts to a close-up of Leo's face in the same place.
[Chunk8]
[Shot 1] A close-up of Leo. On the jetty, Leo's fishing rod bends sharply. Leo (S3) jumps to his feet and says: <d>[English] I've got one! I've got one!</d> Water splashes. Water lapping against the jetty. [Shot 2] At 00:03.500, the camera cuts to a close-up of Ben's face in the same place.
[Chunk9]
[Shot 1] A close-up of Ben. Leo lifts an old boot out of the water on his line. Ben (S1) stares at it and says: <d>[English] That's the biggest boot I've ever seen.</d> Water lapping against the jetty. [Shot 2] At 00:03.500, the camera cuts to a wide shot of the forest clearing in warm afternoon light, where the three sit on logs around a small campfire. A crackling campfire.
[Chunk10]
[Shot 1] A medium shot at the campfire in the clearing. Ben (S1) pulls wrapped sandwiches out of his backpack, hands them round and says: <d>[English] Good thing I packed twelve sandwiches.</d> Maya and Leo take one each. A crackling campfire. [Shot 2] At 00:03.500, the camera cuts to a close-up of Maya's face in the same place.
[Chunk11]
[Shot 1] A close-up of Maya. At the campfire, Maya (S2) unwraps her sandwich, smiles and says: <d>[English] Fine. You're forgiven. Mostly.</d> Ben grins. A crackling campfire. [Shot 2] At 00:03.500, the camera cuts to a close-up of Leo's face in the same place.
[Chunk12]
[Shot 1] A close-up of Leo. Leo (S3) raises his sandwich like a toast and says: <d>[English] Best camping trip ever.</d> All three laugh as the camera pulls out slowly. A crackling campfire.
```

**What we saw**

- Every chunk opens on a new shot: the group, then a close-up of whoever speaks, then the next place. All four scene changes happened where the prompt put them.
- All twelve lines were spoken word for word (checked with speech to text). One line gained a short extra sound at the start.
- Ben, Maya and Leo are recognisable in every shot. Maya's jacket drifts from olive to a brighter green and then teal in the later close-ups.
- Colours stay natural for most of the film and get a little strong in the last campfire close-ups.
- No music. Sound levels change a little from chunk to chunk, because each chunk makes its own sound.
- Generating it a second time with the same settings gave the same film.

---

## B. Coming home (61 seconds)

Anna comes back to the family farmhouse. Her brother Tom lets her in, their mother Ruth is in the kitchen, they eat together, and they end the day on the porch. Same recipe as the camping trip: one line per chunk, a cut in every chunk.

[![B. Coming home](../images/video/long-example-b.jpg)](https://youtu.be/9-yEfeonQqM)

*Click the picture to watch the result.*

| Setting | Value |
|---|---|
| View | Video → Text → Video |
| Model | MiniMax H3 Video (Q8_0) |
| Device | NVIDIA RTX PRO 4500 (32 GB), Memory: Auto |
| Resolution | 864 x 480 |
| Seconds / Frames | 61.12 s / 1467 frames |
| Frame Rate | 24 fps |
| Allow Chunking | On |
| Chunk Size | 5.17 s / 124 frames (12 chunks) |
| Seed | 2202 |
| Steps | 20 |
| Guidance | 1 |
| Sampler | Euler |
| Negative Prompt | (empty) |
| Generation time | 44 min 24 s |

Prompt:

```text
non_diegetic_music: N/A

overall_soundscape: Natural ambience that fits each location, with clear close voices. No music.

integrated_multimodal_description: Live-action, cinematic, warm autumn afternoon light. Three people appear throughout: Anna, a woman in her early thirties with a short dark bob and a grey wool coat, who has a soft, low voice (S1); Tom, a tall man in his late thirties with sandy hair, stubble and a dark green sweater, who has a calm, steady voice (S2); and Ruth, a woman in her sixties with silver hair in a bun and a blue cardigan, who has a warm, gentle voice (S3).
[Chunk1]
[Shot 1] A medium shot at the front door of an old farmhouse. Anna (S1) stands on the step holding a suitcase. The door opens and Tom (S2) looks at her and says: <d>[English] You actually came.</d> Anna gives a small smile. Wind in dry leaves and a distant crow. [Shot 2] At 00:03.500, the camera cuts to a close-up of Anna's face in the same place.
[Chunk2]
[Shot 1] A close-up of Anna. At the farmhouse door, Anna (S1) looks down at her suitcase, then up at Tom and says: <d>[English] I almost turned around twice.</d> Tom nods slowly. Wind in dry leaves and a distant crow. [Shot 2] At 00:03.500, the camera cuts to a close-up of Tom's face in the same place.
[Chunk3]
[Shot 1] A close-up of Tom. Tom (S2) steps aside and holds the door open and says: <d>[English] She's been cooking since six this morning.</d> Wind in dry leaves and a distant crow. [Shot 2] At 00:03.500, the camera cuts to a wide shot of a warm farmhouse kitchen, where Ruth stands at the stove as Anna and Tom walk in. A pot simmering and a ticking clock.
[Chunk4]
[Shot 1] A medium shot in the farmhouse kitchen. Ruth (S3) turns from the stove, wipes her hands on a cloth and says: <d>[English] Anna. Let me look at you.</d> Anna stands by the table. A pot simmering and a ticking clock. [Shot 2] At 00:03.500, the camera cuts to a close-up of Anna's face in the same place.
[Chunk5]
[Shot 1] A close-up of Anna. In the kitchen, Anna (S1) steps closer to Ruth, her eyes wet and says: <d>[English] I'm sorry it took me so long, Mum.</d> Tom watches from the doorway. A pot simmering and a ticking clock. [Shot 2] At 00:03.500, the camera cuts to a close-up of Ruth's face in the same place.
[Chunk6]
[Shot 1] A close-up of Ruth. Ruth (S3) hugs Anna tightly and says: <d>[English] You're here now. That's all that matters.</d> A pot simmering and a ticking clock. [Shot 2] At 00:03.500, the camera cuts to a wide shot of a farmhouse dining room, where the three sit at a wooden table set with food beside a bright window. Cutlery clinking on plates.
[Chunk7]
[Shot 1] A medium shot at the dining table. Tom (S2) passes a bowl across the table, grins and says: <d>[English] Remember when you burned the whole pie?</d> Ruth smiles. Cutlery clinking on plates. [Shot 2] At 00:03.500, the camera cuts to a close-up of Anna's face in the same place.
[Chunk8]
[Shot 1] A close-up of Anna. At the dining table, Anna (S1) laughs and points her fork at Tom and says: <d>[English] It was one time, Tom. One time.</d> Tom laughs. Cutlery clinking on plates. [Shot 2] At 00:03.500, the camera cuts to a close-up of Ruth's face in the same place.
[Chunk9]
[Shot 1] A close-up of Ruth. Ruth (S3) smiles and shakes her head and says: <d>[English] Your father ate it anyway.</d> Cutlery clinking on plates. [Shot 2] At 00:03.500, the camera cuts to a wide shot of the farmhouse porch at golden hour, where the three sit on a wooden bench holding mugs, fields beyond. Crickets and a soft breeze.
[Chunk10]
[Shot 1] A medium shot on the farmhouse porch bench. Anna (S1) looks out over the fields and says: <d>[English] I forgot how quiet it is out here.</d> Ruth and Tom sit beside her. Crickets and a soft breeze. [Shot 2] At 00:03.500, the camera cuts to a close-up of Tom's face in the same place.
[Chunk11]
[Shot 1] A close-up of Tom. On the porch bench, Tom (S2) sips from his mug, looks at Anna and says: <d>[English] Stay a while. The quiet grows on you.</d> Anna smiles. Crickets and a soft breeze. [Shot 2] At 00:03.500, the camera cuts to a close-up of Ruth's face in the same place.
[Chunk12]
[Shot 1] A close-up of Ruth. Ruth (S3) lays her hand on Anna's hand and says: <d>[English] Welcome home, sweetheart.</d> The camera pulls back slowly. Crickets and a soft breeze.
```

**What we saw**

- Four places, each in its own light, with close-ups between the wider shots. The cuts all landed.
- Eleven of the twelve lines were spoken word for word. In "You're here now", the first word is slurred.
- The text at the top says three people appear throughout, so Ruth is already standing at the front door in the first shot, before the story reaches her. Say who is in each scene if that matters.
- Colours drift in Ruth's last close-up, which turns cool and purple before the final shot recovers.
- No music.

---

## C. Landing day (61 seconds)

A three-person crew reaches a new planet: the captain and pilot on the bridge, the engineer in the engine room, all three in the airlock, and then out onto purple grass under two suns.

[![C. Landing day](../images/video/long-example-c.jpg)](https://youtu.be/t-HKZuhKVWM)

*Click the picture to watch the result.*

| Setting | Value |
|---|---|
| View | Video → Text → Video |
| Model | MiniMax H3 Video (Q8_0) |
| Device | NVIDIA RTX PRO 4500 (32 GB), Memory: Auto |
| Resolution | 864 x 480 |
| Seconds / Frames | 61.12 s / 1467 frames |
| Frame Rate | 24 fps |
| Allow Chunking | On |
| Chunk Size | 5.17 s / 124 frames (12 chunks) |
| Seed | 2303 |
| Steps | 20 |
| Guidance | 1 |
| Sampler | Euler |
| Negative Prompt | (empty) |
| Generation time | 43 min 18 s |

Prompt:

```text
non_diegetic_music: N/A

overall_soundscape: Natural ambience that fits each location, with clear close voices. No music.

integrated_multimodal_description: Live-action, cinematic, science fiction film look. Three people appear throughout: Captain Reyes, a woman in her forties with short silver hair and a dark blue flight suit, who has a firm, low voice (S1); Jax, a stocky man in his thirties with a shaved head and orange coveralls, who has a rough, quick voice (S2); and Mira, a woman in her twenties with black braids and a white flight jacket, who has a bright, quick voice (S3).
[Chunk1]
[Shot 1] A medium shot on the bridge of a small starship, a blue-green planet filling the front window. Captain Reyes (S1) stands at a console, looks at the planet and says: <d>[English] There it is. Eleven years to get here.</d> Mira sits at the controls beside her. A low engine hum and soft console beeps. [Shot 2] At 00:03.500, the camera cuts to a close-up of Mira's face in the same place.
[Chunk2]
[Shot 1] A close-up of Mira. On the bridge, Mira (S3) turns in the pilot seat toward the captain and says: <d>[English] Orbit is stable, Captain. Ready when you are.</d> Reyes nods. A low engine hum and soft console beeps. [Shot 2] At 00:03.500, the camera cuts to a close-up of Captain Reyes's face in the same place.
[Chunk3]
[Shot 1] A close-up of Captain Reyes. Captain Reyes (S1) presses a button on the console and says: <d>[English] Jax, tell me the engines will hold.</d> A low engine hum and soft console beeps. [Shot 2] At 00:03.500, the camera cuts to a wide shot of a cramped starship engine room with a glowing blue reactor, where Jax works on a pipe with a wrench as steam drifts past. A deep reactor hum and hissing steam.
[Chunk4]
[Shot 1] A medium shot in the engine room. Jax (S2) wipes his forehead, speaks toward a wall speaker and says: <d>[English] They'll hold. Probably. Don't quote me.</d> The reactor glows behind him. A deep reactor hum and hissing steam. [Shot 2] At 00:03.500, the camera cuts to a close-up of Jax's face in the same place.
[Chunk5]
[Shot 1] A close-up of Jax. In the engine room, sparks fly from a panel. Jax (S2) slams the panel shut, grins and says: <d>[English] See? Good as new.</d> Steam clears. A deep reactor hum and hissing steam. [Shot 2] At 00:03.500, the camera cuts to a close-up of Jax's face in the same place.
[Chunk6]
[Shot 1] A close-up of Jax. Jax (S2) grabs a white helmet from a hook and says: <d>[English] I'm coming up. I'm not missing this.</d> A deep reactor hum and hissing steam. [Shot 2] At 00:03.500, the camera cuts to a wide shot of a starship airlock, where the three stand in white spacesuits holding their helmets, facing a large round door. Air hissing and suit fabric rustling.
[Chunk7]
[Shot 1] A medium shot in the airlock. Mira (S3) bounces on her toes, hugging her helmet and says: <d>[English] I've dreamed about this since I was six.</d> Jax and Reyes stand beside her. Air hissing and suit fabric rustling. [Shot 2] At 00:03.500, the camera cuts to a close-up of Captain Reyes's face in the same place.
[Chunk8]
[Shot 1] A close-up of Captain Reyes. In the airlock, Captain Reyes (S1) lifts her helmet and says: <d>[English] Helmets on. Stay close to me.</d> The others raise their helmets. Air hissing and suit fabric rustling. [Shot 2] At 00:03.500, the camera cuts to a close-up of Jax's face in the same place.
[Chunk9]
[Shot 1] A close-up of Jax. Jax (S2) gestures toward the round door and says: <d>[English] After you, Captain.</d> Air hissing and suit fabric rustling. [Shot 2] At 00:03.500, the camera cuts to a wide shot of an alien valley with purple grass under two suns, where the three in white spacesuits with clear visors walk down the ship's ramp. Wind over grass and slow breathing inside helmets.
[Chunk10]
[Shot 1] A medium shot in the alien valley. Captain Reyes (S1), her face visible through the clear visor, looks around and says: <d>[English] It's beautiful.</d> Mira and Jax stop beside her. Wind over grass and slow breathing inside helmets. [Shot 2] At 00:03.500, the camera cuts to a close-up of Mira's face in the same place.
[Chunk11]
[Shot 1] A close-up of Mira. In the alien valley, Mira (S3) kneels and touches the purple grass with her glove and says: <d>[English] The grass is purple. It's actually purple!</d> Jax laughs. Wind over grass and slow breathing inside helmets. [Shot 2] At 00:03.500, the camera cuts to a close-up of Jax's face in the same place.
[Chunk12]
[Shot 1] A close-up of Jax. Jax (S2), his face visible through the clear visor, looks up at the two suns and says: <d>[English] Eleven years. Worth every day.</d> The camera pulls back slowly. Wind over grass and slow breathing inside helmets.
```

**What we saw**

- The move from dark ship interiors to a bright alien valley worked, so a change of light between scenes is fine.
- All twelve lines were spoken. Two gained a small extra word at the start ("Yes, there it is", "There. See?").
- Jax's orange coveralls and Reyes's silver hair hold from the first shot to the last. The spacesuits vary from shot to shot, because the prompt only says "white spacesuits".
- Jax's voice changes pitch more than the others between his lines.
- No music.

---

## What we learned

We tested each idea on short three-chunk videos before making the full minute. These are the results, so you don't have to repeat them.

| What we tried | What happened |
|---|---|
| A cut written as `[Shot 2] At 00:03.500, the camera cuts to…` | Worked every time. The cut landed within a fifth of a second of the time we asked for. |
| "the shot transitions to" and "the shot cross-dissolves to" | Both worked. The dissolve took about half a second. |
| The chunk after a cut | Opened in the new shot each time, with the same people. |
| No cuts inside a scene (three chunks carrying on one shot) | The lines were fine, but colours grew stronger with each chunk. |
| A cut in every chunk, to the next speaker | Colours stayed clean, and the video plays like an edited film. This is the recipe on this page. |
| A change of light (a sunny cafe to a rainy street at night) | Worked. The night scene looked right. |
| Plain sentences instead of the MiniMax fields and speaker labels | The cuts still worked, but a line was spoken in the wrong voice and the next chunk carried on the wide shot. |
| The spoken lines | Checked with speech to text: 35 of the 36 lines in the three films were spoken word for word, each inside its own chunk, and one had a slurred first word. Now and then the model adds a small extra word or sound at the start of a line, such as "Hey", "Yes" or a laugh. |
| Voices | Each speaker keeps roughly the same pitch, but the voice is made again for every chunk, so it is similar from line to line rather than identical. |
| Clothes | The cast stayed recognisable throughout, but colours drift a little in close-ups (a green jacket came out teal near the end). Strong, simple colours hold best. |
| Music | None appeared in any test with `non_diegetic_music: N/A`. |

## Tips

- **Test with three chunks first.** A 15 second version of your first scene and its transition shows in about 11 minutes whether the cast looks right and the cut works.
- **Keep the cast text identical.** Leave it at the top and don't describe the people differently inside a chunk.
- **A fresh shot resets the picture.** When a chunk carries straight on from the last one for too long, colours build up. A cut to a new place or a new angle starts clean.
- **Similar light is easiest.** Amuse matches each chunk's colours to the first chunk to keep a video even. A change from day to night still works (see what we learned), but scenes in similar light need no care at all.
- **If one line or one cut misses**, change the wording of that chunk only and generate again with the same seed. The chunks before it come out the same.
- **Other models:** LTX-2.5 can chunk too (see [Long videos with chunking](chunking.md)), but in our tests its sound was less dependable, so for dialogue we recommend MiniMax H3.
- **Don't use Prompt Studio's shot timings for the whole video.** Prompt Studio writes `[Shot 2] At 00:03.500…` timings for one continuous video, but here each chunk starts its own clock.

## Troubleshooting

| Problem | Try this |
|---|---|
| **Seconds** won't go past about 40 | Switch on **Allow Chunking** first. After switching model, switch it on again and re-enter the length. |
| The cut doesn't happen | Check the cut is written as `[Shot 2] At 00:03.500, the camera cuts to…` inside that chunk, and that the chunk starts with `[Shot 1]`. |
| A line is cut off at a join | Shorten it. In a transition chunk the line has to fit in the first three seconds. |
| A voice changes from chunk to chunk | Make the voice descriptions at the top more different from each other (deep and slow, bright and quick), and keep the speaker labels consistent. |
| The wrong person speaks | Name the speaker at the start of the sentence, with their label, and say what they are doing as they speak. |
| Colours get harsher through a scene | Add a cut: a new angle or the next scene. See the tips above. |
| Music appears | Check `non_diegetic_music: N/A` is in the text at the top. |
| You want to restore a long video's settings from History | After the settings are restored, switch on **Allow Chunking** and re-enter **Seconds**. |

**Related:** [Long videos with chunking](chunking.md) · [Text to Video](text-to-video.md)
