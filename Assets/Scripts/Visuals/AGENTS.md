# Visuals instructions

These instructions extend the [repository-root instructions](../../../AGENTS.md) and apply to scripts, shaders and materials inside `Assets/Scripts/Visuals/` (assembly `Buckwheat.Visuals`): surface mesh, contour and colour shader, dig meter, distance graph and found highlight.

## Shaders

- **Shader Graph + one HLSL file (DEC-019):** the surface shader is a URP Shader Graph. The contour maths (height / interval, distance to the nearest contour, anti-aliased line) lives in a single `.hlsl` file used through a Custom Function node. Do not write a separate hand-written shader.
- **GPU does the drawing:** the height grid is uploaded each depth frame as a small float texture; a static grid mesh is displaced in the vertex stage, colours and contours in the fragment stage. No CPU mesh rebuild per frame.
- The `.shadergraph` file is not readable in Git diffs: describe every Shader Graph change in words (nodes, connections, properties) in the pull request, and edit it together.

## Colours and kid view

- **Bright colours only:** the ML2 display is additive, so black is transparent and dark colours fade. Every colour scale has a bright low end; no black, dark brown or dark grey.
- **Kid view (ages 3-6, DEC-020, DEC-025):** colourful desert palette, no text and no numbers, at most 3 visual elements at a time, every state shown with picture + colour + sound. Numbers, labels and the contour lines with values belong in the expert view only (DEC-021).
- Colour values, line widths and thresholds are named properties or constants, not literals hidden in the graph.

## Scripts

- Visuals reads Core results (height grid, levels, dig state) and never calls Magic Leap APIs or the Sensing layer directly; `Buckwheat.Visuals.asmdef` references `Buckwheat.Core` only.
- No per-frame allocations: reuse textures, materials (`MaterialPropertyBlock` or cached property IDs) and arrays.
- When adding a component, say which GameObject it goes on and which Inspector fields must be set.

## Tests and checks

- EditMode prefab tests for the kid-view rules (no text component, max 3 visual elements, picture + colour + sound per state) in `Assets/Tests/EditMode/Visuals/`.
- **Check both eyes on the headset:** every shader or rendering change is looked at on the ML2 with both eyes (contours present and aligned in left and right eye), plus frame time in the expert view. Report it as open if no headset run was possible; never claim it was checked.
