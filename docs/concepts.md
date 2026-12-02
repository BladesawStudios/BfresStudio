<p align="center"><img src="../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Concepts

> How BfresStudio treats game files, mods and edits. Read this so the guides make more sense.

## Romfs and mods

Your **romfs** is your own dump of a game. BfresStudio reads it for textures, materials, animations and shaders, and never writes to it.

A **mod** is a folder, such as `MyMod/romfs`, that holds only the files you changed. The game layers it over the vanilla files (you'll see this commonly referred to as LayeredFS). Saving always goes to a mod folder, and you should never edit your game dump.

> (see [Save into a mod](getting-started.md#save-into-a-mod).)

If you try to save over a file in a game dump, BfresStudio will ask for a mod folder instead.

## The games

| Game                | Model files                  | Textures                                  |
|---------------------|------------------------------|-------------------------------------------|
| Breath of the Wild  | `.sbfres`                    | In the model's `.Tex.sbfres`              |
| Tears of the Kingdom| `.bfres.mc`                  | `.txtg` files in `TexToGo/`               |
| Ocarina of Time     | `.bfres.zs`                  | `.bntx` files in `Tex/`                   |

![Game profile](images/concepts-gameprofiles.png)

BfresStudio works out the game from the file. If it guesses wrong, set **Game Profile**[1] on the **General** tab. New textures follow that game's best practices (that could be algorithmically matched).

More in [Supported games and files](reference/supported-games.md).

## What a file holds

A model file holds **objects** (the meshes), **materials**, **textures** and a **skeleton**. It can also hold animations. Each is listed in the outliner and the tabs.

Some textures live in larger archives, not in individualized files. They are marked **Shared**, and changing one changes it for every model that uses it.

## Edits

- Every edit can be undone with `Ctrl + Z` and redone with `Ctrl + Shift + Z`.
- Nothing is written until you save.
- Saving keeps a copy of the file's first version as `.bak`. This is another reminder to delete those before you release your mod.

## Round trips

A model you export as glTF and import again will come back the same as it was: the same objects, bones, weights, detail levels and material names. 

BfresStudio paired with Blender is capable of round-tripping every single model from any of the supported games without losing or changing any data.

Convert it to something else in between and if something is lost, it's gone forever, be wary as there are sometimes advanced techniques put into practice for some materials (hidden vertex data, extra UV maps, etc). This was tested on the latest version of Blender (5.3 as of 12/01/26).

---

[Back to the guide list](getting-started.md#next)
