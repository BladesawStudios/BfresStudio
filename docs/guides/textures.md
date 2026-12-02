<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Textures

> Every texture the file has or uses is listed in the **Textures** tab. Replace them, add new ones, or get them out as images.

![The Textures tab](../images/textures-layout.png)

Pick a texture in the **list**[1], its **preview**[2] and **details**[3] will show up.

## Replace a texture

1. Select the texture from the list.
2. **Replace Selected...** and pick an image. (DDS will get you the best quality, but a PNG is plenty good for most cases.)

## Add a texture

**Add → Pictures...** takes your own images. The format is picked from the file name, so name it the way the game would: `_Alb` for colour, `_Nrm` for normals, and so on. 

**!! It is incredibly important you name the files with the proper [suffix](../reference/suffix.md). depending on the type of texture that it is. !!**

**Import → Game Files...** takes `.bntx` or `.txtg` files straight from the game.

> New textures follow the **Game Profile** of the file, so they get that game's formats and mips. Set it on the **General** tab if the app guessed the game wrong.

## Rename a texture

Select it, then change the **Name** under **Details**. Every material that used it follows the new name, and so do the material animations that pick from it. A **Shared** texture can't be renamed, because the game more-than-likely references it in multiple places.

## Array textures

Some textures are a stack of images, called an array. The details list an **Array Length** for them, and the preview gets a **Layer** slider.

1. Select the texture, then drag the **Layer** slider to the layer you want to see.
2. **Replace Selected...** and pick an image. It goes into that layer only, and the others stay as they were.

The layer keeps the texture's size, format and mips, so your image is resized and encoded to fit. Its channels go in as you drew them, so for a packed map, paint the channels the way they're stored.

**Export** writes one image for every layer, named `_layer0`, `_layer1` and so on.

> Cube maps and 3D textures can't have a layer replaced. You can still look at and export them. (remake them from scratch through an export if you need to edit one)

## Make an array, cube map or 3D texture

1. **Add**, then pick **Array**, **Cube map** or **3D texture**.
2. Pick the images. They go in the order of their file names, so `Sky_0.png`, `Sky_1.png` and so on.

![The add menu](../images/textures-addmenu.png)

The texture is named after the images. Every image has to be the same size (it will refuse if they aren't), and the **Quality** slider applies as it does to any new texture.

| Kind | Images | Notes |
|------|----------|-------|
| Array | Two or more | Stacked images, picked between by the shader |
| Cube map | Six | The faces, in the order +X, -X, +Y, -Y, +Z, -Z |
| 3D texture | Two or more | The slices. It gets one mip level. |

## Pick the layer a material shows

An array on a material shows its first layer in the viewport. To look at another:

1. Select the material on the **Materials** tab.
2. Drag the **Layer** slider above its texture. A 3D texture has a **Slice** slider instead.

![The Layer slider on a material's texture](../images/textures-layers.png)

> This only changes what you see. The game's shader (and its parameters) decides which layer it really reads, so nothing is saved to the file in regards to that.

## Quality and format

Pick a format from the menu before you add an image. Set **Quality** under **Controls** at the bottom of the tab: higher means sharper and bigger. **Keeps the stored format** is what replacing does unless you say otherwise.

> You can override this by right clicking the texture, and manually selecting your desired HTF (**H**ardware **T**exture **F**ormat)

## Channels

Packed maps hold several things in one texture, which is why they look odd as an image. This is an advanced technique and most cases do not require this. It is specifically to meet the needs of the shaders that can take advantage of it.

- **PNG, as the game shows it** applies the game's channel mapping.
- **PNG, channels as stored** and **Raw channels** leave them as they are. Use those for editing.

## Getting textures out

**Export** gives you PNG, or DDS with every mip level, for the selected texture or all of them.

## Shared textures

A texture marked **Shared** lives in the game's own files. Change one and it changes for every model that uses it. It's saved into your mod as its own file.

## Where they're saved

Your edited / new textures go in different places depending on the game.

| Game | Saved to |
|------|----------|
| Tears of the Kingdom | `TexToGo/` |
| Ocarina of Time | `Tex/` |
| Breath of the Wild | The model's `.Tex.sbfres` in `Model/`, mips included |

## Delete a texture

**Delete Selected** takes it out of the file. Hover over the button first to see how many material slots that empties.
---

**Next:** [Animations](animations.md) · [Back to the guide list](../getting-started.md#next)
