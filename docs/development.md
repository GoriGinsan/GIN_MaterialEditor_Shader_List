# Development

One source file, `src/Plugin.cs`, builds one DLL for both Koikatsu (KK) and Koikatsu Sunshine (KKS).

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

- A Harmony prefix on `UnityEngine.UI.Dropdown.Show` checks for MaterialEditor's shader dropdown (name `ShaderDropdown`, first option `Reset`). It remembers MaterialEditor's own list, writes the arranged list (Reset, favorites, the rest without the hidden ones, the current shader kept), and moves the selected index to the current shader without raising `onValueChanged`. The caption text is kept.
- MaterialEditor maps the chosen entry to a shader with `OptionText(value)`, so the arranged list applies the clicked shader. If the options of a dropdown are not the list the plugin wrote last (MaterialEditor made new ones), it starts again from them.
- While a list is open, its options are never changed (the items' indices must not move).
- A postfix adds a small component to the open list: it marks favorites (★) and hidden shaders (×, greyed) on the shown labels only, and opens the right-click menu. Unity's `Toggle` ignores the right button, so a right-click never selects an entry.
- The lists are the plugin's BepInEx config entries. Nothing is written to cards or scenes.

## Identity

GUID `local.kkworkshop.0a52b20541f5.gin-me-shader-list`. Keep it when updating: the config file is named after it.
