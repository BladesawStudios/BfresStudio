<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Viewport and shading

> How the model is drawn, and how to navigate around it.

## Pick a render mode

The four spheres at the top right of the viewport change how the model is drawn. Hover over the **? icon**[1] beside them for the same list in the app.

![The shading buttons](../images/getting-started-shading.png)

| Mode | What it is |
|------|------------|
| Wireframe | Triangle edges only |
| Clay | Grey and lit, ignoring materials |
| Textured | An approximation of the game's look, it's light on your graphics card, but will never match up fully. (varies game by game) |
| Decompiled | The game's own shaders. The most accurate, and the heaviest |

Decompiled needs the game's romfs added in Preferences. The first time you use it, it reads the game's shaders, which takes a while. It's cached so it's fast for the next time.

**Preferences → Game → Delete Cache** clears it, it can get pretty large, so clearing it every once-in-a-while doesn't hurt.

---

> Breath of the Wild's Decompiled view is far from finished: its static objects draw wrong. Use Textured for now.

If the game's shaders can't run on your graphics card, or for that one file, you'll get a **Decompiled game shaders couldn't run** notice and the view drops back to Textured.

## Make Decompiled run better

On the **General** tab, under **Performance**. They only show up for the games that currently support them.

![Performance options](../images/viewport-and-shading-perfoptions.png)

| Setting | What it does |
|---------|--------------|
| Supersampling | Draws 4X the pixels and shrinks it back down, for smoother edges, and shadows |
| Fast Preview | Draws at half resolution while the view is moving (for cheaper shadows) |

## Change the lighting

**Decompiled Lighting**, also on the **General** tab, has exposure, key light, fog density, field haze, occlusion and reflections. **Reset** puts them back. They only change how you see the model, not anything about the file itself.

![Light and fog options](../images/viewport-and-shading-lightoptions.png)

## Show or hide things

The overlays menu turns the **Grid**, **Axes** and **Skeleton** on and off. They're also checkboxes on the **General** tab.

![Overlays](../images/viewport-and-shading-overlays.png)

## Move the camera

The **Camera** section sets the lens (perspective or orthographic), field of view, distance and clip planes. The controls are in [Getting started](../getting-started.md#have-a-look-around), and the numpad snaps to front, side and top views. They're all in [Shortcuts](../reference/shortcuts.md).

![Camera options](../images/viewport-and-shading-camoptions.png)
---

**Next:** [Working with Blender](blender-external.md) · [Back to the guide list](../getting-started.md#next)
