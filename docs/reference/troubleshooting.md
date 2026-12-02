<p align="center"><img src="../../src/BfresStudio.App/Assets/icon256.png" width="192" alt="BfresStudio logo"></p>

# Troubleshooting

> The notices you might see, and what to do about them.

## That file is damaged!

A file couldn't be read, so it was skipped and what you had open stays open. Get a fresh copy of it, or export it again.
> If it is a game file, your dump may be partially / fully corrupted. A redump of the romfs or a redump of the whole game usually does the trick.

## That is not a game's romfs folder

Pick the romfs that holds the whole `Pack`, `System`, etc folders.

## Saving asks for a mod folder

You opened a file from inside a game dump. Saving never writes there. Pick your mod's `romfs` folder.

## Textures are missing

Add the game's romfs in **Preferences → Game**. Materials with missing textures show as plain.

## A `.zs` file won't open

It needs the dictionaries of its game. Add that game's romfs under **Preferences → Game**.

## Decompiled game shaders couldn't run

The game's shaders failed on your graphics card or for that file. The view fell back to Textured. If it happens on every file, share `shaded.log` from `%APPDATA%\BfresStudio` (`~/.config/BfresStudio` on Linux) in an [issue](https://github.com/BladesawStudios/BfresStudio/issues).

## Wrong game guessed

Set **Game Profile** on the **General** tab.

## Still stuck

Contact me on Discord (*@strongery08*), or [make an issue](https://github.com/BladesawStudios/BfresStudio/issues).

---

[Back to the guide list](../getting-started.md#next)
