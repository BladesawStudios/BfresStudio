# Import and export models

Models go in and out as glTF (`.gltf` or `.glb`). There is no other model format.

## Export a model

1. **File → Export Model...**, or the same button at the top of the outliner.
2. Choose whether to include animations and colour textures.
3. Pick where to put it.

<!-- screenshot: the export window -->

Export writes the objects, skeleton, weights, materials and detail levels. Open it in Blender or any glTF viewer.

## Import a model

Drop a glTF onto the window, or use **Add from glTF...** or **Replace from glTF...** at the top of the outliner. The import window opens.

<!-- screenshot: the import window -->

| Setting | What it does |
|---------|--------------|
| Model | Which model of the file the import goes into |
| Turn X / Y / Z | Turns the model in 45° steps |
| Scale | Scales it |
| Replace objects | Deletes the current objects first |
| Replace skeleton | Swaps the skeleton for the file's. Old animations won't match it |
| Bind to this model's skeleton | Matches weights to your bones by name |
| Ride Bone | The bone a model with no skeleton follows |
| Make detail levels | Makes LODs for the new objects |

Notes under the settings tell you what was found: bones that don't exist in your model, meshes that need a material, and so on. Click **Import**.

- **Add** keeps what's there and adds the file's objects.
- **Replace** swaps the objects for the file's. Pick which meshes to take.
- Check the preview before you import. It shows the result in the viewport.

## Bring the same model back

If you exported a model from BfresStudio, edited it elsewhere and import it again, nothing it stored is lost. Keep the glTF's names the same.

## Damaged files

A glTF that can't be read shows a **That file is damaged!** notice. The model you had open stays open.
