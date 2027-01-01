# Tunisian Café Card Games — 3D Mobile Suite (Unity 6 / Android)

Two standalone 3D Tunisian multiplayer card games engineered in **Unity 6 (URP, C#)** for Android (**ARM64 IL2CPP**, **API 36**, **16 KB page-size compatible**), sharing a modular multiplayer, audio, and localization foundation.

> **Repository Note:** Full Unity project repositories are kept private for Google Play release protection. This public showcase documents the architecture, visuals, and selected standalone C# engine samples (`code-samples/`).

---

## Games Included

### 1. Rami Bel Tounsi (3D Tunisian Rami)
* **Gameplay & Rule Engine:** Full 106-card Tunisian Rami supporting configurable opening thresholds (`51 / 61 / 71`), live mid-round penalties (`PLACE +50`, Hobout cancel `+50`), Joker swaps, Frich (`CHEDDO`) voting, and exact 2-card post-draw `Tafdhil`.
* **Multiplayer & Resilience:** Offline (2P–4P), LAN, and Online multiplayer powered by **Netcode for GameObjects (NGO 2.x)** and **Unity Gaming Services (Authentication, Lobby, Relay)** with instant mid-turn Bot Takeover on disconnect.
* **Audio & Presentation:** Retro CRT / selective bloom URP rendering, procedural SFX, synthesized seamless café ambience, physical 3D score sheet, and full 3-language localization (**Arabic RTL**, **French**, **English**).

### 2. Chkobba Bel Tounsi (3D Tunisian Chkobba)
* **Gameplay & Rule Engine:** Deterministic 40-card Tunisian Chkobba engine (`Mjira = 8`, `Kawwal = 9`, `Rai = 10`) supporting 1v1 and 2v2 teams, opening cut ritual (`El Qassa`), exact-match capture priority, subset-sum captures, `Bermila` tiebreakers, `Baji` ties, and All-10-Dinari instant win.
* **Touch-First UX:** Overhead zoom-table POV with zero-button direct tap controls (tap hand card, then tap table cards to capture or empty felt to throw), a two-column numeric score sheet, and a cached 40-card ASTC texture atlas.
* **Bot AI & Testing:** Heuristic Bot AI paired with automated Unity Edit Mode / Play Mode regression tests covering capture priority, edge-case scoring, and network state synchronization.

---

## Screenshots

### Rami Bel Tounsi

| Gameplay 1 | Gameplay 2 |
|---|---|
| ![Rami Bel Tounsi gameplay screenshot 1](media/rami/rami-gameplay-01.webp) | ![Rami Bel Tounsi gameplay screenshot 2](media/rami/rami-gameplay-02.webp) |

| Gameplay 3 | Gameplay 4 |
|---|---|
| ![Rami Bel Tounsi gameplay screenshot 3](media/rami/rami-gameplay-03.webp) | ![Rami Bel Tounsi gameplay screenshot 4](media/rami/rami-gameplay-04.webp) |

### Chkobba Bel Tounsi

| Match — initial state | Match — later turn |
|---|---|
| ![Chkobba match table](media/chkoba/chkoba-table-capture.webp) | ![Chkobba match table, later turn](media/chkoba/chkoba-table-capture-followup.webp) |

| Pause menu | Title screen |
|---|---|
| ![Chkobba pause menu](media/chkoba/chkoba-pause-menu.webp) | ![Chkobba title screen](media/chkoba/chkoba-title-screen.webp) |

---

## Tech Stack & Architecture

* **Engine & Rendering:** Unity 6, Universal Render Pipeline (URP), C#, custom CRT/bloom post-processing, Android ASTC texture compression
* **Multiplayer:** Netcode for GameObjects (NGO 2.x), Unity Gaming Services (Authentication, Lobby, Relay), Server-Authoritative Match State, Automatic Bot Takeover
* **Audio:** Synthesized procedural SFX and equal-power crossfaded procedural ambient soundscapes
* **Quality & Release:** Automated Unity Test Framework regression suites, Arabic RTL shaping, Android ARM64 IL2CPP (API 36)

---

## Selected Code Samples

```text
code-samples/
├── ChkobbaCard.cs          # 40-card deck and card value/suit model
├── ChkobbaMatchEngine.cs   # Match lifecycle, capture priority and scoring
└── ChkobbaBotAI.cs         # Heuristic capture and defensive throw selection
```

---

## Links
* **Google Play:** *(Coming Soon — currently in Closed Testing)*
* **LinkedIn:** [Yassine Fessili](https://www.linkedin.com/in/yassine-fessili-264718439/)
