<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256blender.png" width="214" alt="BfresStudio logo but Blenderized"></p>

# Working with Blender

> Blender is the way in and out for models and animations. A few settings have to match the game, or your animations will play too fast or too slow.

## Set Blender's frame rate

The games don't all animate at the same speed, and Blender's default is 24 fps. Set it before you animate or import **anything**.

| Game | Frame rate |
|------|------------|
| Breath of the Wild | 30 fps |
| Tears of the Kingdom | 30 fps |
| Ocarina of Time | 60 fps |

In Blender, go to **Scene → Format → Frame Rate**, and pick the proper value.

![blender framerate setting](../images/blender-external-framerate.png)

The export window tells you the number when you tick **Include animations**. An animation made at the wrong rate still imports, but the speed will be messed up.

> Don't change the frame rate after you've started keying, or your keys will land on the wrong times.

## Keep these as they are

Everything matches up by **name**. Rename something in Blender and it's a new thing to BfresStudio.

- Bones
- Objects (meshes)
- Materials. Blender's `.001` suffix on a copy is ignored, but the name before it has to match.

## Export from Blender

**File → Export → glTF 2.0**, then check these. Most are Blender's defaults, but a wrong one loses things without telling you.

| Setting | Set it to | Why |
|---------|-----------|-----|
| Format | glTF Binary (`.glb`) | One file. The separate and embedded formats work too |
| Transform → +Y Up | On | The way glTF, and so BfresStudio, points up |
| Data → Armature → Export Deformation Bones Only | **Off** | The game's skeleton has bones that don't deform anything, and they'd be dropped |
| Data → Mesh → Shape Keys | On | **Material Values** is made of them. Off and your material animations are never written |
| Data → Skinning | On | The weights |
| Animation | On | |
| Animation → Mode | **Actions** (or NLA Tracks) | Each action becomes its own clip, named after the action. Active Actions Merged names everything after the scene, so no clip matches the game's |

Name each action after the game clip it replaces, such as `Wait`. A name the game doesn't have makes a new clip instead.

## Material Values

An exported model that has animations gets an extra object called **Material Values**. Material colours, texture swaps and visibility are shape keys on it, so you can animate them in Blender.

If you aren't animating any of them, delete it. Anything you don't import is left as the game had it.

## What leaves Blender

- Models, skeletons, weights and animations come back as they were.
- The materials are **not** read back. A material on the model stays the game's own, so changing nodes in Blender changes nothing in the game. Change materials on the **Materials** tab.
- Textures you edit in Blender have to go in through the **Textures** tab.

## Scale and turning

Blender can leave a model turned or sized differently from the game. The import window has **Turn X / Y / Z** and **Scale** for that. See [Import and export models](import-and-export-models.md).

## Version

The round trip tests (to ensure no data is lost on any of the games) were done on Blender 5.3. Older versions probably work, but we won't make any promises.

---

[Back to the guide list](../getting-started.md#next)
