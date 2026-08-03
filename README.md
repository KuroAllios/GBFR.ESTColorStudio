# GBFR EST Color Studio

Create and test RGB palette changes for Granblue Fantasy: Relink EST effects through Reloaded II.

## Requirements

- Granblue Fantasy: Relink on the game build supported by this release. The expected executable hash is in `profiles.json`.
- Reloaded II.
- Reloaded dependencies: `gbfrelink.utility.manager` and `reloaded.sharedlib.hooks`.
- .NET 9 Desktop Runtime to run the editor.

## Install

1. Close the game and Reloaded II.
2. Extract this archive so the final path is:

   ```text
   C:\Reloaded-II\Mods\GBFR.EST.ColorStudio\ModConfig.json
   ```

3. Start Reloaded II and make sure **GBFR EST Color Studio** is enabled.
4. Run `Editor\GBFR.EST.ColorStudio.Editor.exe`.
5. If Reloaded II is installed elsewhere, click **Reloaded Folder…** in the editor and select the Reloaded II folder that contains `Mods`.

## Create a palette

1. In **Character Palette**, create or select the destination character profile.
2. Open **Discovery Capture** and select the same character.
3. Enter a capture name, then click **Start source probe**.
4. Use one skill in game, then click **Stop + review results**.
5. Review the captured rows. Nothing is added to a profile yet.
6. Return to the desired character profile and click **Commit results to selected profile**.
7. Open the Character, Weapon, or Auxiliary tab. New layers start disabled.
8. Enable one layer, choose its swatch color, then click **Apply Live**.

Use one skill per capture when possible. This makes the observed effects easier to identify.

## Layer types

- **Character layers**: effects owned by the selected player character.
- **Weapon layers**: verified weapon-model glow layers. They are not guaranteed to be combat VFX.
- **Auxiliary candidates**: other owners observed during the skill, such as summons or shared systems. Test these one at a time.

Click the status badge on a layer to mark it tested or unsafe. Unsafe layers are never written by the runtime. Remove irrelevant external sources from the **Plausible external sources** list.

## Disclaimer

This tool can change character effects, weapon glows, and some UI elements. It only recolors RGB blend layers applied to grayscale textures. Effects that use colored textures work differently and may not recolor at all.

This project was 100% AI-coded. Review the included source before use or redistribution.

## Notes

- The tool changes RGB values already present in a live EST record. It cannot recolor effects that use a fully colored texture without a controllable RGB layer.
- A game update can move the hook location. Disable the mod until a compatible update is available if Reloaded reports a signature mismatch.
- `SHA256SUMS.txt` contains hashes for the files in this release.
