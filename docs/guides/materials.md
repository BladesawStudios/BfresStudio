# Materials

The **Materials** tab lists the file's materials. Select one for its details.

<!-- screenshot: the Materials tab -->

## What a material has

| Section | What it is |
|---------|------------|
| Shader | The game shader and shading model it uses |
| Render Info | Settings the game reads as it draws |
| Shader Options | Switches for the shader. Only values the game has a shader for are offered |
| Parameters | Colours and numbers |
| Textures | One sampler per texture slot |

Edit a value and the viewport updates as you go. `Ctrl+S` saves it.

Some options can't change because the render info sets them, or because the game has no shader for another value. They are greyed out, or hidden unless you turn on **Show those that cannot change**.

## Add a material from the game

1. **Add Material...** on the Materials tab.
2. Pick one from the game's own materials. Turn off **Only compatible** to see all of them.
3. Name it, choose the object it goes on, and click **Add Material**.

<!-- screenshot: the material picker -->

This needs the game's romfs added in Preferences. The textures it uses come along, including those shared by the game.

## Replace a material

**Replace...** swaps a material for another of the game's, and keeps textures on matching samplers.

## Preview

Each material has a sphere preview. It frames the objects the material is on. **Show in Textures tab** jumps to a texture the material uses.

Decompiled previews aren't available for every game.
