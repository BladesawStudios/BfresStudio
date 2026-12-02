<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Texture suffixes

> The last part of a texture's name tells the app what it is for, and so how to store it. Name your textures the way the games do!

When you add a texture, BfresStudio looks at its name to pick the format, the channel layout and the mips. `Moriblin_Apron_Alb.png` is a colour map, so it's stored the way the game stores its colour maps.

## How the name is read

- The **suffix** is the part after the last `_`, sometimes with a trailing `.1`, `.2` and so on. `Moriblin_Apron_Alb.1` is an `Alb`.
- It has to be 2 to 6 characters, and it's **case sensitive**. `_Alb` works, `_alb` doesn't.
- The **prefix** (before the first `_`, like `Mt` or `Land`) matters a little too. The game's choices follow it for some kinds.
- A name with no suffix the app knows is stored by what the image looks like instead. Greys become single channel, a normal-looking picture becomes a normal map, and so on. **Do not rely on this.**

> Don't like the format it picked? Right-click the texture in the **Textures** tab to change it.

## The common ones

| Suffix | What it is | Games |
|--------|------------|-------|
| `_Alb` | Albedo, the colour | All |
| `_Nrm` | Normal map | All |
| `_Spm` | Packed specular map. Its green can hold metalness | BotW, TotK |
| `_Rgh` | Roughness | OoT |
| `_Mtl` | Metalness | All |
| `_AO` | Ambient occlusion | All |
| `_RAH` | Roughness in red, occlusion in green | OoT |
| `_RMH` | Roughness in red, metalness in green | OoT |
| `_Emm` | Emission, as a mask | All |
| `_Emc` | Emission colour | TotK, OoT |
| `_Msk` | A mask | BotW, TotK |
| `_EmmMsk` | A mask for the emission | BotW, TotK |

Packed maps look strange to the eye, because each channel holds something different. Paint the channels the way the game stores them. See [Textures](../guides/textures.md#channels).

## Everything the app knows

These are all the suffixes the app knows from each game's own textures. The ones not in the table above are real, but what each is for isn't written down here yet.

| Game | Suffixes |
|------|----------|
| Tears of the Kingdom | `00` `001` `01` `02` `AO` `Alb` `Emc` `Emm` `EmmMsk` `Fca` `Fi` `Fia` `Fx` `Gn0` `Gn3` `Gn4` `Him` `Ind` `Msk` `Mtl` `Nrm` `Spm` `Trs` `t0` |
| Ocarina of Time | `AO` `Adult` `Alb` `Cav` `Child` `Dst` `Emc` `Emm` `Fc` `Fca` `Fi` `Fi4L` `FiL` `Fia` `Fx` `Fzm` `Fzn` `Gn0` `Gn2` `Gn3` `Hdr` `Hgt` `Ind` `Mtl` `Nrm` `RAH` `RMH` `Rgh` `Thc` `Trs` `Vfc` `Vpp` `Vrp` `Vsp` `t0` `uf3` `un3` |
| Breath of the Wild | `00` `01` `02` `AO` `Alb` `ClrMsk` `Emm` `EmmMsk` `Fx` `Him` `Ind` `LL` `Msk` `Mtl` `Nrm` `Spm` `Trs` `f00` |

## Things that change how it's stored

- **`_Alb`** is treated as colour (sRGB) when it's mipped, so the smaller levels average in linear light.
- **`_Nrm`**, or any picture that looks like a normal map, is mipped as a vector and made unit length again.
- **No mips**: OoT's `Vpp`, `Vsp`, `Vrp`, `Vfc`, `Vfi` and `Vfp` kinds, and textures with the prefix `RBake` (baked light), get one level. So do BotW's with the prefix `MergedGrudge`.
- **Size**: pictures bigger than 2048 on a side are scaled down.
- **Alpha**: a colour picture with transparency can't be a plain BC1, so it gets BC3 (BC7 in OoT).

The **Quality** slider on the Textures tab moves the format up or down from the game's choice.

---

[Back to the guide list](../getting-started.md#next)
