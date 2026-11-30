# ScoreTime — Code Showcase

**ScoreTime** is a portrait, one-thumb arcade football game for mobile, built solo in **Unity (URP) and C#**. Swipe to shoot at a moving goal before the clock runs out; every goal adds time, builds a combo and pushes the difficulty up.

This repository is a **curated selection** of the game's gameplay, audio, theming and shader code. The full project (art, audio, scenes, online services and monetization) is kept private; these files are copied from it unchanged apart from translating comments to English.

- **Status:** in store review for Google Play and the App Store, published by Tester Games
- **Platforms:** Android, iOS
- **Design and development:** Emre Tomba ([portfolio](https://emretomba.github.io), [itch.io](https://emretomba.itch.io), [LinkedIn](https://www.linkedin.com/in/emre-tomba-452b78230))

<!-- Add a short gameplay GIF here: ![Gameplay](media/gameplay.gif) -->

---

## Highlights

### Shooting that feels the same on every device — [`BallController.cs`](Scripts/Gameplay/BallController.cs)
- Swipe input is sampled with timestamps; the end point is the **average of the last samples inside a short time window**, which filters out the jitter of a finger lifting off the glass.
- Shot **power comes from swipe speed** and **loft from swipe length**, both normalized to the camera's pixel rect, so the same gesture gives the same shot on any resolution or aspect ratio.
- Horizontal aim is damped and clamped to a maximum angle, so shots stay controllable.
- **Curve shots via the Magnus effect**: a deliberate sideways swipe (past a dead zone) adds side spin, and `FixedUpdate` applies `cross(angularVelocity, velocity)` as a clamped force. Extra fall gravity gives the ball an arcade-style arc.
- Touches that start on UI or on letterbox bars are ignored.

### Difficulty that ramps but stays fair — [`GoalSpawner.cs`](Scripts/Gameplay/GoalSpawner.cs)
- Difficulty follows a designer-editable **`AnimationCurve`** (steep early, flat late) over a fixed number of goals.
- Distance, sway speed and sway width all scale with difficulty, and sway width is **clamped to a perspective-aware screen bound** so a goal never moves off screen.
- Every Nth goal is a **"breather"**: static and close, to give the player a moment of relief.
- The goal object is **reused, not re-instantiated**, and extra-life pickups are repositioned along the new goal's path through an injected callback.

### Game feel — [`GameFeel.cs`](Scripts/Gameplay/GameFeel.cs)
- **Hit-stop** (brief time-scale dip) and **damped camera shake** on goals, both scaling with the combo.
- Shake runs on unscaled time so it keeps playing during hit-stop, and hit-stop never resumes a game that ended while it was active.

### Audio without voice stealing — [`AudioManager.cs`](Scripts/Audio/AudioManager.cs)
- A **round-robin pool of AudioSources** for SFX, so overlapping sounds don't cut each other off or fight over pitch.
- Dedicated sources for crowd cheer, music and critical-time ticking; the cheer is cut on a miss so it never clashes with the boo.
- Kick pitch and volume follow shot power; goal and combo sounds **climb in pitch with the combo**.
- **Music crossfades** run on unscaled time, so they work while the game is paused.

### Data-driven stadium themes — [`StadiumTheme.cs`](Scripts/Themes/StadiumTheme.cs) · [`VisualManager.cs`](Scripts/Themes/VisualManager.cs)
- Each stadium (field, crowd frames, ad boards, goal materials, letterbox) is a **ScriptableObject**, so new themes are added in the editor without code changes.
- Themes switch with **non-repeating random selection** behind a white flash; the swap happens at the flash's peak so the change is invisible.
- Crowd reactions (idle, cheer, boo) animate frames and drive shader intensity on the crowd and ad boards.
- Per-theme material instances are **destroyed on swap** to avoid leaks.

### Online leaderboard with friends (not included)
The leaderboard code is kept private so the score submission flow isn't published. In short:
- Built on **Unity Gaming Services**: anonymous authentication, Leaderboards and Friends.
- Global top scores, the player's own rank with neighbours, and a **friends leaderboard** whose ranks are recomputed locally from global results.
- Async/await throughout, safe re-initialization, and a timeout so the UI never hangs on a slow network.

I'm happy to walk through it in an interview.

---

## Shaders

| Shader | What it does |
| --- | --- |
| [`TimeBar.shader`](Shaders/TimeBar.shader) | UI time bar drawn with an **SDF rounded box**: capsule shape, pixel-accurate outline and fill edge, and **procedural diagonal stripes** scrolling over the fill. Fill color comes from the Image vertex color, so urgency tiers are driven from code without extra materials. |
| [`PanelBackground.shader`](Shaders/PanelBackground.shader) | UI panel with SDF rounded corners and outline, vertical gradient, a glass-like top sheen and **slowly drifting procedural value noise**, all resolution-independent. |
| [`GoalNet.shader`](Shaders/GoalNet.shader) | **URP** goal net: a procedural grid in **scale-aware object space** (cells stay square and don't slide as the goal moves), constant on-screen line width via `fwidth`, and a **ripple of light** that spreads from the exact point the ball hit the net. |

## Tech

Unity 6 · URP · C# · HLSL · Unity Gaming Services (Authentication, Leaderboards, Friends) · ScriptableObjects · Coroutines · async/await · Android · iOS · WebGL

## License

All rights reserved. This code is shared for portfolio review only; it may not be copied, modified or reused without written permission.
