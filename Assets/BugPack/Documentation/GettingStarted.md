# Bug Pack Lite — Getting Started

Low-poly, rigged and animated bugs for Unity. This guide covers everything you need to start
using them.

## What's included (4 bugs, 41 clips)

- **Ant** — 9 clips: `Idle`, `Walk`, `Run`, `TurnL`, `TurnR`, `Bite`, `Hit`, `Death`, `Eat`
- **Bee** — 13 clips, on the ground and in the air: `IdleGround`, `Walk`, `TurnL`, `TurnR`,
  `AttackGround`, `TakeOff`, `Hover`, `FlyForward`, `AttackAir`, `Hit`, `Land`,
  `DeathGround`, `DeathAir`
- **Spider** — 8 clips: `Idle`, `Walk`, `Run`, `Bite`, `ThreatRear`, `Hit`, `Death`, and its
  own `WebDrop`
- **Caterpillar** — 11 clips: `Idle`, `Crawl`, `TurnL`, `TurnR`, `RearUp`, `RearDown`,
  `Bite`, `Hit`, `Death`, `CurlUp`, `Uncurl`

This is the Lite edition of Bug Pack, which has 16 bugs on 8 body plans.

## Render pipeline

Bug Pack is **URP only**. All prefabs live in `Prefabs/URP/` and their materials use
Universal Render Pipeline shaders. Make sure your project is set to URP (Project Settings →
Graphics / Quality) — under the Built-in or HD pipelines the materials render magenta.

## Using the bugs

Drag any prefab from `Prefabs/URP/` into your scene. Each bug is one skinned mesh with its
pivot on the ground under its body, facing +Z, so it drops onto a floor at Y 0 with no manual
offset.

### Scale

Bugs are **true to life at 1 unit = 1 m**: the Ant is about 5 mm long, the Caterpillar
about 40 mm. They sit at the right size beside human-scale characters, but at that size:

- Set your camera's **near clip plane to about 0.001** (1 mm) to frame one up close, or it
  gets clipped away.
- For giant bugs, scale the prefab up **uniformly** (the same value on X, Y and Z). The
  clips scale with it.

No colliders or LODs are included: physics at millimetre scale is game-specific, so add
colliders sized for your game.

### Animating

Every prefab already has an `Animator` with its controller and avatar assigned, so it plays
its first clip (`Idle`, or `IdleGround` for the Bee) as soon as you press Play.

| Bug | Controller | Clips |
|---|---|---|
| Ant | `Animations/Hexapod.controller` | `Animations/Hexapod/` |
| Bee | `Animations/Flyer.controller` | `Animations/Flyer/` |
| Spider | `Animations/Spider.controller` | `Animations/Arachnid/`, plus `Animations/Spider/WebDrop` |
| Caterpillar | `Animations/Crawler.controller` | `Animations/Crawler/` |

Each controller has **one state per clip, named after the clip, and no parameters**: it holds
no game logic, so your code picks the clip. Switch clips by name:

```csharp
Animator animator = GetComponent<Animator>();
animator.Play("Walk");                 // cut straight to Walk
animator.CrossFadeInFixedTime("Run", 0.15f); // or blend into Run over 0.15 s
```

How a clip ends:

- **Loops** play until you switch: `Idle`, `IdleGround`, `Walk`, `Run`, `Crawl`, `Hover`,
  `FlyForward`.
- **Hand back** on their own when they end: `TurnL`, `TurnR`, `Bite`, `Hit`, `Eat`,
  `ThreatRear`, `RearDown` and `Uncurl` go back to `Idle`; the Bee's `TurnL`, `TurnR`,
  `AttackGround` and `Land` go back to `IdleGround`, and its `TakeOff`, `AttackAir` and
  `Hit` go back to `Hover`.
- **Hold their last frame** until you play another clip: `Death`, `DeathGround`, `DeathAir`,
  `RearUp`, `CurlUp` and `WebDrop`. How long a bug stays curled up or dead is your game's
  call.

Clips play **in place, with root motion off**: your code moves and turns the bug, and the clip
only animates it. Match your movement speed to the gait by eye.

### Recolouring

Materials come from one shared palette (`Materials/URP/Mat_<Swatch>`). Most are flat
colours; the Caterpillar's bands come from a small painted texture under `Textures/`. Every
bug's mesh has one material slot per swatch, so you can retint a single bug by assigning a
duplicated material to its slot, or retint every bug using a swatch by changing the shared
`Mat_<Swatch>` itself.

## Sample scene

`Samples/URP/URPScene.unity` — the 4 bugs at true size on a tabletop, lit for URP. Press
**Play** and each plays its idle clip.

The scene's `Hero Camera` shows the settings a camera needs at this scale: a near clip plane
of 0.001 and a far clip plane of about 0.3 m. URP caps the shadow distance at the far
plane, so a short one keeps millimetre shadows sharp under your own pipeline asset. Copy
those values to your own camera, or raise **Shadow Distance** no higher than you need in
your URP asset.

## Troubleshooting

**Materials render magenta / pink** — the project isn't on the Universal Render Pipeline, or
no URP asset is assigned in Project Settings → Graphics. This pack ships URP materials only.

**A bug is invisible or cut in half up close** — the camera's near clip plane is too far
for a bug a few millimetres long. Lower it to about 0.001.

**Shadows are blocky or missing** — the shadow map is spread over your URP asset's whole
Shadow Distance (50 m by default), far too coarse for a bug. Lower the camera's far clip
plane, or the asset's Shadow Distance, as the sample scene does.

**A bug slides or drifts away while animating** — `Apply Root Motion` was turned on in its
`Animator`. Turn it off; the clips are made to play in place.

**A bug freezes on a pose** — the clip holds its last frame by design (`Death`, `CurlUp`,
`RearUp`, …). Play the clip that follows it, such as `Uncurl` or `RearDown`, or `Idle`.

**A clip doesn't fit a bug of another kind** — clips are shared within a body plan only.
A Hexapod clip such as the Ant's `Walk` won't drive the Spider's eight legs; use each bug's
own controller.
