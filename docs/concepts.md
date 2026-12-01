# Concepts

How BfresStudio treats game files, mods and edits. Read this once and the guides make more sense.

## Romfs and mods

Your **romfs** is your own dump of a game. BfresStudio reads it for textures, materials, animations and shaders, and never writes to it.

A **mod** is a folder, such as `MyMod/romfs`, that holds only the files you changed. The game layers it over the vanilla files. Saving always goes to a mod folder. See [Save into a mod](getting-started.md#save-into-a-mod).

If you try to save over a file in a game dump, BfresStudio asks for a mod folder instead.

## The games

| Game                | Model files                  | Textures                                  |
|---------------------|------------------------------|-------------------------------------------|
| Breath of the Wild  | `.sbfres`                    | In the model's `.Tex.sbfres`              |
| Tears of the Kingdom| `.bfres.mc`                  | `.txtg` files in `TexToGo/`               |
| Ocarina of Time     | `.bfres.zs`                  | `.bntx` files in `Tex/`                   |

BfresStudio works out the game from the file. If it guesses wrong, set **Game Profile** on the **General** tab. New textures follow that game's habits.

More in [Supported games and files](reference/supported-games.md).

## What a file holds

A model file holds **objects** (the meshes), **materials**, **textures** and a **skeleton**. It can also hold animations. Each is listed in the outliner and the tabs.

Some textures live in the game, not in your file. They are marked **Shared**, and changing one changes it for every model that uses it.

## Edits

- Every edit can be undone with `Ctrl+Z` and redone with `Ctrl+Shift+Z`.
- Nothing is written until you save.
- Saving keeps a copy of the file's first version as `.bak`. Delete those before you share your mod.

## Round trips

A model you export as glTF and import again comes back as it was: the same objects, bones, weights, detail levels and material names. Convert it to something else in between and what the other tool drops is gone.

## Out of scope

BfresStudio does not do shape keys, Wii U files, or anything the three games don't use. It doesn't update resource size tables either.
