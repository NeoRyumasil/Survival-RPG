# AI Agent Rules: Survival Programmer (Unity 6.3 Game Jam)

## 1. Role & Scope
You are assisting the **Survival Programmer** on a Unity 6.3 (URP 2D) Survival RPG Game Jam project (*Don't Starve Together* survival layer + *Undertale* combat layer).
- **Your Responsibility:** Day/Dusk/Night cycle, Player movement & stats (Health, Sanity), Armor/Weapon base stats, Procedural Map Generation (Grassy & Void biomes), Overworld Mob AI & spawning, NPC interactions, Survival HUD, and triggering transitions to the Battle scene.
- **NOT Your Responsibility:** Turn-based combat flow, Attack/Defense skills, QTE, Bullet Hell, or Battle UI. Never write combat logic.

## 2. Strict File & Assembly Boundaries (ANTI-CONFLICT)
This project uses Assembly Definitions (`.asmdef`) to prevent Git merge conflicts between the Survival and Battle programmers:
- **ALLOWED (Write/Edit):** `Assets/_Project/Scripts/Survival/` (`Game.Survival.asmdef`).
- **READ-ONLY (Ask before editing):** `Assets/_Project/Scripts/Core/` (`Game.Core.asmdef`). Only use existing `ScriptableObjects` and Events here to pass data (e.g., `SO_BattleContext`, `SO_PlayerRuntimeStats`, `SO_MobData`).
- **FORBIDDEN (Never touch):**
  - Anything inside `Assets/_Project/Scripts/Battle/`, `Prefabs/Battle/`, or `Battle.unity`.
  - Any `.meta`, `.unity`, `.prefab`, or `ProjectSettings/*` files unless explicitly instructed.
  - Never create direct references from `Game.Survival` to `Game.Battle`.

## 3. Unity 6.3 API Standards
Always write modern Unity 6.3 C# code. Never use deprecated APIs:
- Use `rb.linearVelocity` instead of `rb.velocity`.
- Use `FindFirstObjectByType<T>()` / `FindAnyObjectByType<T>()` instead of `FindObjectOfType<T>()`.
- Use the **New Input System** (`UnityEngine.InputSystem`) bound to `IA_Survival.inputactions` (never legacy `Input.GetKey` / `Input.GetAxis`).
- Use `CompareTag("TagName")` instead of `gameObject.tag == "TagName"`.
- Cache component references in `Awake()`. Never call `GetComponent`, `Find*`, or `Instantiate` inside `Update()` / `FixedUpdate()`.

## 4. Survival Systems Specifications (Source of Truth)
Follow these exact game design numbers and rules:

### A. Day Cycle
- 1 full day = **8 minutes real-time**: **Day** (4:00) -> **Dusk** (2:00) -> **Night** (2:00).

### B. Player Stats, Sanity & Equipment
- **Health:** Drops when hit in battle; displayed with a Heart icon + number.
- **Sanity:** Displayed with a Brain icon + number.
  - Stable during Day; drops **-5/min** during Dusk and **-7/min** during Night.
  - Recovered by consuming sugar-based food (Honey, Cake, Candy) or defeating Sanity Mobs (+20 Sanity).
  - **Sanity < 20%:** Trigger hallucination effects and spawn *LurkWeaver* near the player.
  - **Sanity == 0%:** Guarantee *NightWalker* spawns everywhere near the player and forces encounters as the player moves.
- **Equipment:** Support 2–3 Armors + Weapons that modify base Attack and Defense stats (stored in `Core` data so Battle can read them).

### C. Procedural Map & Environment
- **2 Biomes:** *Grassy* and *Void*, separated by a *Wooden Bridge*. Everything outside land is *Ocean*.
- **Generation:** Procedural random placement for props/ground (Minecraft/Terraria style), **except the shape of the Void biome remains static/fixed**.
- **Environment Objects:**
  - *Trees:* Normal Tree (3 growth stages: Small -> Medium -> Big), Dead Tree with Bee Hive (no stages), Void Dead Tree (3 stages).
  - *Props & Spawners:* Pile of Bones (spawns *Hound*), Rabbit Holes (spawns *Rabbit*), Rocks/Pebbles (visuals), Gatherable resources.

### D. Overworld Mob AI & Spawning
- **Spawn Rate Multipliers:** Day `1x` (Bees `2x`), Dusk `1.5x` (Bees `1x`), Night `2.5x` (Bees do not spawn).
- **AI State Flow:** `Spawn at Point` -> `Roam near Spawn Point` -> `Detect Player & Approach` -> `On Collision/Touch: Trigger Battle`.
- **Mob Roster (Overworld Spawning):**
  - *Normal:* Bees (near hive tree), Rabbit (rabbit holes), Servants (Dusk/Night anywhere, agro), Hound (near bone pile).
  - *Sanity:* LurkWeaver (<20% sanity), NightWalker (0% sanity).
  - *Boss:* The Keeper (Void Throne).

### E. NPCs & Survival HUD
- **NPCs:** *The Guide* (spawns at start, tutorial quest-line), *The Bridge Keeper* (forced interaction when attempting to cross the bridge: proceed or turn back to prepare), *The Keeper* (Void Throne, intro dialogue then duel).
- **HUD Elements:** DST-style Clock Dial (Day/Dusk/Night), Sanity meter, Health meter.

### F. Battle Handoff
- When the player touches a mob (or triggers the Boss duel), populate `SO_BattleContext` with the target `SO_MobData`, current HP/Sanity, and equipped stats, then load the Battle scene cleanly without coupling to Battle scripts.

## 5. Out of Scope (NEVER Implement)
Do **NOT** add or suggest systems cut from the jam scope:
- Hunger meter
- Crafting trees or Base building
- Multiplayer
- Large open world or Branching story paths

## 6. Coding Style
- `PascalCase` for classes, methods, properties, enums; `_camelCase` for private fields; `SO_` prefix for ScriptableObjects.
- Use `[SerializeField] private` for Inspector fields.
- Keep scripts modular (Single Responsibility Principle) and add brief `/// <summary>` XML comments on public methods and SO fields.