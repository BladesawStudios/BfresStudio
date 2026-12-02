<div align="center">
  <img src="https://raw.githubusercontent.com/BladesawStudios/BfresStudio/main/src/BfresStudio.App/Assets/icon256.png" width="200">
  <h1>BfresStudio</h1>

  <a href="https://github.com/BladesawStudios/BfresStudio/releases/latest">
    <img src="https://img.shields.io/github/v/release/BladesawStudios/BfresStudio?include_prereleases&style=for-the-badge&color=C71B42&labelColor=2A2C33&logo=github&label=Latest" alt="Latest release"/>
  </a> &nbsp;
  <a href="https://github.com/BladesawStudios/BfresStudio">
    <img src="https://img.shields.io/github/stars/BladesawStudios/BfresStudio?style=for-the-badge&color=FFCB41&labelColor=2A2C33&logo=github&label=Stars" alt="Stars"/>
  </a> &nbsp;
  <a href="https://github.com/BladesawStudios/BfresStudio/releases">
    <img src="https://img.shields.io/github/downloads/BladesawStudios/BfresStudio/total?style=for-the-badge&color=31c059&labelColor=2A2C33&logo=github&label=Downloads" alt="Downloads"/>
  </a>
  <br><br>
</div>

<p align="center">
  A cross-platform viewer and editor for the BFRES models of Breath of the Wild (Switch), Tears of the Kingdom and Ocarina of Time (Switch 2)
</p>

<p align="center">
  • Shows models and their animations, up to the games' own decompiled shaders (Breath of the Wild's are far from finished)<br>
  • Imports and exports models and animations as glTF<br>
  • Edits materials, textures, objects and skeletons<br>
  • All of the bells, whistles, guidelines, and guardrails you could ever want.
</p>

## Running it

Download the build for your system from [Releases](https://github.com/BladesawStudios/BfresStudio/releases). Both need the [.NET 10 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) and a graphics card with OpenGL 4.5.

**Windows.** Unpack the `win-x64` zip and run `BfresStudio.exe`. It needs 64-bit Windows.

**Linux.** Unpack the `linux-x64` tar.gz and run it. It needs 64-bit Linux and GTK 3.

```sh
tar -xzf BfresStudio-*-linux-x64.tar.gz
./BfresStudio/BfresStudio
```

Add your own romfs dump in Preferences, so textures, animations and materials can be found. It will automatically ask to add the path if you try to open a model before doing this so long as it can find ZSTD dictionaries in the same parent romfs folder.

## Using it

> This app is not for the faint of heart. You will achieve significantly better results if you're new to this stuff by reading the docs and educating yourself.

See our documentation [here](docs/getting-started.md).

## Building it

With the .NET 10 SDK:

```sh
git clone https://github.com/BladesawStudios/BfresStudio
cd BfresStudio
git submodule update --init vendor/albero
git -C vendor/albero submodule update --init
dotnet run --project src/BfresStudio.App -c Release
```

Leave off `--recursive`, as with anything that uses our monorepo [Albero](https://github.com/BladesawStudios/Albero).

## Disclaimers

**Installation.** When you first run this, it automatically installs itself, which allows the app to update itself if you choose to. It goes into `%LOCALAPPDATA%\BfresStudio` on Windows and `~/.local/share/BfresStudio` on Linux.

**Stability.** This app is new. It is bound to have bugs, and it's impossible to predict all of them. If you run into issues, feel free to contact me on Discord (*@strongery08*), or [make an issue](https://github.com/BladesawStudios/BfresStudio/issues)!

**AI use.** We at Bladesaw Studios use AI (for this project, Claude by Anthropic) as part of our developmental process. We use AI as a tool to assist us, not as a replacement for our own work, knowledge, or creative direction. We have been developing since long before the AI era, and if any of this discourages you from using this software, we understand and respect that.

## Credits
**The5thTear**: Lead Developer, Graphic Design, Documentation.

**TKMM Team**: Fancy github shields reference.

&copy; Bladesaw Studios. 2026 &mdash; [AGPL-3.0](./LICENSE)
