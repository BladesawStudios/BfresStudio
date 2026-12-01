# Textures

The **Textures** tab lists every texture the file has or uses.

<!-- screenshot: the Textures tab -->

## Replace a texture

1. Select the texture.
2. **Replace Selected...** and pick a picture.

The picture swaps and the name stays, so everything that uses it keeps using it. A texture with layers (an array) can't be replaced with one picture.

## Add textures

**Add Textures...** takes pictures. The format is picked from the file name, so name it the way the game would, such as `_Alb` for colour or `_Nrm` for normals. **Add Game Files...** takes `.bntx` or `.txtg` files straight from the game.

## Format and quality

Pick a format from the menu before you add a picture. Higher quality is sharper and bigger. **Keeps the stored format** is what replace does by default.

New textures follow the **Game Profile** of the file, so they get that game's formats and mips.

## Channels

Packed maps hold several things in one texture. In the viewport, **PNG, as the game shows it** applies the game's channel mapping. **PNG, channels as stored** and **Raw channels** leave the channels as they are, for editing.

## Export

**Export Selected...** or **Export All...**. Pick PNG (as the game shows it, or as stored), or DDS with every mip level.

## Shared textures

A texture marked **Shared** lives in the game's own files. Replacing one changes it for every model that uses it, and saves it into your mod as its own file.

## Where they save

| Game | Saved to |
|------|----------|
| Tears of the Kingdom | `TexToGo/` |
| Ocarina of Time | `Tex/` |
| Breath of the Wild | The model's `.Tex.sbfres` in `Model/`, with mips |

## Delete

**Delete Selected** removes a texture from the file. Hover it to see how many material slots it clears.
