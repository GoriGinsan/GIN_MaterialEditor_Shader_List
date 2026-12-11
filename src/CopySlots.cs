// Parameter copy slots for MaterialEditor's material rows.
//
// Right-click "Copy Edits" (or "Copy Material") on a material to keep its edits in
// one of three slots; right-click "Paste Edits" on any material, of the same or
// another character or item, to paste a slot. It is MaterialEditor's own
// Copy Edits / Paste Edits with one difference: texture edits (the image, offset
// and scale of MainTex and every other texture property) are left out. Shader,
// render queue, colors, floats and keywords are copied.
//
// How, without a reference to MaterialEditor:
// - The buttons are found when MaterialEditor binds a row: a postfix on
//   MaterialEditorAPI.ListEntry.SetItem, looked up by name after every plugin has
//   loaded. When MaterialEditor or any of these members is missing, the slots are
//   not offered and nothing else changes.
// - Copy: press the row's own Copy Edits (its onClick), take what MaterialEditor
//   put in MaterialEditorPluginBase.CopyData, then put MaterialEditor's clipboard
//   back as it was. Paste: put the slot in CopyData with an empty texture list,
//   press the row's own Paste Edits, then put the clipboard back. MaterialEditor
//   does the copying, the applying and the saving to the card or scene, and its
//   normal clipboard (left-click Copy Edits / Paste Edits) is not touched.
// - The slots live in memory until the game is closed. Nothing is written to
//   cards, scenes or files.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GIN.MaterialEditorShaderList
{
    internal static class CopySlots
    {
        internal const int Count = 3;
        private const string MaterialEditorGuid = "com.deathweasel.bepinex.materialeditor";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal class Slot
        {
            public string Material;
            public int Values;      // entries copied
            public int Textures;    // texture entries left out
            public Dictionary<string, IList> Lists = new Dictionary<string, IList>(); // by CopyContainer field name, textures left out
        }

        internal static readonly Slot[] Slots = new Slot[Count];

        private static ConfigEntry<bool> _enabled;
        private static FieldInfo _copyData;          // MaterialEditorPluginBase.CopyData (static)
        private static FieldInfo _copyButton;        // ListEntry.MaterialCopyButton  ("Copy Edits")
        private static FieldInfo _pasteButton;       // ListEntry.MaterialPasteButton ("Paste Edits")
        private static FieldInfo _copyMaterialButton;// ListEntry.MaterialCopyRemove  ("Copy Material" / "Remove Material")
        private static FieldInfo _materialText;      // ListEntry.MaterialText (optional)
        private static FieldInfo _currentItem;       // ListEntry._currentItem (optional)
        private static Type _entryType;              // MaterialEditorAPI.ListEntry
        private static bool _ready;
        private static bool _warned;

        internal static bool Ready { get { return _ready && _enabled != null && _enabled.Value; } }

        internal static void Setup(ConfigEntry<bool> enabled, Harmony harmony)
        {
            _enabled = enabled;
            try
            {
                Assembly me = MaterialEditorAssembly();
                if (me == null)
                {
                    ShaderListPlugin.Log.LogInfo("MaterialEditor not found; copy slots are off.");
                    return;
                }
                Type entry = me.GetType("MaterialEditorAPI.ListEntry");
                Type pluginBase = me.GetType("MaterialEditorAPI.MaterialEditorPluginBase");
                MethodInfo setItem = entry != null ? entry.GetMethod("SetItem", Any) : null;
                _copyData = pluginBase != null ? pluginBase.GetField("CopyData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) : null;
                _copyButton = entry != null ? entry.GetField("MaterialCopyButton", Any) : null;
                _pasteButton = entry != null ? entry.GetField("MaterialPasteButton", Any) : null;
                _copyMaterialButton = entry != null ? entry.GetField("MaterialCopyRemove", Any) : null;
                _materialText = entry != null ? entry.GetField("MaterialText", Any) : null;
                _currentItem = entry != null ? entry.GetField("_currentItem", Any) : null;
                _entryType = entry;
                if (setItem == null || _copyData == null || _copyButton == null || _pasteButton == null)
                {
                    ShaderListPlugin.Log.LogWarning("MaterialEditor's Copy Edits / Paste Edits not found in this version; copy slots are off.");
                    return;
                }
                harmony.Patch(setItem, null, new HarmonyMethod(typeof(CopySlots).GetMethod("SetItemPostfix", Any)), null, null, null);
                _ready = true;
            }
            catch (Exception e)
            {
                ShaderListPlugin.Log.LogWarning("Copy slots are off: " + e);
            }
        }

        private static Assembly MaterialEditorAssembly()
        {
            PluginInfo info;
            if (Chainloader.PluginInfos.TryGetValue(MaterialEditorGuid, out info) && info != null && info.Instance != null)
                return info.Instance.GetType().Assembly;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetType("MaterialEditorAPI.ListEntry") != null) return assembly;
            return null;
        }

        // MaterialEditor reuses its row objects and makes new ones by copying a row, which copies
        // the handler but not its row reference; so the reference is set again at every bind.
        private static void SetItemPostfix(object __instance)
        {
            try
            {
                Attach(__instance, _copyButton, false);
                Attach(__instance, _copyMaterialButton, false);
                Attach(__instance, _pasteButton, true);
            }
            catch (Exception e) { Warn(e); }
        }

        private static void Attach(object entry, FieldInfo field, bool paste)
        {
            if (field == null) return;
            Button button = field.GetValue(entry) as Button;
            if (button == null) return;
            CopySlotButton handler = button.GetComponent<CopySlotButton>();
            if (handler == null) handler = button.gameObject.AddComponent<CopySlotButton>();
            handler.Entry = entry;
            handler.Paste = paste;
        }

        internal static void Warn(Exception e)
        {
            if (_warned) return;
            _warned = true;
            ShaderListPlugin.Log.LogWarning("Copy slots: " + e);
        }

        private static string MaterialName(object entry)
        {
            Text text = _materialText != null ? _materialText.GetValue(entry) as Text : null;
            return text != null && !string.IsNullOrEmpty(text.text) ? text.text : "?";
        }

        private static object CurrentItem(object entry)
        {
            return _currentItem != null ? _currentItem.GetValue(entry) : null;
        }

        internal static void OpenMenu(CopySlotButton source, PointerEventData eventData)
        {
            if (!Ready) return;
            if (source.Entry == null && _entryType != null) source.Entry = source.GetComponentInParent(_entryType);
            if (source.Entry == null) return;
            if (source.Paste) PasteMenu(source, eventData);
            else CopyMenu(source, eventData);
        }

        // Copy: MaterialEditor's Copy Edits runs at the right-click, so the menu can say what was found.
        private static void CopyMenu(CopySlotButton source, PointerEventData eventData)
        {
            object entry = source.Entry;
            Button copy = _copyButton.GetValue(entry) as Button;
            if (copy == null) return;
            Slot taken = Take(copy, MaterialName(entry));

            CopySlotsMenu menu = CopySlotsMenu.Open(source, eventData);
            if (menu == null) return;
            menu.Title("Copy to a slot (no textures): " + taken.Material);
            if (taken.Values == 0)
            {
                menu.Title(taken.Textures > 0 ? "No edits other than textures" : "No MaterialEditor edits on this material");
            }
            else
            {
                string found = Values(taken.Values);
                if (taken.Textures > 0) found += " (" + taken.Textures + " texture " + (taken.Textures == 1 ? "edit" : "edits") + " left out)";
                menu.Title(found);
                for (int i = 0; i < Count; i++)
                {
                    int n = i;
                    string line = "Put in slot " + (n + 1) + (Slots[n] == null ? " (empty)" : " (replaces " + Describe(Slots[n]) + ")");
                    menu.Item(line, delegate
                    {
                        Slots[n] = taken;
                        menu.Close();
                        ShaderListPlugin.Log.LogMessage("Copied to slot " + (n + 1) + ": " + Describe(taken));
                    });
                }
            }
            menu.Place();
        }

        private static void PasteMenu(CopySlotButton source, PointerEventData eventData)
        {
            object entry = source.Entry;
            Button paste = _pasteButton.GetValue(entry) as Button;
            if (paste == null) return;
            object item = CurrentItem(entry);
            string material = MaterialName(entry);

            CopySlotsMenu menu = CopySlotsMenu.Open(source, eventData);
            if (menu == null) return;
            menu.Title("Paste a slot (textures unchanged): " + material);
            for (int i = 0; i < Count; i++)
            {
                int n = i;
                if (Slots[n] == null)
                {
                    menu.Title("Slot " + (n + 1) + ": empty");
                    continue;
                }
                menu.Item("Slot " + (n + 1) + ": " + Describe(Slots[n]), delegate
                {
                    menu.Close();
                    // The row must still show the material it showed at the right-click.
                    if (paste == null || CurrentItem(entry) != item) return;
                    try { Put(paste, Slots[n]); }
                    catch (Exception e) { Warn(e); }
                });
            }
            menu.Place();
        }

        private static string Describe(Slot slot)
        {
            string name = slot.Material;
            if (name.Length > 40) name = name.Substring(0, 39) + "...";
            return name + ", " + Values(slot.Values);
        }

        private static string Values(int count)
        {
            return count + (count == 1 ? " value" : " values");
        }

        private static bool IsTexture(FieldInfo field)
        {
            return field.Name.IndexOf("Texture", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Runs MaterialEditor's Copy Edits for the row and returns its result without textures;
        // MaterialEditor's clipboard is left as it was.
        internal static Slot Take(Button copy, string material)
        {
            object before = _copyData.GetValue(null);
            Dictionary<FieldInfo, IList> saved = Snapshot(before);
            Slot slot = new Slot();
            slot.Material = material;
            try
            {
                copy.onClick.Invoke();
                foreach (KeyValuePair<FieldInfo, IList> pair in Snapshot(_copyData.GetValue(null)))
                {
                    if (IsTexture(pair.Key)) { slot.Textures += pair.Value.Count; continue; }
                    slot.Lists[pair.Key.Name] = pair.Value;
                    slot.Values += pair.Value.Count;
                }
            }
            finally { Restore(before, saved); }
            return slot;
        }

        // Runs MaterialEditor's Paste Edits for the row with the slot as the clipboard (no textures);
        // MaterialEditor's clipboard is left as it was.
        internal static void Put(Button paste, Slot slot)
        {
            object container = _copyData.GetValue(null);
            Dictionary<FieldInfo, IList> saved = Snapshot(container);
            try
            {
                foreach (FieldInfo field in saved.Keys)
                {
                    IList from = null;
                    if (!IsTexture(field)) slot.Lists.TryGetValue(field.Name, out from);
                    field.SetValue(container, Copy(field.FieldType, from));
                }
                paste.onClick.Invoke();
            }
            finally { Restore(container, saved); }
        }

        // Copies of every list in MaterialEditor's CopyContainer (the entries themselves are never changed after a copy).
        private static Dictionary<FieldInfo, IList> Snapshot(object container)
        {
            Dictionary<FieldInfo, IList> lists = new Dictionary<FieldInfo, IList>();
            if (container == null) return lists;
            foreach (FieldInfo field in container.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (typeof(IList).IsAssignableFrom(field.FieldType))
                    lists[field] = Copy(field.FieldType, field.GetValue(container) as IList);
            return lists;
        }

        private static IList Copy(Type type, IList from)
        {
            IList list = (IList)Activator.CreateInstance(type);
            if (from != null)
                foreach (object entry in from) list.Add(entry);
            return list;
        }

        private static void Restore(object container, Dictionary<FieldInfo, IList> saved)
        {
            if (container == null) return;
            if (_copyData.GetValue(null) != container) _copyData.SetValue(null, container);
            foreach (KeyValuePair<FieldInfo, IList> pair in saved) pair.Key.SetValue(container, pair.Value);
        }
    }

    // On MaterialEditor's Copy Edits, Copy Material and Paste Edits buttons. Unity's Button
    // ignores the right button, and this ignores the others, so left clicks are MaterialEditor's.
    // It also gets clicks while MaterialEditor has disabled Paste Edits (an empty clipboard).
    internal class CopySlotButton : MonoBehaviour, IPointerClickHandler
    {
        public object Entry;
        public bool Paste;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Right) return;
            try { CopySlots.OpenMenu(this, eventData); }
            catch (Exception e) { CopySlots.Warn(e); }
        }
    }

    // The slot menu over MaterialEditor's window. It covers the window's canvas with a clear
    // layer, so a click anywhere outside the menu only closes it.
    internal class CopySlotsMenu : MonoBehaviour, IPointerClickHandler
    {
        internal const string Name = "GIN Copy Slots Menu";
        internal static CopySlotsMenu Current;

        private Component _source;
        private Text _style;
        private GameObject _panel;
        private Vector2 _screen;
        private Camera _camera;

        internal static CopySlotsMenu Open(Component source, PointerEventData eventData)
        {
            if (Current != null) Current.Close();
            Canvas canvas = source.GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            Canvas root = canvas.rootCanvas;

            GameObject layer = new GameObject(Name, typeof(RectTransform));
            RectTransform rect = (RectTransform)layer.transform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.SetAsLastSibling();
            Image clear = layer.AddComponent<Image>();
            clear.color = new Color(0f, 0f, 0f, 0f);

            CopySlotsMenu menu = layer.AddComponent<CopySlotsMenu>();
            menu._source = source;
            menu._style = source.GetComponentInChildren<Text>();
            menu._screen = eventData.position;
            menu._camera = eventData.pressEventCamera;
            menu._panel = PopupMenu.Panel("Menu", rect);
            menu._panel.AddComponent<ClickSink>();
            Current = menu;
            return menu;
        }

        internal void Title(string text) { PopupMenu.AddLine(_panel, _style, text, null, PopupMenu.TitleColor); }
        internal void Item(string text, UnityAction action) { PopupMenu.AddLine(_panel, _style, text, action, Color.white); }
        internal void Place() { PopupMenu.Place((RectTransform)_panel.transform, (RectTransform)transform, _screen, _camera); }

        public void OnPointerClick(PointerEventData eventData) { Close(); }

        private void Update()
        {
            // MaterialEditor's window was closed or the row went away.
            if (_source == null || !_source.gameObject.activeInHierarchy) Close();
        }

        internal void Close()
        {
            if (Current == this) Current = null;
            if (this != null) Destroy(gameObject);
        }
    }

    // Clicks on the menu's text lines stay in the menu instead of closing it.
    internal class ClickSink : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData) { }
    }
}
