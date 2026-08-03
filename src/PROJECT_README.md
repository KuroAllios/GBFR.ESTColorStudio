# GBFR EST Color Studio

Early development workspace for a signature-gated Reloaded II runtime color mod
and a companion Windows profile editor.

## Prototype installation

Copy `Mods/GBFR.EST.ColorStudio` from the release bundle into
`C:\Reloaded-II\Mods`. Run `Editor/GBFR.EST.ColorStudio.Editor.exe`, open the
mod folder's `profiles.json`, edit and save it, then start the game through
Reloaded II. Saving is atomic; while the game is running, the already-loaded mod
validates the new file and swaps its profile snapshot. No DLL is injected,
replaced, or reloaded.

Version 0.1 deliberately changes only the proven live EST working RGB fields.
Invalid or empty edits are rejected and the last valid snapshot remains active.

Matching precedence is exact `(object ID, effect ID)` first, followed by an
object-wide profile. Only one enabled profile is used for a live emitter.

The editor includes the PL0000–PL2900 character catalog and also exposes the
numeric object ID in its property panel. `EffectId = null` means every effect
owned by that object. Disable other EST recolor DLLs while testing.

Future runtime-field investigation is staged in `RESEARCH_PLAN.md`. Public
normal builds expose only fields that pass the static/runtime evidence and
rollback gates; research probes remain separate builds.
