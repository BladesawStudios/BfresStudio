<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Shader options

> What the shader options mean, for finding the right material with the **Shader option** filter in **Add Material**. Only the ones we know the meaning of are here.

## Tears of the Kingdom: `o_material_behave`

The kind of surface the shader treats the material as.

| Value | What it is | Seen on |
|-------|------------|---------|
| `1` | All metal. Its `o_metal_color` picks the metal. | Metal fittings, cannons, gold relief |
| `2` | Standard object | Most walls, props, weapons |
| `10` | Creature or character part | Enemy bodies, rings, sheaths |
| `100` | Hair | `Mt_Hair`, `Mt_HairShort` |
| `101` | Skin | `Mt_Skin`, `Mt_Face`, `Mt_Lip` |
| `102` | Glass and special surfaces | Window glass, telescopes, capsules |
| `103` | Water | Waterfalls, dungeon water |
| `104` | Eyeball | `Mt_Eyeball_L` and `_R` |
| `105` | Plants and foliage | Grass, tree leaves, ivy |

> `102`, `103` and `105` are read from what the game puts them on, not from the shader, so treat them as likely rather than certain.

The option picker shows these names beside the values.

## Ocarina of Time

### `o_special_material_behave`

| Value | What it is |
|-------|------------|
| `4` | Skin |
| `5` | Hair |
| `6` | Frozen |
| `8` | Eye |

The other values (`1`, `2`, `3`, `7`) are used but we don't know what they are yet.

### The `_select` options

`ns_albedo_select`, `ns_normal_map_select`, `ns_roughness_select`, `ns_metalness_select`, `ns_ao_select`, `ns_emission_select` and the rest all say where that part of the surface comes from, with the same codes:

| Code | Where it comes from |
|------|---------------------|
| `0` to `7` | The material's texture in that slot |
| `100` to `109` | Scalar parameter 0 to 9 |
| `110` to `119` | Colour parameter 0 to 9 |
| `200` and up | Worked out by the shader |
| `300` on `ns_ao_select` | None |

## Breath of the Wild

None yet. Its options are a long chain of calculation steps (`uking_color0_A` and so on) that the app doesn't read, so there's nothing reliable to translate (yet).

---

[Back to the guide list](../getting-started.md#next)
