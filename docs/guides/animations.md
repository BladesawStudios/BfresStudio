<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Animations

> Pick a clip in the **Animations** tab and it plays on your model. You can bring your own in from a glTF, or export existing ones as such.

![The Animations tab](../images/animations-overview.png)

## Find a clip

When you open a model, BfresStudio lists the animation files the game loads for it. Each **file**[1] folds open to its **clips**[2], tagged by kind: `skel`, `param`, `srt`, `pattern`, `mat vis`, `bone vis` or `material`.

- Hover over a clip to see how much of your model it fits.
- **Search clips and files** narrows the list.
- If no actor uses the model, files are matched by name instead.

**Import → Game File...** adds an animation file that isn't in the list, or just drop it on the window. It stays listed while you open other models.

## Play one

Click a clip. `Ctrl` + click adds it to the ones already playing. Everything playing is under **Playing**[3], and **Stop All** clears it.

| Key | Does |
|-----|------|
| `Space` | Play or pause |
| `Left` / `Right` | Step a frame |

The **timeline**[4] has a scrubber, a playback speed (right-click it to go back to 1x), and a switch between looping and playing once.

## Bring animations in from a glTF

1. **Import → glTF...** on the tab, or drop a `.glb` or `.gltf` on the window.
2. Pick the clips, and where each one goes: **Add to** a file, or **Replace in** one.
3. Click **Import**.

## Getting animations out

**Export → glTF...** on the tab, or tick **Include animations** when you export a model.

## Saving

Edited animations save along with the file, and any game animation file you changed is written into your mod.

> Camera animations aren't supported.

---

**Next:** [Viewport and shading](viewport-and-shading.md) · [Back to the guide list](../getting-started.md#next)
