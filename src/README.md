# Source build

This directory contains the complete hand-written source for the published runtime mod and palette editor. Generated `bin/` and `obj/` content is intentionally excluded.

## Prerequisites

- .NET SDK 9
- Reloaded II installed at `C:\Reloaded-II`
- Granblue Fantasy: Relink build matching the release README

## Build

From this `src` directory:

```powershell
dotnet build GBFR.EST.ColorStudio.slnx -c Release -p:ReloadedIIPath='C:\Reloaded-II'
```

The resulting runtime and editor files should be compared against the release hash manifest when building the exact tagged source revision.

## Runtime behavior

The Reloaded mod installs one signature-gated hook at the documented game RVA and writes only the established EST RGB fields. It has no networking, downloading, telemetry, installer, registry, or shell-execution behavior.
