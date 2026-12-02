<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Materials

> A material decides how an object looks: which shader it uses, which textures, and what colours and numbers go into them.

![materials tab](../images/materials-tablayout.png)

Open the **Materials** tab and pick a material from the list[1]. Everything about it is underneath.

| Section | What it is |
|---------|------------|
| Shader[2] | The game shader and shading model it uses |
| Textures[3] | One slot (a sampler) per texture |
| Parameters[4] | Colours and numbers the shader reads |
| Render Info | Settings the game reads as it draws |
| Shader Options | Switches inside the shader |

Change a value and the viewport updates as you go, so you can see what it does. `Ctrl + S` saves it.

> Some options are greyed out. Either the render info sets them, or the game has no shader for any other value.

## Find the right material with the texture matrix

The game has thousands of materials. The **grid in the top left**[1] of the **Add Material** window narrows them down by the textures they use.

- Each **row** is a type of texture: colour, normal, and so on. Hover a row to see the sampler names it covers.
- Each **column** is how many layers of it the material has: **no** for none at all, **1+**, **2+**, **3+**.
- Click a cell to enable it. Only materials that match are left in the list.
- Light cells in several rows and a material has to match all of them.
- **Clear** drops every cell.

So to find a material with a normal map and two colour layers, light **2+** on the colour row and **1+** on the normal row. To find one with no emission, light **no** on that row.

Only the rows and columns the game's materials actually have are shown. Under the grid, **Surface** asks for what the material does: **Translucent** (see-through), **Additive** (glows) or **Cutout** (leaves, hair, fences). Light more than one and it has to be all of them. These work the same in every game.

**Shader option** is the catch-all. Pick any option the game's shaders have, then a value. This is how you find things the grid has no row for, like TotK's `o_material_behave` set to `1` for all-metal. What the values mean is in [Shader options](../reference/shader-options.md).

The **Model** list underneath is every model the listed materials are in. Click one, say Purah's, to list only the materials inside it. Click it again to see all of them.

![materials add menu](../images/materials-addmenu.png)

## Add a material from the game

1. **Add Material...** at the top of the tab.
2. Pick one from the game's own materials. ( fill out the **texture matrix**[1] as previously mentioned )
3. **Name it**[2], choose the object it goes on, and click **Add Material**[3].

## Swap a material for another

**Right-click -> Replace...** on the material swaps it for another one from the game. Textures stay put on any slot with the same name.

## Pick a layer of an array

A texture that is an array or a 3D texture gets a **Layer** (or **Slice**) slider under its slot. It picks what the viewport shows, and the file stays as it is. See [Textures](textures.md#pick-the-layer-a-material-shows) for a proper explainer.

## The preview

Each material has a decompiled preview. **Show in Textures tab** jumps to a texture the material uses.

Decompiled previews aren't yet available for every game. (BotW has the least support, as previously stated. Then Ocarina of Time, then Tears of the Kingdom.)

---

**Next:** [Textures](textures.md) · [Back to the guide list](../getting-started.md#next)
