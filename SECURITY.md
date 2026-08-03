# Security notes

This release is intentionally unpacked and decompilable. It does not contain an installer or a self-extracting archive.

Verify the files against `SHA256SUMS.txt` before installing. The runtime DLL is unsigned; its only process-integrated behavior is the Reloaded II hook required to recolor EST RGB values. The editor is a local Windows Forms application.

Please report a false-positive detection with the exact file hash, scanner name, detection name, and scanner version. Do not submit private palettes or game files.
