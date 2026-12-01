# Getting started

Install it, point it at your game, open a model and save it into a mod.

## Install

Grab a build as described in [Running it](../README.md#running-it) and run it. It installs itself on first run, so from then on you can open it from your Start menu or applications menu.

## Add your romfs

You need your own dump of the game.

1. **File → Preferences...** (`Ctrl+,`), then **Game**.
2. **Add Folder...** and pick your romfs, the folder that has `Pack` in it.

![Romfs paths in Preferences](images/getting-started-romfs.png)

If you open a file from inside a dump you haven't added, BfresStudio offers to add it for you.

## Open a model

**File → Open...** (`Ctrl+O`), or drag a file onto the window. The game's models are in the `Model` folder of your romfs.

![The main window](images/getting-started-window.png)

The file's objects and bones are on the left, the viewport is in the middle, and the **General**, **Materials**, **Textures** and **Animations** tabs are on the right.

## Look around

Controls follow Blender. If you'd rather have Unity's, switch under **Preferences → Navigation**.

|                          | Blender                      | Unity              |
|--------------------------|------------------------------|--------------------|
| Orbit                    | Middle or right drag         | `Alt` + left drag  |
| Pan                      | `Shift` + middle or right drag | Middle drag      |
| Zoom                     | Wheel                        | Wheel              |
| Frame model or selection | `F`                          | `F`                |
| Reset view               | `Home`                       | `Home`             |

The spheres at the top right of the viewport change how the model is drawn. **Decompiled** uses the game's own shaders: it's the most accurate view and the heaviest.

![The shading buttons](images/getting-started-shading.png)

## Save into a mod

As with any mod for any of the supported games, your edits get layered on top of the vanilla assets. 
1. Make the folder that will be your mod's romfs, such as `MyMod/romfs`.
2. **File → Save As...** and pick that folder.

![Picking the mod folder](images/getting-started-save.png)

The app fills in the rest if you haven't already:

```
MyMod/romfs/
├── Model/      your model(s)
└── TexToGo/    textures you added or changed (Tex/ for Ocarina of Time)
```

- Pick the `romfs` folder itself, not the `Model` folder inside it.
- Only textures you added or changed get their own files. The game already has the rest.
- Breath of the Wild has no texture folder. Its textures go into the model's `.Tex.sbfres` in `Model/`, mips included.
- To keep working, open the model **from your mod**. `Ctrl+S` then saves it in place. If you open the game's copy again and save it into the same mod, it replaces your earlier work.
- Saving over a file keeps a copy of its first version as `.bak`. Delete those before you share your mod.

## Next

- [Concepts](concepts.md): romfs, mods and what a file holds
- Guides: [import and export models](guides/import-and-export-models.md), [objects and skeleton](guides/objects-and-skeleton.md), [materials](guides/materials.md), [textures](guides/textures.md), [animations](guides/animations.md), [viewport and shading](guides/viewport-and-shading.md)
- Reference: [shortcuts](reference/shortcuts.md), [supported games and files](reference/supported-games.md), [troubleshooting](reference/troubleshooting.md)
