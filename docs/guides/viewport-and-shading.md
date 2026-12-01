# Viewport and shading

## Render modes

The four spheres at the top right of the viewport change how the model is drawn. The **?** beside them says the same in the app.

<!-- screenshot: the shading buttons -->

| Mode | What it is |
|------|------------|
| Wireframe | Triangle edges only |
| Clay | Grey and lit, ignoring materials |
| Textured | The game's look, light on the graphics card |
| Decompiled | The game's own shaders. The most accurate and the heaviest |

Decompiled needs the game's romfs added in Preferences. The first time it reads the game's shaders, which takes a while. The result is cached, and **Preferences → Game → Delete Cache** clears it.

Breath of the Wild's Decompiled view is far from finished. Its static objects draw wrong. Use Textured for it.

If the game's shaders can't run on your card or for a file, you get a **Decompiled game shaders couldn't run** notice and the view falls back to Textured.

## Performance

On the **General** tab, under **Performance**. They only show for the games whose Decompiled view uses them.

| Setting | What it does |
|---------|--------------|
| Supersampling | Draws bigger and shrinks it, for smoother edges |
| Fast Preview | Draws at half resolution while the view moves |

## Decompiled lighting

Under **Decompiled Lighting** on the **General** tab: exposure, key light, fog density, field haze, occlusion, reflections. **Reset** puts them back. These only change the view, never the file.

## Overlays

The overlays menu shows or hides the **Grid**, **Axes** and **Skeleton**. The same checkboxes are on the **General** tab.

## Camera

The **Camera** section sets lens (perspective or orthographic), field of view, distance and clip planes. Controls are in [Getting started](../getting-started.md#look-around), and the numpad snaps to front, side and top views. See [Shortcuts](../reference/shortcuts.md).
