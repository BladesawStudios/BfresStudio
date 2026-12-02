<p align="center"><img src="../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Getting started

> Install it, point it at your game, open a model, and save it into a mod.

## Install

Grab a build as described in [Running it](../README.md#running-it), and run it.

It installs itself on first run, so from then on you can open it from your Start menu or applications menu.

## Add your romfs

> You need your own dump of one of the [supported games](reference/supported-games.md).

1. **File → Preferences...** (`Ctrl + ,`), then **Game**.
2. **Add Folder...** and pick your romfs, (the folder that has `Pack`, `System`, etc in it.)

![Preferences button](images/getting-started-prefs.png)

![Romfs paths in Preferences](images/getting-started-romfs.png)

If you open a file from inside a dump you haven't added, BfresStudio offers to add it for you.

## Open a model

**File → Open...** (`Ctrl + O`), or drag a file onto the window. The game's models are in the `Model` folder of your romfs.

![The main window](images/getting-started-window.png)

The file's **objects and bones**[1] are on the left, the **viewport**[2] is in the middle, and the **General**, **Materials**, **Textures** and **Animations**[3] tabs are on the right.

## Have a look around

Controls follow the standard Blender scheme. If you'd rather have Unity's, switch under **Preferences → Navigation**.

---
|                          | Blender                      | Unity              |
|--------------------------|------------------------------|--------------------|
| Orbit                    | Middle or right drag         | `Alt` + left drag  |
| Pan                      | `Shift` + middle or right drag | Middle drag      |
| Zoom                     | Wheel                        | Wheel              |
| Frame model or selection | `F`                          | `F`                |
| Reset view               | `Home`                       | `Home`             |

---

The spheres at the top right of the viewport change how the model is drawn. **Decompiled** uses the game's own shaders: it's the most accurate view and the heaviest. 

Hover over the **? icon**[1] for more information.

![The shading buttons](images/getting-started-shading.png)

> If you've never modded Tears of the Kingdom, Breath of the Wild, or Ocarina of Time before: we would highly recommend making a quick detour and familiarizing yourself with the [Concepts](concepts.md): romfs, mods and what a file holds.

## Open several files

Each file opens in a tab under the top bar, so we can compare files side by side. Every tab keeps its own selection, hidden objects, camera and undo history. A dot on a tab means it has unsaved changes, and closing it (or quitting) asks about each one. **File → Open Recent** brings back what we opened lately, and the studio reopens the files from last time when it starts (turn that off under **Preferences → Interface**).

## Make it bigger

The interface is tiny on a 4K screen. **Preferences → Interface** has a GUI scale (Auto follows the screen's own scale setting) and a text size. The same page sets the viewport's background colour. **Edit → History** lists every step so far, and picking one goes there.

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
- To keep working, open the model **from your mod**. `Ctrl + S` then saves it in place. If you open the game's copy again and save it into the same mod, it replaces your earlier work.
- Saving over a file keeps a copy of its first version as `.bak`. Remember to delete those before you publish your mod.

## Next

- Guides: [import and export models](guides/import-and-export-models.md), [objects and skeleton](guides/objects-and-skeleton.md), [materials](guides/materials.md), [textures](guides/textures.md), [animations](guides/animations.md), [viewport and shading](guides/viewport-and-shading.md), [working with Blender](guides/blender-external.md)
- Reference: [concepts](concepts.md), [shortcuts](reference/shortcuts.md), [texture suffixes](reference/suffix.md), [shader options](reference/shader-options.md), [supported games and files](reference/supported-games.md), [troubleshooting](reference/troubleshooting.md)
