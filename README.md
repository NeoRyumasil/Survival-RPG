# Game Jam Project

A **Survival RPG** where combat is a timing challenge and every night is a threat. Menggabungkan eksplorasi dan manajemen *sanity* ala *Don't Starve Together* dengan sistem *turn-based bullet hell* dan cerita berkesan ala *Undertale*.

---

## 🛠 Tech Stack & Requirements
- **Engine:** Unity 6.3
- **Render Pipeline:** URP 2D
- **Version Control:** Git (GitHub / GitLab)
- **Target Platform:** PC (Windows)

---

## 👥 Team & Ownership
Untuk menghindari *merge conflict*, setiap anggota memiliki area kerja utama:

| Role | Tanggung Jawab Utama | Folder Utama |
| :--- | :--- | :--- |
| **Programmer: Battle** | Turn flow, Attack/Defense Skills, QTE, Bullet Hell | `Scripts/Battle`, `Prefabs/Battle`, `Battle/TestScene.unity` |
| **Programmer: Survival** | Day cycle, Player stats, Armor/Weapon, Procedural Map, Mob AI, UI | `Scripts/Survival`, `Prefabs/Survival`, `Survival/TestScene.unity` |
| **Design & Story** | Skill set, balancing, story/dialogue, enemy patterns | `Scripts/Data/` |
| **Artist** | Characters, enemies, cards/skills, map tiles, bullets | `Art/` |
| **Audio & Polish** | BGM, SFX, VFX, testing, build | `Audio/` |

---

## 🎯 Jam Scope (Must Have)
- **Day/Dusk/Night Cycle:** 1 hari penuh = 8 menit *real-time* (Day 4:00, Dusk 2:00, Night 2:00).
- **Stats:** Health & Sanity bars (Sanity turun `-5/menit` saat Dusk, `-7/menit` saat Night).
  - *Sanity < 20%:* Halusinasi & spawn *LurkWeaver*.
  - *Sanity 0%:* *NightWalker* spawn di mana-mana.
- **Map & Gathering:** 1 map kecil dengan 2 biome (*Grassy* & *Void*) yang dipisahkan oleh *Wooden Bridge* (procedural generation).
- **Battle System:** Turn-based menu (*Fight* / *Run*) + *Bullet Hell dodge* saat giliran musuh.
  - **4 Attack Skills** & **4 Defense Skills** (pilih 1 Defense Skill untuk diaktifkan via tombol `X` saat Bullet Hell).
- **Mobs & Boss:** Normal Mobs (*Bees, Rabbit, Servants, Hound*), Sanity Mobs (*LurkWeaver, NightWalker*), dan Boss (*The Keeper* -> Phase 2: *Umbral Abomination*).
- **Equipment:** 2–3 Armors + Weapon untuk *base stats*.
- **Story:** Cerita pendek dengan 1 ending (NPC: *The Guide*, *The Bridge Keeper*, *The Keeper*).

> **Cut for the Jam (Jangan dikerjakan):** Multiplayer, Crafting trees, Base building, Hunger meter, Large open world, Branching story paths.

---

## 🔀 Git Workflow & Aturan Anti-Conflict
1. **Jangan langsung push ke `main`!** Gunakan branch masing-masing:
   - `feat/battle-...` (Programmer Battle)
   - `feat/survival-...` (Programmer Survival)
   - `art/...` (Artist)
   - `audio/...` (Audio)
2. **Gunakan Scene Test:** Selalu kerjakan fitur di `TestScene`.
3. **Komunikasi Antar Sistem via `Core` & `Data`:**
   - Programmer Survival dan Battle tidak boleh saling *hard-reference* script.
   - Gunakan **ScriptableObjects** (`Scripts/Data/`) untuk menyimpan data shared (HP, Sanity, Equipped Armor/Weapon, Active Mob Data) agar perpindahan dari Overworld ke Battle mulus.
4. **Pull sebelum mulai kerja:** Selalu lakukan `git pull origin main` sebelum membuat fitur baru.

---

## 🚀 Cara Setup Project
1. Install **Unity 6.3** melalui Unity Hub.
2. Clone repository ini.

## NOTES
1. `/Temp` Untuk penyimpanan assets third party sementara.