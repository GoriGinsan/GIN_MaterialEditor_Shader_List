# Changelog

## 1.2.0 (2026-12-13)

- **MaterialEditor 5.0 is supported**, with the same DLL as MaterialEditor 4.x and older. MaterialEditor 5 builds its window in a new way, so 1.1.0 turned the copy slots off there.
  - The slots are on right-click **Copy**, **Duplicate** and **Paste**, as MaterialEditor 5 calls Copy Edits, Copy Material and Paste Edits.
  - MaterialEditor 5's vector edits are copied. Its cubemap edits are left out, like textures.
- Fixed with MaterialEditor 5.0: after hiding the shader a material uses, other hidden shaders could be missing from **Show hidden shaders** until the game was restarted, and hidden shaders were marked × but not greyed. No setting was lost.

## 1.1.0 (2026-12-12)

- **Parameter copy slots**: right-click **Copy Edits** (or **Copy Material**) on a material in MaterialEditor to keep its edits in one of three slots, and right-click **Paste Edits** to paste a slot onto another material, of the same or another character or item. Like MaterialEditor's Copy Edits / Paste Edits, but texture edits (image, offset, scale) are left out; shader, render queue, colors, values and keywords are copied. MaterialEditor's own clipboard is not changed. Slots last until the game is closed.
- New setting **Copy slots** (General, on by default).
- The menus are now always in English (1.0.0 showed Japanese menus when Windows was Japanese).

## 1.0.0 (2026-12-06)

First release.

- Right-click a shader in MaterialEditor's shader dropdown to add it to the favorites (listed right after **Reset**, marked ★) or to hide it.
- **Show hidden shaders** lists hidden shaders again until **Stop showing hidden shaders**; right-click one and choose **Unhide** to bring it back for good.
- Settings: **Enabled**, **Favorite shaders**, **Hidden shaders** (BepInEx config, F1 with ConfigurationManager).
- One DLL for Koikatsu (KK) and Koikatsu Sunshine (KKS), Studio and the character maker.
