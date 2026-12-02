<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Objects and skeleton

> The outliner on the left is where you find, rename, hide and delete the parts of a model.

![Outliner](../images/objects-and-skeleton-outliner.png)

The **objects**[1] are the meshes, and the **bones**[2] are the skeleton. Type in the **Filter**[3] to find one fast.

## Rename something

1. Select it.
2. Press `F2`, type the new name, and press `Enter`. `Esc` backs out.

Rename a bone or a material and the file's animations follow it, so nothing breaks. If another model in the same file still uses the old name, its animation gets a copy under the new name instead, so that model keeps working too.

## Delete something

1. Select it. You can select a few at once.
2. Press `Delete`, or use **Edit → Delete**.

Delete a bone and the objects' bone lists are renumbered for you, so the skinning still lines up.

## Hide something

The eye icon[4] beside an object, bone or material hides it in the viewport. It only changes what you see, not the file.

> If you want an object itself to not render in game, uncheck "Visible" in the General tab when you have an object selected. -> *NOT*: "Show in View". <-

## Add or replace objects

That's done with a glTF. See [Import and export models](import-and-export-models.md).

> You can click a model in the viewport to select it, and click empty space to select nothing.

---

**Next:** [Materials](materials.md) · [Back to the guide list](../getting-started.md#next)
