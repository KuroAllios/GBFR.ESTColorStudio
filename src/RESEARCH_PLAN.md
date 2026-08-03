# EST Color Studio — Runtime Research Plan

This plan extends Color Studio beyond the proven working RGB override while
keeping the normal mod safe, quiet, and independently usable.

## Evidence policy

Every candidate field is classified as:

- **VS** — verified statically through disassembly or unique instruction bytes.
- **VR** — verified through labeled runtime behavior.
- **I** — supported inference, not exposed as a writable setting.
- **U** — unknown.

A field becomes editable only after it has both static and runtime evidence, a
known safe range, and a rollback test. Runtime object offsets must never be
presented as serialized EST file offsets.

## Product boundaries

Color Studio has three runtime modes:

1. **Normal** — loads profiles once and performs only validated writes.
2. **Inspector** — read-only capture of selected object/effect IDs and candidate
   values, using bounded buffers and change-only logs.
3. **Research** — separately built and explicitly enabled probes for one field
   hypothesis at a time. Research hooks are never included in a public normal
   build.

Hot reload remains out of version 0.1. It can be reconsidered after the normal
runtime and inspector have survived long sessions without stale state.

## Phase 1 — Effect discovery inspector

Goal: make effect identification possible without x64dbg for routine profiling.

- Add a capture allowlist for one object ID at a time.
- Record each newly observed `(object ID, effect ID)` pair once.
- Record native working RGBA range, first/last observation, and emitter count.
- Use a fixed-capacity ring buffer in the hook and flush on a worker thread.
- Log dropped-record counts rather than allocating when the buffer is full.
- Export JSON Lines that the editor can import as candidate profiles.
- Never retain an emitter pointer as durable identity.

Acceptance gate: normal gameplay for a full session, bounded memory, no per-frame
managed allocation, and no duplicated log flood.

## Phase 2 — Proven color controls

Current high-confidence fields:

| Runtime field | Status | Public write policy |
|---|---|---|
| working R `+0x1E0` | VS + VR | enabled |
| working G `+0x1E4` | VS + VR | enabled |
| working B `+0x1E8` | VS + VR | enabled |
| working alpha `+0x1EC` | VS + VR | read-only initially |
| source/base vector `+0x1D0..+0x1DC` | VS, semantics partly inferred | inspector only |
| external color flag `record +0x158` | VS | inspector only |
| external color pointer `record +0x160` | VS | inspector only |

Add measured native minimum/maximum values to the editor. Use those measurements
to support preserve-peak, scale-peak, fixed-peak, preserve-luminance, and
preserve-energy policies with accurately named behavior.

## Phase 3 — Alpha and fade research

Alpha is structurally known but changing it can alter fades and perceived
lifetime. Research it separately from RGB:

1. Capture native alpha over one labeled emitter lifetime.
2. Correlate spawn, steady state, fade, and despawn.
3. Apply a reversible multiplier to one allowlisted effect.
4. Verify that timing and destruction are unchanged.
5. Test interrupted effects and simultaneous emitters.

Only expose an alpha multiplier if it changes opacity without extending lifetime
or preventing native cleanup. Never offer a blind constant replacement.

## Phase 4 — Time, lifetime, scale, and motion candidates

For each candidate:

- Find all native reads and writes statically.
- Capture before/after values for one labeled action.
- Determine units, ownership, reset behavior, and valid range.
- Test one field in isolation on one exact effect ID.
- Reject fields shared with hitboxes, action timing, ownership, or gameplay.

Likely categories to investigate are emitter age, authored lifetime, playback
rate, visual scale, spawn transform, and layer emission strength. Names remain
`unknown_0xNN` until evidence supports a semantic label.

## Phase 5 — Layer and material color paths

Global working RGB does not control every effect. For resistant effects:

1. Identify downstream layer-color multiplications.
2. Resolve the owning layer/material record and stable identifiers.
3. Determine whether values are per-emitter or shared resources.
4. Permit writes only to per-emitter state.
5. Classify texture-baked and shared-material effects as unsupported when a
   local safe override is not available.

Never patch shared shader constants or broad DirectX buffers in the normal mod.

## Phase 6 — Serialized EST research

Serialized editing is a separate track. Trace from proven runtime destinations
back to deserializer reads, then build a bounds-checked read-only parser.
Writing remains disabled until unmodified files round-trip byte-identically and
unknown blocks, padding, ordering, and floating-point bits are preserved.

## Runtime test matrix

For every newly writable field:

1. One basic effect.
2. Full action and skill chain.
3. Interrupted action and early despawn.
4. Multiple simultaneous instances.
5. Another character as a negative control.
6. Controller/menu transitions and scene changes.
7. Long-session pointer reuse.
8. Disable the mod and verify immediate rollback after restart.

Record executable hash, profile, action label, HDR/bloom settings, observed IDs,
native value ranges, result, and uncertainty for every accepted experiment.

## Recommended next milestone

Implement the read-only discovery inspector and editor import flow. That creates
the evidence pipeline needed for every later setting without increasing the
normal mod's write surface.
