<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Import and export models

> Models go in and out as glTF (`.gltf` or `.glb`). There's no other model format, so Blender, or anything else that speaks glTF, is your way in.

## Export a model

1. **File → Export Model...**, or the **Export Model...** button at the top of the outliner.
2. Choose whether to include the animations and the colour textures.
3. Pick where to put it.

![model export window](../images/import-and-export-models-exportwindow.png)

You get the objects, skeleton, weights, materials and detail levels. Open it in Blender and you're ready to edit.

## How the materials look in Blender

With **Include colour textures** on, each material is set up from how the game's shader draws it, in the standard glTF slots, so Blender wires up the Principled BSDF for you.

| Slot | Filled from |
|------|-------------|
| Base Color | The colour texture, times the game's tint |
| Normal | The normal map |
| Occlusion | An AO texture that stores it in red |
| Emission | A colour texture, with the game's strength |
| Roughness / Metallic | A single value, not a map |

Texture scale, offset and turn come across too. Not everything fits glTF, so what the game does and what Blender shows won't be identical. **Decompiled** view is the accurate one.

> Roughness and metalness are single values because glTF wants them packed into one texture the games don't have. Materials are never read back from Blender. See [Working with Blender](blender-external.md).

## Import a model

Drop a glTF onto the window, or use **Add from glTF...** or **Replace from glTF...** at the top of the outliner. The import window opens.

![The import window](../images/import-and-export-models-replacewindow.png)

The **File**[1] section is about how your file is read:

| Setting | What it does |
|---------|--------------|
| Model | Which model in the file this goes into |
| Turn X / Y / Z | Turns it in 45° steps |
| Scale | Makes it bigger or smaller |

The **Import**[2] section is about what it does to your model:

| Setting | What it does |
|---------|--------------|
| Replace objects | Deletes the current objects first |
| Replace skeleton | Swaps the skeleton for the file's. Old animations won't fit it |
| Bind to this model's skeleton | Matches the weights to your bones by name |
| Ride Bone | The bone a model with no skeleton follows |
| Detail Levels | How many lower LODs each new object gets. "Same as the file" is right for almost every model. If another tool left the file with too few, pick the number you want instead (up to 12) |

Read the notes[3] before you click **Import**. They'll tell you about bones that aren't in your model, meshes with no material, and so on.

> **Add** keeps what's there and puts the file's objects next to it. **Replace** swaps them out, and lets you pick which meshes to take.

## Replace only some objects

Right-click an object in the Outliner and choose **Replace from glTF...** to swap just that object. Select several first to replace them together. The file's meshes take the place of the objects in order, each keeping that object's name, bone and detail levels, and starting with its material. The rest of the model is untouched.

## Regenerate detail levels

Right-click the model in the Outliner and choose **Regenerate Detail Levels...** to make the LODs of every object again from its top level. Pick how many each gets. It keeps the steps an object already has and continues from there, the way the games' own models step down.

## Bring it back again

Export from BfresStudio, edit it, import it again, and nothing it stored is lost. Keep the names in the glTF the same and it'll match up.

---

**Next:** [Objects and skeleton](objects-and-skeleton.md) · [Back to the guide list](../getting-started.md#next)
