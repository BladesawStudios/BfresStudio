# Animations

The **Animations** tab lists clips. Pick one and it plays on the model.

<!-- screenshot: the Animations tab and the timeline -->

## Find clips

When you open a model, BfresStudio lists the animation files the game loads for it. Files fold open to their clips, each tagged by kind (skel, param, srt, pattern, mat vis, bone vis, material). Hover a clip for how much of your model it fits. **Search clips and files** narrows the list.

If no actor uses the model, files are matched by name instead.

**Open File...** adds an animation file, or drop it on the window. It stays listed while you open other models.

## Play

Click a clip to play it. `Ctrl`+click adds it to the ones already playing. They are listed under **Playing**; **Stop All** clears them.

| Key | Does |
|-----|------|
| `Space` | Play or pause |
| `Left` / `Right` | Step a frame |

The timeline has a scrubber, a playback speed and a toggle between looping and playing once.

## Import from glTF

1. **Import Animations...** or **Import glTF...** on the tab, or drop a `.glb` or `.gltf` on the window.
2. Pick the clips and where each goes: **Add to** a file, or **Replace in** one.
3. Click **Import**.

Game files are never written to. They go to your mod folder; other files are written right away.

## Export to glTF

**Export glTF...** on the tab, or tick **Include animations** when you export a model.

## Saving

Edited animations save with the file. Game animation files you changed are written into your mod.

## Camera animations

Not supported.
