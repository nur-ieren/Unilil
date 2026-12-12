# Unilil

> [!IMPORTANT]
> This repository is under development and is not yet complete.
> Use it at your own risk.

[日本語](README.ja.md)

A Unity tool that enables avatar gimmicks associated with lilToon materials to also be used with lilToon-related materials.

## Overview

- **Unity Version:** 6000.0.67f1
- **Required package:** lilToon
- **Menu:** `nur_ieren > Unilil`
- **Supported workflows:**
  - Expands gimmick animations in the NDMF build pipeline.
  - Converts Animator Controllers and Animation Clips for avatars in the scene.

## Features

### NDMF integration

- Copies lilToon base gimmick Animation Clips to other Renderers in the avatar that use lilToon-derived shaders.
- The original clips and assets are not modified. Changes are applied only to copies used during the build.
- When EyeContactFX and UzumoreShader are used together, UzumoreShader materials are temporarily hosted as ShaderComposer-compatible materials during the build.
- The `Unilil Widen lilToon Targets` component supports report-only mode, base-lilToon targeting, and exclusion of source objects, target Renderers, Materials, and properties.

### Manual conversion

- Collects Animator Controllers and Animation Clips from an avatar in the scene and analyzes properties that need to be redirected to lilToon-family materials.
- Dry Run reports the proposed changes to the Console without writing files.
- Conversion creates copies for assigning to the avatar instead of modifying the original Controllers or Clips directly.
- Property-name remapping and stepped conversion for Toggle/Int bindings that cannot be smoothly interpolated are supported.

## Installation

1. Copy the files in this repository to `Assets/nur_ieren/Unilil` in your Unity project.
2. Install lilToon in the project.
3. Install NDMF 1.7.2 or later. NDMF is required: without it, the project will not compile. On NDMF older than 1.7.2, the VRChat SDK may warn that `Unilil Widen lilToon Targets` will be removed; do not use the SDK's Auto Fix for that warning, as it deletes the settings component and disables Unilil.

## Usage

### Expand gimmicks during the build

1. Select the avatar root in the Hierarchy.
2. Choose `nur_ieren > Unilil > Add Unilil to Selected Avatar` to add the settings component to the avatar. You can also create the settings prefab on its own from `nur_ieren > Unilil > Create Unilil Prefab`.
3. Adjust the component settings if necessary.
4. Build the avatar. Animation bindings are copied from lilToon base sources to derived-shader targets.

### Manually convert an avatar in the scene

1. Select the scene avatar root in the Hierarchy.
2. Choose `nur_ieren > Unilil > Dry Run (Analyze Avatar)` to review changes first.
3. If the result is acceptable, choose `nur_ieren > Unilil > Convert Avatar Gimmicks`.
4. The tool creates copies of the target Controllers and Clips and redirects the avatar references to them.

Generated assets are saved under `Assets/nur_ieren/Unilil/Generated/<avatar name>/`. Open the output folder from `nur_ieren > Unilil > Open Generated Folder`.

## Settings

### Unilil Widen lilToon Targets

- **Support Tools** — Integrates lilToon-specific tools and derived materials during the build. (Default: ON)
- **Report Only** — Reports to the Console without modifying clips. (Default: ON — turn it OFF to actually apply the expansion during the build.)
- **Include Base lilToon** — Includes base lilToon Materials in the expansion targets. (Default: OFF)
- **Exclude Source Objects** — Excludes Renderers below specified objects from being source targets.
- **Exclude Renderers** — Excludes specified Renderers from expansion targets.
- **Exclude Materials** — Excludes Renderers containing specified Materials.
- **Exclude Properties** — Excludes specified properties from expansion.

## Notes

- Manual conversion targets avatars in the scene. It cannot be run directly on Prefab assets in the project.
- Base lilToon shaders are detected by shader name or `_lilToonVersion`, with package and `Assets/lilToon/` paths used as additional hints.
- Derived lilToon shaders may not be identifiable solely from their location in the project.
- If multiple sources compete for the same Renderer and property, that target is not modified.
- Property mappings that have not been verified require testing with the actual shader.
- Previously generated Controllers are resolved back to their original Controllers before conversion.

## Author

- nur_ieren
- vor_ges

## License

This project is distributed under the [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0) (SPDX: `PolyForm-Noncommercial-1.0.0`).

- Noncommercial use, modification, and redistribution are permitted for personal use, hobbies, research, educational institutions, nonprofit organizations, and public institutions.
- Commercial use, including use for business purposes by companies, is not permitted.
- When redistributing this software, you must include a copy of the license terms (or the URL above) and the following `Required Notice` line.
- This is a source-available license, not an open-source license as defined by the Open Source Initiative (OSI).

`Required Notice: Copyright (C) 2026 vor_ges and nur_ieren`
