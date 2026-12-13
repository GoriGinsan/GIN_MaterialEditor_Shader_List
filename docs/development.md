# Development

The files in `src/` (`Plugin.cs`, `CopySlots.cs`, `PopupMenu.cs`) build one DLL for both Koikatsu (KK) and Koikatsu Sunshine (KKS).

| | |
| --- | --- |
| Compiled against | KK's Unity 5.6 `UnityEngine.dll` and `UnityEngine.UI.dll`, BepInEx 5 and HarmonyX |
| Framework | .NET Framework 3.5 (C# 3) |
| Runs in | KK (Unity 5.6.2) and KKS (Unity 2019.4, through `UnityEngine.dll`'s type forwarding) |
| MaterialEditor | not referenced |

Do not build against KKS: a DLL built against Unity 2019's split modules does not load in KK.

## Build

Requirements: Windows, Python 3, the .NET Framework 3.5 compiler (`C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe`), and a KK game folder with BepInEx 5.

```powershell
python build.py --game-dir "D:\Games\Koikatsu"
```

Or set `KOIKATSU_DIR`. Options:

- `--bepinex-core <folder>`: the folder with `BepInEx.dll` and `0Harmony.dll` to reference (default: `<game-dir>\BepInEx\core`). BepInEx logs a warning for a plugin built against a newer BepInEx than the installed one, so release builds reference an older one. Release 1.0.0 used BepInEx 5.4.19 with HarmonyX 2.9.0.
- `--compiler <csc.exe>`, `--out <folder>` (default `build`).

Output:

```text
build/
  bin/GIN MaterialEditor Shader List.dll
  GIN_MaterialEditor_Shader_List.zip      (BepInEx/plugins/GIN MaterialEditor Shader List.dll only)
```

Game and third-party assemblies are referenced from your game folder and are not part of this repository. Local rebuilds may differ byte-for-byte because these compilers are not deterministic.

## How it works

- A Harmony prefix on `UnityEngine.UI.Dropdown.Show` checks for MaterialEditor's shader dropdown (name `ShaderDropdown`, first option `Reset`). It remembers MaterialEditor's own list (its `OptionData` objects), writes the arranged list (Reset, favorites, the rest without the hidden ones, the current shader kept), and moves the selected index to the current shader without raising `onValueChanged`. The caption text is kept.
- MaterialEditor maps the chosen entry to a shader with `OptionText(value)`, so the arranged list applies the clicked shader. Entries that MaterialEditor added to or removed from the options since the last time are added to or removed from the remembered list: MaterialEditor 5 appends an entry of its own while a row shows a shader that is not listed (such as a hidden one), and removes it again by reference. If the options were rebuilt (another `Reset` object), it starts again from them.
- MaterialEditor 5 shortens a long shader name in the caption, so the row's shader is the caption when that is an entry, else the entry at the selected index, else the caption (a shader that is not listed, up to 4.x).
- While a list is open, its options are never changed (the items' indices must not move).
- A postfix adds a small component to the open list: it marks favorites (★) and hidden shaders (×, greyed) on the shown labels only, and opens the right-click menu. Unity's `Toggle` ignores the right button, so a right-click never selects an entry.
- The lists are the plugin's BepInEx config entries. Nothing is written to cards or scenes.

Copy slots (`CopySlots.cs`):

- After every plugin has loaded, MaterialEditor's assembly is found through its plugin GUID, and the method that shows an item in a row gets a Harmony postfix. The postfix adds a right-click handler to three buttons of the row. All of them are looked up by name; `RowLayout` holds the names for the two kinds of rows:

  | | MaterialEditor 2.6 to 4.x | MaterialEditor 5 |
  | --- | --- | --- |
  | Row, method | `ListEntry.SetItem` | `RowBinder.Bind` |
  | Buttons in | the row itself | `RowBinder._controls.Material` |
  | Copy Edits | `MaterialCopyButton` | `CopyEditsButton` ("Copy") |
  | Copy Material | `MaterialCopyRemove` | `CopyOrRemoveButton` ("Duplicate") |
  | Paste Edits | `MaterialPasteButton` | `PasteEditsButton` ("Paste") |

- MaterialEditor reuses its row objects, so each button gets the handler once and reads the row's current state at the click. The handler also receives clicks while MaterialEditor has disabled Paste Edits.
- Copy: the handler saves the lists of `MaterialEditorPluginBase.CopyData`, invokes the row's Copy Edits `onClick`, takes copies of every list MaterialEditor filled except the texture lists, and puts the saved lists back. Paste: it saves the lists, fills `CopyData` with the slot (an empty texture list), invokes the row's Paste Edits `onClick`, and puts the saved lists back. MaterialEditor does the copying and the applying (including the refresh of its list and the saving to cards and scenes).
- `CopyData`'s lists are found by type (every public `IList` field), so lists MaterialEditor adds later are carried too; the ones whose names contain `Texture` or `Cubemap` are left out.
- The menu sits on MaterialEditor's root canvas over a clear layer, so a click outside it only closes it. The paste runs only if the row still shows the material it showed at the right-click.
- If MaterialEditor or one of these members is missing, the slots are not offered. The slots are kept in memory only.

## Identity

GUID `local.kkworkshop.0a52b20541f5.gin-me-shader-list`. Keep it when updating: the config file is named after it.
