# GIN MaterialEditor Shader List

Tidy **MaterialEditor**'s shader dropdown: **right-click a shader** to make it a favorite or to hide it. For **Koikatsu (KK)** and **Koikatsu Sunshine (KKS)**, in Studio and in the character maker.

## Download

### **[Download GIN_MaterialEditor_Shader_List.zip](https://github.com/GoriGinsan/GIN_MaterialEditor_Shader_List/releases/latest/download/GIN_MaterialEditor_Shader_List.zip)**

**One ZIP for both KK and KKS.** You do not need Git, the source code, or a GitHub account.

[All releases](https://github.com/GoriGinsan/GIN_MaterialEditor_Shader_List/releases) · [Tested scope](docs/testing.md) · [Build from source](docs/development.md) · [Changelog](CHANGELOG.md)

![Right-click menu in the shader dropdown](docs/images/menu.png)

## Requirements

- [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (5.4.19 or newer).
- **MaterialEditor** for your game: `KK_MaterialEditor` or `KKS_MaterialEditor` from [KK_Plugins releases](https://github.com/IllusionMods/KK_Plugins/releases) (usually already installed with HF Patch). Tested with MaterialEditor 3.12 (KK) and 3.1.17 (KKS).
- Optional: [ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager/releases), to change the settings in the game (F1).

## Install

1. Close the game.
2. Extract the ZIP and copy the **BepInEx** folder into your game folder (the folder with `CharaStudio.exe`). Allow the folders to merge.

The ZIP installs one file:

```text
BepInEx/
  plugins/
    GIN MaterialEditor Shader List.dll
```

This is a **BepInEx plugin**, not a Sideloader `.zipmod`. Do not put it in `mods`. To uninstall, delete the DLL.

## Use

Open MaterialEditor, click a material's **Shader** dropdown, then **right-click** a shader:

| Menu | What it does |
| --- | --- |
| **Add to favorites** / **Remove from favorites** | Favorites are listed right after **Reset**, marked **★**, in MaterialEditor's own order. |
| **Hide from this list** / **Unhide** | A hidden shader is marked **×** and greyed while the list is open, and is left out from the next time the list opens. |
| **Show hidden shaders (N)** / **Stop showing hidden shaders** | Lists the hidden shaders again (greyed, **×**) until you stop. Right-click one and choose **Unhide** to bring it back for good. |

- A left-click still chooses a shader as usual. The right-click only opens the menu; it never changes a material.
- **Reset** is always in the list. Right-click **Reset** to show hidden shaders even when everything else is hidden.
- The menu is in Japanese when Windows is Japanese, and in English otherwise.

![Hidden shaders shown again](docs/images/hidden.png)

### What hiding does and does not do

Hiding only leaves a name out of the dropdown. Materials, character cards and scenes are not changed:

- A row always shows its current shader, even a hidden one.
- Cards and scenes that use a hidden shader load as before.
- The lists belong to your game installation (the config file below). They are not saved in cards or scenes.

## Settings

`BepInEx/config/local.kkworkshop.0a52b20541f5.gin-me-shader-list.cfg`, or **F1** with ConfigurationManager.

| Section | Setting | Default | |
| --- | --- | --- | --- |
| General | **Enabled** | `true` | Turn off to see MaterialEditor's full list in its own order. The right-click menu is off too. |
| Lists | **Favorite shaders** | empty | Shader names separated by `\|`. |
| Lists | **Hidden shaders** | empty | Shader names separated by `\|`. Clear it to show every shader again. |

## Compatibility

- The only hook is on Unity's `Dropdown.Show`, and it acts only on MaterialEditor's shader dropdown (named `ShaderDropdown`, first entry `Reset`). Every other dropdown is left alone.
- The plugin does not reference MaterialEditor, so a MaterialEditor update does not stop it from loading. MaterialEditor chooses the shader by the entry's name, so leaving entries out or reordering them does not change what is applied. If a future MaterialEditor builds its shader dropdown differently, this plugin does nothing to it.
- The same DLL runs in KK and KKS. Only MaterialEditor versions in the [tested scope](docs/testing.md) were checked in the game.

## Why

Mods can register shaders for MaterialEditor for their own items, and MaterialEditor lists every registered shader for every material, so the list keeps growing. MaterialEditor has no setting to hide a shader. This plugin lets you keep the shaders you use at the top and put away the ones you never pick.

## Source

`src/Plugin.cs` is the whole plugin. See [Build from source](docs/development.md).
