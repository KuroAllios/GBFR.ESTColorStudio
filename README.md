# GBFR EST Color Studio

An open-source Reloaded II mod and local palette editor for authoring Granblue Fantasy: Relink EST RGB color profiles.

## Install

1. Install Reloaded II and its required GBFR dependencies.
2. Copy the complete `GBFR.EST.ColorStudio` folder to `C:\Reloaded-II\Mods`.
3. Start `Editor\GBFR.EST.ColorStudio.Editor.exe` to create and edit local palettes.
4. Start the game through Reloaded II.

The included `profiles.json` is intentionally blank. It contains no captures, logs, or personal palettes.

## Security and scope

- No installer, downloader, updater, network access, telemetry, shell command execution, or registry changes.
- The runtime mod uses Reloaded II's supported hook API to modify only the proven EST RGB fields in the running game.
- The editor reads and writes local JSON profiles beside the mod.
- Release hashes are in `SHA256SUMS.txt`; source is maintained in the `GBFR.EST.ColorStudio` project in this repository.

Because the runtime is a game-process hook, some heuristic antivirus engines may flag it despite the source being auditable. Do not use packed, obfuscated, or republished builds without verifying their hashes.

## Compatibility

This build targets game executable SHA-256 `1bbbec61aab7f75fe328cf6bfe0247ebdbcec6c404cec12c032b8ffa41d22102` and hook RVA `0x2386DD0`.

If the game updates, disable the mod until a compatible build is released.
