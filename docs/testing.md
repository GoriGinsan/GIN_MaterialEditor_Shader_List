# Tested scope

## 1.2.0: MaterialEditor 5.0

Version 1.2.0 was checked in the game with one DLL on MaterialEditor 5.0 (the pre-release of KK_Plugins v271) and again on the MaterialEditor versions of the earlier releases, in the same way as below.

| Game | Where | MaterialEditor | BepInEx | Checks |
| --- | --- | --- | --- | --- |
| KK | CharaStudio: shader list, a Studio item and a Studio character | 5.0 | 5.4.23 | 184 passed, 0 failed |
| KK | CharaStudio: slots between two Studio characters, and between two Studio items | 5.0 | 5.4.23 | 127 passed, 0 failed |
| KK | Main game character maker: shader list, then the slots from the body to the face | 5.0 | 5.4.23 | 189 passed, 0 failed |
| KK | CharaStudio, MaterialEditor's dark theme: slots | 5.0 | 5.4.23 | 127 passed, 0 failed |
| KK | CharaStudio, MaterialEditor's dark theme: shader list of a Studio character | 5.0 | 5.4.23 | 62 passed, 0 failed |
| KK | CharaStudio: shader list, a Studio item and a Studio character | 3.12 | 5.4.23 | 183 passed, 0 failed |
| KK | CharaStudio: slots | 3.12 | 5.4.23 | 105 passed, 0 failed |
| KK | Main game character maker: shader list, then the slots | 3.12 | 5.4.23 | 177 passed, 0 failed |
| KKS | CharaStudio: shader list, then the slots | 3.1.17 | 5.4.19 | 277 passed, 0 failed |

Checked in addition to the points below:

- Every shader MaterialEditor knows is listed exactly once with **Show hidden shaders**, also after the shader a material uses was hidden and the material went back to it.
- Hidden shaders are greyed when the list is opened again, in MaterialEditor 5's light and dark themes.
- MaterialEditor 5: a vector edit is copied and pasted with a slot; a cubemap edit is counted as left out and is not pasted.

Version 1.1.0 on MaterialEditor 5.0, for comparison: the copy slots were off, and the check of **Show hidden shaders** failed.

## 1.1.0: copy slots

Version 1.1.0 was checked in the game with its DLL in the same way: a test plugin made MaterialEditor edits through MaterialEditor's own API, then right- and left-clicked MaterialEditor's **Copy Edits**, **Copy Material** and **Paste Edits** buttons and the slot menu with pointer events, and read the result back from MaterialEditor and from the material.

| Game | Where | MaterialEditor | BepInEx | Checks |
| --- | --- | --- | --- | --- |
| KK | CharaStudio: body to body of two Studio characters, and between two Studio items | 3.12 | 5.4.23 | 105 passed, 0 failed |
| KK | CharaStudio: the 1.0.0 shader list checks again (menus now English only) | 3.12 | 5.4.23 | 171 passed, 0 failed |
| KK | Main game character maker: shader list checks, then the slots from the body to the face | 3.12 | 5.4.23 | 165 passed, 0 failed |
| KKS | CharaStudio: shader list checks, then the slots between two characters and two items | 3.1.17 | 5.4.19 | 262 passed, 0 failed |

Checked for the slots:

- Right-click **Copy Edits** and right-click **Copy Material** open the slot menu, with the material's name, the number of values and the number of texture edits left out. **Copy Material**'s own action (a material copy) does not run.
- A slot keeps the material's float and color edits with their values, and no texture entry.
- Right-click **Paste Edits**, also while MaterialEditor has it disabled (empty clipboard): filled slots are offered, empty ones listed as empty. Pasting sets the float and the color on the other material, in MaterialEditor's data and on the material, and makes no texture edit: the other material's MainTex image, offset and scale stay as they were.
- MaterialEditor's own clipboard is the same before and after a slot copy or paste, empty or filled; MaterialEditor's own Copy Edits / Paste Edits (left click) still copy and paste the texture edits.
- A material without edits: the menu says so and offers no slot. A filled slot is shown as replaced. A click outside the menu closes it.
- The slots are kept from one character to another and from characters to items.
- The menus (the slot menus and the shader list menu) are in English with Windows in Japanese; **Copy slots** off: no menu; on again: the menu is back.
- No warning or error from the plugin in the BepInEx log.

## 1.0.0: shader list

Release 1.0.0 was checked in the game with the release DLL, driven by a test plugin through real pointer events on MaterialEditor's own UI (right- and left-clicks on the list entries and menu buttons). Each run started from an empty plugin config unless noted.

| Game | Where | MaterialEditor | BepInEx | Checks |
| --- | --- | --- | --- | --- |
| KK | CharaStudio: a Studio item and a Studio character | 3.12 | 5.4.23 | 182 passed, 0 failed |
| KK | CharaStudio, restarted with the saved config | 3.12 | 5.4.23 | 5 passed, 0 failed |
| KK | Main game character maker (`Koikatu.exe`) | 3.12 | 5.4.23 | 114 passed, 0 failed |
| KKS | CharaStudio: a Studio item and a Studio character | 3.1.17 | 5.4.19 | 161 passed, 0 failed |

Shaders registered by a mod (15 of them) were used as the ones to hide; MaterialEditor's dropdown had 81 entries in KK and 57 in KKS.

## What was checked

- With nothing set, the dropdown is exactly MaterialEditor's list, in its order.
- A right-click opens the menu and selects nothing; a right-click on a menu button does nothing.
- **Hide**: saved to the config file, marked × and greyed while open, left out after reopening. The row's current shader stays listed even when hidden.
- **Favorite**: saved, marked ★, listed right after Reset in MaterialEditor's order.
- After reordering, the dropdown's caption and selected entry are still the row's current shader.
- Choosing entries after reordering: the clicked shader is the one MaterialEditor applies, including the entry that moved onto the current shader's old position (the case a stale selected index would break). Reset still works.
- **Show hidden shaders** from Reset (also when everything is hidden): the list reopens with the hidden shaders, **Unhide** brings one back, **Stop showing** hides the rest again.
- **Enabled** off: MaterialEditor's full list in its own order and no right-click menu; on again: the lists apply.
- The lists apply to every material row: a Studio item, a Studio character and the maker's character.
- The menu in English and in Japanese (following Windows).
- MaterialEditor's search box in the dropdown works with the arranged list.
- After a restart the favorites and hidden shaders are read from the config file.
- No warning or error from the plugin in the BepInEx log, and no "targets a wrong version of BepInEx" warning with BepInEx 5.4.19.

## Not tested

- MaterialEditor versions other than 3.12 and 5.0 (KK) and 3.1.17 (KKS). In the public source, every version from 2.6 (KK_Plugins v190) to 4.1 (v273.1) has the members the copy slots need, under the same names as 3.12. Versions before 2.6 do not; the slots are not offered there.
- MaterialEditor 5.0 in KKS.
- Copy slots on clothes, hair and accessories (only bodies, a face and Studio items were checked; MaterialEditor's Copy Edits / Paste Edits work the same way for them), and on a Projector material.
- KKS main game character maker, Koikatsu Party, VR.
- Other plugins that change MaterialEditor's dropdowns.
