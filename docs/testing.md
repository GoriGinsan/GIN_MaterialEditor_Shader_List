# Tested scope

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

- MaterialEditor versions other than 3.12 (KK) and 3.1.17 (KKS). The current MaterialEditor source builds the shader dropdown the same way (name `ShaderDropdown`, first entry `Reset`, shader chosen by the entry's name).
- KKS main game character maker, Koikatsu Party, VR.
- Other plugins that change MaterialEditor's dropdowns.
