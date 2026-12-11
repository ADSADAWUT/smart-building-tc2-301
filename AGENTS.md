---
description: Preserve user's manual edits in Unity scenes/scripts and web files, auto-backup before changes, and sync Unity scripts to Assets.
---

# Preserve Manual Edits + Unity Assets Auto-Backup & Sync

## 1. Never Overwrite or Reset the User's Manual Edits
- **Read Live Files First**: Before editing any file (`Z:\Unity\work\My project\Assets\*.cs`, `backend/*`, `frontend/*`), **always read the latest file from disk first** (treating `Z:\Unity\work\My project\Assets\` as the source of truth for Unity scripts) and apply targeted `edit_file` changes instead of rewriting from old memory.
- **Never Reset the Unity Scene**: The user manually moves and tweaks GameObjects/Inspector values inside Unity (`Z:\Unity\work\My project\Assets\Scenes\SampleScene.unity`).
  - **Do NOT** instruct the user to re-run a destructive full-room rebuild (`DestroyObjectImmediate(oldRoom)`) that wipes their scene layout unless they explicitly ask to reset the entire room from scratch.
  - Instead, provide **non-destructive in-place update scripts/menu actions** (that only patch the specific objects/components requested while keeping existing object positions, rotations, scales, and Inspector values untouched) or edit the scene/prefab non-destructively.

## 2. Back Up Existing Unity Files & Scene First (Outside `Assets/`)
- Before modifying Unity files or scenes in `Z:\Unity\work\My project\Assets\`, copy existing target `.cs` files **and** `Assets\Scenes\SampleScene.unity` into timestamped backup folders **outside** `Assets/`:
  - `Z:\Unity\work\My project\Backups\<yyyyMMdd_HHmmss>\`
  - (And if working inside `smart-building-tc2-301`, also `C:\Users\isod\.gemini\antigravity\scratch\smart-building-tc2-301\unity\backups\<yyyyMMdd_HHmmss>\`)
- **Never** store backup `.cs` files inside `Assets/` (to avoid Unity `CS0101` duplicate class compilation errors).

## 3. Copy Updated Unity Files to `Assets/` Automatically
- Immediately copy updated Unity scripts into `Z:\Unity\work\My project\Assets\` (and keep `smart-building-tc2-301\unity\` in sync) without waiting for the user to ask.
- Report both the updated `Assets/` file paths and the backup folder path to the user.
