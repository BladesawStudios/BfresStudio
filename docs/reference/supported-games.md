# Supported games and files

## Games

| Game | Platform | Model | Textures |
|------|----------|-------|----------|
| Breath of the Wild | Switch | `.sbfres` | `.Tex.sbfres` |
| Tears of the Kingdom | Switch | `.bfres.mc` | `.txtg` in `TexToGo/` |
| Ocarina of Time | Switch 2 | `.bfres.zs` | `.bntx` in `Tex/` |

Wii U files are not supported. Neither are shape keys, nor anything else the games don't use.

## Files it reads

| Extension | What |
|-----------|------|
| `.bfres`, `.sbfres` | Models, animations, textures |
| `.bfres.mc` | A TotK model, compressed with the game's mesh codec |
| `.bfres.zs` | A Zstandard-compressed file. Needs the game's dictionaries |
| `.bntx`, `.txtg` | Textures |
| `.gltf`, `.glb` | Models and animations to import |

Some Ocarina of Time `.bfres.mc` files use a newer mesh codec version than BfresStudio reads. Every one of them has a `.bfres.zs` copy that opens.

## Romfs folders

BfresStudio recognises a game's romfs by its `System/RegionLangMask.txt` and its dictionaries or `Pack/Bootup.pack`. A mod that ships its own packs is not mistaken for one.

## Not done

- Resource size tables are not updated.
- Camera animations are not supported.
- Breath of the Wild's Decompiled view is unfinished.
