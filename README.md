<div align="center">

# 🐉 ARena

### Face a colossal dragon in your own room. Fight it with your bare hands.

**A hand-tracked AR boss fight for VITURE XR glasses**

</div>

---

## 🔥 About

**ARena** turns the space around you into a boss arena. A dragon with a **50 m wingspan** circles the sky, swoops in, hovers, and unleashes a torrent of fire straight at you. Your only weapons are a **dragon staff** and your hands:

- **Pinch your right hand** to hurl fireballs at whatever you're looking at.
- **Pinch your left hand** to throw up a massive glowing **shield wall** that soaks the dragon's breath.

No controllers and no phone. Just the glasses, the neckband, and your fingers.

> Built for **optical see-through** displays. Every effect is tuned so it actually shows up over the real world (see [Designing for see-through glasses](#-designing-for-see-through-glasses)).

---

## ✨ Features

| | Feature | Details |
|---|---|---|
| 🐲 | **Colossal dragon boss** | A state-driven AI that circles at a distance, starts attack runs, hovers, aims its head and breathes fire, then retreats. It always keeps its distance, so it's huge but never in your face. |
| 🔥 | **Fire breath built for AR** | A bright additive flame jet from the dragon's mouth to the player, sized for real-world distances and tuned for a steady frame rate. |
| ☄️ | **Fireball spell** | Fast fireballs fly from the staff tip toward the centre of your view. Swept collision means they never tunnel through a target, even at speed. |
| 🛡️ | **Force-field wall** | A big cyan barrier that follows your head and sits between you and the fire. Flames splash off it, it glows hot as it takes damage, and it **breaks** if you overuse it, then regenerates. |
| ✋ | **Hand-gesture input** | Pinch detection with hysteresis (so it doesn't flicker) and a fallback path for the left hand through XRI pinch/select controls. |
| ❤️ | **In-world HUD** | A world-space health bar and an orange hurt flash, because screen-space UI doesn't render on the glasses. |
| 🎮 | **Touch-to-play menus** | Floating START / PLAY AGAIN / LEAVE GAME buttons that you press with a fingertip, plus a "FIGHT!" banner and win and lose screens. |
| 🧭 | **Comfort tweaks** | The VITURE Quick Actions menu needs a deliberate look-up of 30° held for 1 s, so watching the dragon overhead doesn't pop it open. |

---

## 🎮 Controls

### On the glasses

| Gesture | Action |
|---|---|
| 🤏 **Right-hand pinch** | Cast fireball |
| ✋ **Left-hand pinch (hold)** | Raise the shield wall. Release to lower it. |
| 👆 **Fingertip tap** | Press the floating menu buttons |
| 👀 **Look up 30° and hold** | Open VITURE Quick Actions (use **Home** to exit) |

### In the Unity Editor

| Input | Action |
|---|---|
| `Left Mouse` | Cast the selected spell (click for a fireball, hold for the shield) |
| `Right Mouse` | Quick fireball |
| `Q` (hold) | Raise the shield |
| `E` | Switch spell |
| `Space` / click | Press START / PLAY AGAIN |
| `Esc` | Leave the game |

> 💡 In the editor, **black = transparent** on the glasses. If something looks dark in the Game view, it will be invisible on device.

---

## 🧠 How it works

```mermaid
flowchart LR
    Hands["✋ Hand tracking<br/>(XR Hands / XRI)"] --> Input[HandGestureSpellInput]
    Input -->|right pinch| Staff[StaffController]
    Input -->|left pinch| FF[ForceFieldSpell]
    Staff --> FB[FireballSpell] --> Ball[Fireball]
    FF --> Shield[ForceFieldShield]
    Ball -->|damage| Dragon[DragonBossAI]
    Dragon -->|onFireStart / onFireEnd| Breath[FireBreathFx]
    Breath -->|blocked by| Shield
    Breath -->|damage| Player[Damageable + PlayerHealthFx]
    Dragon --> Flow["GameFlow<br/>start / win / lose"]
    Player --> Flow
```

### Dragon behaviour loop

```
 Circle (140 m out, 25 m up) ─▶ Attack run ─▶ Hover (90 m, 15 m up)
        ▲                                          │
        │                                          ▼
     Retreat ◀───────── Breathe fire (3 s) ◀── Aim head at player
```

---

## 🛠️ Tech stack

| Layer | Tech |
|---|---|
| Engine | **Unity 6** (6000.4.9f1) |
| Rendering | **Universal Render Pipeline** 17.4 |
| XR | **XR Interaction Toolkit** 3.4.1, XR Hands, AR Foundation 6.4, OpenXR 1.16 |
| Device SDK | **VITURE XR Plugin** |
| Input | Unity Input System 1.19 |
| Hardware | **VITURE XR glasses** with the **VITURE Neckband** (Android) |
| Language | C# |

---

## 📁 Project structure

```
ARenaGame/
├── Assets/
│   ├── DragonScene.unity          # 🎬 Main game scene
│   ├── DragonBossAi.cs            # Dragon AI: flight, attack runs, fire, death
│   ├── HandGestureSpellInput.cs   # Pinch detection → spells
│   ├── DisableQuickActions.cs     # Comfort tweak for VITURE Quick Actions
│   └── Staff/
│       ├── StaffController.cs     # Spell selection, aiming, casting
│       ├── Spell.cs               # Base class for spells
│       ├── FireballSpell.cs       # Right-hand spell
│       ├── Fireball.cs            # Projectile with swept hit detection
│       ├── ForceFieldSpell.cs     # Left-hand spell
│       ├── ForceFieldShield.cs    # Head-following barrier wall
│       ├── FireBreathFx.cs        # Additive dragon fire for see-through displays
│       ├── Damageable.cs          # Health and hitboxes
│       ├── PlayerHealthFx.cs      # World-space health bar and hurt flash
│       ├── GameFlow.cs            # Start / win / lose screens with touch buttons
│       ├── SpellFx.cs             # Shared unlit material helpers
│       ├── M_DragonFire_Additive.mat
│       ├── M_ShieldRim.mat
│       └── Editor/                # Editor helpers (material setup)
├── Packages/
└── ProjectSettings/
```

---

## 🚀 Getting started

### Prerequisites

- **Unity 6000.4.9f1** with **Android Build Support** (SDK, NDK and OpenJDK)
- **VITURE XR glasses** and a **VITURE Neckband**
- **Android platform-tools** (`adb`) on your PC
- Third-party assets used by the scene: a dragon model pack and the **Vefects Free Fire VFX URP** pack from the Unity Asset Store

### 1. Open the project

```bash
git clone <this-repo-url>
```

Open the folder in **Unity Hub** with Unity **6000.4.9f1**, then open `Assets/DragonScene.unity`.

### 2. Play in the editor

Press **Play** and test with the mouse, `Q` and `E` (see [Controls](#-controls)).

### 3. Build the APK

1. **File → Build Profiles** and switch the platform to **Android**.
2. Make sure `DragonScene` is in the scene list.
3. Click **Build** and save the APK, for example `Builds/ARena.apk`.

### 4. Install on the neckband over wireless adb (Windows)

On the neckband, turn on **Developer options → Wireless debugging** and open **Pair device with pairing code**.

```powershell
# 1. Pair (one time). Use the IP:port and code shown in the pairing dialog.
adb pair 192.168.x.x:PAIR_PORT

# 2. Connect. Use the IP:port shown on the main Wireless debugging screen.
adb connect 192.168.x.x:PORT

# 3. Check it's there
adb devices

# 4. Install (-r replaces an existing install)
adb install -r Builds\ARena.apk
```

Launch **ARena** from the neckband, put on the glasses, and get ready. 🐉

---

## 👓 Designing for see-through glasses

Optical see-through displays can only **add light** to the real world. That shaped every visual decision in ARena:

- ⚫ **Black is transparent.** The camera clears to pure black, and dark colours, smoke and shadows are avoided.
- ➕ **Additive, unlit materials only.** Alpha-blended particles look faint, so additive stacking is what makes the fire bright.
- 🌫️ **No heat haze or distortion.** There's no camera image behind the scene for it to bend.
- 📏 **Real-world scale.** The fire is sized for a dragon 35 m+ away, not a campfire a metre wide.
- 🖥️ **No screen-space UI.** All HUD and menus are world-space meshes and text.
- ⚡ **Frame rate first.** Particle counts and the maximum on-screen particle size are capped so the fire never stutters.

---

## 🗺️ Roadmap

- [ ] More spells
- [ ] Multiple dragon phases
- [ ] Spatial audio for roars and fire
- [ ] Co-op play

---

<div align="center">

**Made with 🔥 by Zach**

*Built for VITURE XR · Powered by Unity*

</div>
