# GIN MaterialEditor Shader List

Tidy **MaterialEditor**'s shader dropdown: **right-click a shader** to make it a favorite or to hide it. And **copy a material's parameters without its textures** into three slots: right-click **Copy Edits** / **Paste Edits**. For **Koikatsu (KK)** and **Koikatsu Sunshine (KKS)**, in Studio and in the character maker.

## Download

### **[Download GIN_MaterialEditor_Shader_List.zip](https://github.com/GoriGinsan/GIN_MaterialEditor_Shader_List/releases/latest/download/GIN_MaterialEditor_Shader_List.zip)**

**One ZIP for both KK and KKS.** You do not need Git, the source code, or a GitHub account.

[All releases](https://github.com/GoriGinsan/GIN_MaterialEditor_Shader_List/releases) · [Tested scope](docs/testing.md) · [Build from source](docs/development.md) · [Changelog](CHANGELOG.md)

![Right-click menu in the shader dropdown](docs/images/menu.png)

## Requirements

- [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (5.4.19 or newer).
- **MaterialEditor** for your game: `KK_MaterialEditor` or `KKS_MaterialEditor` from [KK_Plugins releases](https://github.com/IllusionMods/KK_Plugins/releases) (usually already installed with HF Patch). Tested with MaterialEditor 3.12 and 5.0 (KK) and 3.1.17 (KKS). The copy slots need MaterialEditor 2.6 (December 2020) or newer.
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
- The menus are in English, whatever the language of Windows.

![Hidden shaders shown again](docs/images/hidden.png)

### What hiding does and does not do

Hiding only leaves a name out of the dropdown. Materials, character cards and scenes are not changed:

- A row always shows its current shader, even a hidden one.
- Cards and scenes that use a hidden shader load as before.
- The lists belong to your game installation (the config file below). They are not saved in cards or scenes.

## Copy parameters without textures (3 slots)

MaterialEditor's **Copy Edits** / **Paste Edits** copy everything you changed on a material, textures included. The slots copy the same edits **except textures**, so you can carry colors and values from one character or item to another and keep the textures of the one you paste to.

| Right-click | Menu |
| --- | --- |
| **Copy Edits** (or **Copy Material**)<br>MaterialEditor 5: **Copy** (or **Duplicate**) | **Put in slot 1 / 2 / 3**. The menu shows how many values it found, how many texture edits it leaves out, and what each slot holds now (a filled slot is replaced). |
| **Paste Edits**<br>MaterialEditor 5: **Paste** | **Slot 1 / 2 / 3**: pastes that slot onto this material. This also works while MaterialEditor's own clipboard is empty and its Paste Edits is greyed. |

![Right-click Copy Edits: put the edits in a slot](docs/images/slots_copy.png)

![Right-click Paste Edits: paste a slot](docs/images/slots_paste.png)

In MaterialEditor 5, the buttons are called **Copy**, **Paste** and **Duplicate**:

![MaterialEditor 5: right-click Copy](docs/images/slots_me5.png)

- **Copied**: shader, render queue, colors, values and keywords: everything MaterialEditor's Copy Edits copies except textures.
- **Not copied**: texture edits, that is the image and the offset and scale of MainTex and of every other texture property, and cubemaps (MaterialEditor 5). The material you paste to keeps its own textures.
- As with MaterialEditor's Copy Edits, only what you changed in MaterialEditor is copied, not every value of the material. When a material has no such edits, the menu says so and offers no slot.
- Pasting is MaterialEditor's own Paste Edits with the slot as its clipboard: the edits are saved in the card or scene as usual, and a property the other material does not have is skipped.
- A left-click on these buttons works as before. The slots never change MaterialEditor's own clipboard.
- The slots are kept until you close the game, across characters, items and scenes. They are not saved anywhere.

## Settings

`BepInEx/config/local.kkworkshop.0a52b20541f5.gin-me-shader-list.cfg`, or **F1** with ConfigurationManager.

| Section | Setting | Default | |
| --- | --- | --- | --- |
| General | **Enabled** | `true` | Turn off to see MaterialEditor's full list in its own order. The right-click menu is off too. |
| General | **Copy slots** | `true` | Turn off to remove the right-click slot menus of Copy Edits, Copy Material and Paste Edits. |
| Lists | **Favorite shaders** | empty | Shader names separated by `\|`. |
| Lists | **Hidden shaders** | empty | Shader names separated by `\|`. Clear it to show every shader again. |

## Compatibility

- The shader list hooks only Unity's `Dropdown.Show`, and acts only on MaterialEditor's shader dropdown (named `ShaderDropdown`, first entry `Reset`). Every other dropdown is left alone.
- The copy slots add a right-click handler to MaterialEditor's material rows when MaterialEditor shows them, and copy and paste by pressing the row's own Copy Edits / Paste Edits. They look MaterialEditor's members up by name; if a MaterialEditor version does not have them, the slots are not offered, the BepInEx log says "copy slots are off", and the shader list works as before.
- The plugin does not reference MaterialEditor, so a MaterialEditor update does not stop it from loading. MaterialEditor chooses the shader by the entry's name, so leaving entries out or reordering them does not change what is applied. If a future MaterialEditor builds its shader dropdown differently, this plugin does nothing to it.
- The same DLL runs in KK and KKS, with MaterialEditor 5 and with the older ones. Only MaterialEditor versions in the [tested scope](docs/testing.md) were checked in the game.

## Why

Mods can register shaders for MaterialEditor for their own items, and MaterialEditor lists every registered shader for every material, so the list keeps growing. MaterialEditor has no setting to hide a shader. This plugin lets you keep the shaders you use at the top and put away the ones you never pick.

MaterialEditor's clipboard holds one material and always brings its textures along. The slots keep up to three sets of settings and leave the textures behind, which is what you want when you match the skin or clothing colors of one character to another.

## Source

`src/Plugin.cs` (shader list), `src/CopySlots.cs` (copy slots) and `src/PopupMenu.cs` (the menus). See [Build from source](docs/development.md).
