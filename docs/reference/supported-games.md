<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Supported games and files

> What BfresStudio can open, and what it can't.

## Games

| Game | Platform | Model | Textures |
|------|----------|-------|----------|
| Breath of the Wild | Switch | `.sbfres` | `.Tex.sbfres` |
| Tears of the Kingdom | Switch | `.bfres.mc` | `.txtg` in `TexToGo/` |
| Ocarina of Time | Switch 2 | `.bfres.zs` | `.bntx` in `Tex/` |

Wii U files are not supported. Neither are shape keys, nor is anything else the games don't use.

## Files it reads

| Extension | What |
|-----------|------|
| `.bfres`, `.sbfres` | Models, animations, textures |
| `.bfres.mc` | A TotK model, compressed with the game's mesh codec |
| `.bfres.zs` | A Zstandard-compressed file. Needs the game's dictionaries |
| `.bntx`, `.txtg` | Textures |
| `.gltf`, `.glb` | Models and animations to import |

Some Ocarina of Time `.bfres.mc` files use a mesh codec version that isn't even included by the game itself, so BfresStudio can't read it. Every one of them has a `.bfres.zs` copy that opens fine.

## Romfs folders

BfresStudio recognises a game's romfs by its `System/RegionLangMask.txt` and its dictionaries or `Pack/Bootup.pack`. A mod that ships its own packs is not mistaken for one.

## Not done

- Camera animations are not supported.
- Breath of the Wild's Decompiled view is heavily unfinished. Out of the three games, BotW switch has the least support by far.

---

[Back to the guide list](../getting-started.md#next)
