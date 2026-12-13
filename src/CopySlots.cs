// Parameter copy slots for MaterialEditor's material rows.
//
// Right-click "Copy Edits" (or "Copy Material") on a material to keep its edits in
// one of three slots; right-click "Paste Edits" on any material, of the same or
// another character or item, to paste a slot. It is MaterialEditor's own
// Copy Edits / Paste Edits with one difference: texture edits (the image, offset
// and scale of MainTex and every other texture property, and cubemaps) are left
// out. Shader, render queue, colors, floats, keywords and vectors are copied.
//
// How, without a reference to MaterialEditor:
// - The buttons are found when MaterialEditor binds a row: a postfix on
//   MaterialEditorAPI.ListEntry.SetItem (MaterialEditor up to 4.x) or
//   MaterialEditorAPI.RowBinder.Bind (MaterialEditor 5), looked up by name after
//   every plugin has loaded. When MaterialEditor or any of these members is
//   missing, the slots are not offered and nothing else changes.
// - MaterialEditor 5 calls the buttons "Copy", "Paste" and "Duplicate".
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
        private static FieldInfo _copyData; // MaterialEditorPluginBase.CopyData (static)
        private static RowLayout _rows;
        private static bool _ready;
        private static bool _warned;

        internal static bool Ready { get { return _ready && _enabled != null && _enabled.Value; } }

        // Where a MaterialEditor row keeps its material controls.
        private class RowLayout
        {
            public Type Row;                 // the component on each row
            public MethodInfo Bind;          // shows an item in the row
            public MemberInfo CurrentItem;   // the item shown (optional)
            public MemberInfo[] Controls;    // from the row to the object holding the members below
            public MemberInfo CopyEdits;     // Button
            public MemberInfo PasteEdits;    // Button
            public MemberInfo CopyMaterial;  // Button, "Copy Material" / "Remove Material" (optional)
            public MemberInfo Name;          // Text with the material's name (optional)

            public bool Complete { get { return Bind != null && CopyEdits != null && PasteEdits != null; } }

            public object Get(object row, MemberInfo member)
            {
                object holder = row;
                for (int i = 0; i < Controls.Length && holder != null; i++) holder = Read(holder, Controls[i]);
                return holder != null ? Read(holder, member) : null;
            }

            public static object Read(object from, MemberInfo member)
            {
                FieldInfo field = member as FieldInfo;
                if (field != null) return field.GetValue(from);
                PropertyInfo property = member as PropertyInfo;
                return property != null ? property.GetValue(from, null) : null;
            }
        }

        // MaterialEditor up to 4.x: the row component holds the buttons itself.
        private static RowLayout ListEntryLayout(Assembly me)
        {
            Type row = me.GetType("MaterialEditorAPI.ListEntry");
            if (row == null) return null;
            RowLayout layout = new RowLayout();
            layout.Row = row;
            layout.Bind = row.GetMethod("SetItem", Any);
            layout.CurrentItem = row.GetField("_currentItem", Any);
            layout.Controls = new MemberInfo[0];
            layout.CopyEdits = row.GetField("MaterialCopyButton", Any);
            layout.PasteEdits = row.GetField("MaterialPasteButton", Any);
            layout.CopyMaterial = row.GetField("MaterialCopyRemove", Any);
            layout.Name = row.GetField("MaterialText", Any);
            return layout;
        }

        // MaterialEditor 5: RowBinder._controls.Material holds them.
        private static RowLayout RowBinderLayout(Assembly me)
        {
            Type row = me.GetType("MaterialEditorAPI.RowBinder");
            FieldInfo controls = row != null ? row.GetField("_controls", Any) : null;
            PropertyInfo material = controls != null ? controls.FieldType.GetProperty("Material", Any) : null;
            if (material == null) return null;
            Type holder = material.PropertyType;
            RowLayout layout = new RowLayout();
            layout.Row = row;
            layout.Bind = row.GetMethod("Bind", Any);
            layout.CurrentItem = row.GetField("_currentModel", Any);
            layout.Controls = new MemberInfo[] { controls, material };
            layout.CopyEdits = holder.GetProperty("CopyEditsButton", Any);
            layout.PasteEdits = holder.GetProperty("PasteEditsButton", Any);
            layout.CopyMaterial = holder.GetProperty("CopyOrRemoveButton", Any);
            layout.Name = holder.GetProperty("Name", Any);
            return layout;
        }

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
                Type pluginBase = me.GetType("MaterialEditorAPI.MaterialEditorPluginBase");
                _copyData = pluginBase != null ? pluginBase.GetField("CopyData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) : null;
                _rows = ListEntryLayout(me) ?? RowBinderLayout(me);
                if (_copyData == null || _rows == null || !_rows.Complete)
                {
                    ShaderListPlugin.Log.LogWarning("MaterialEditor's Copy Edits / Paste Edits not found in this version" + Version() + "; copy slots are off.");
                    return;
                }
                harmony.Patch(_rows.Bind, null, new HarmonyMethod(typeof(CopySlots).GetMethod("BindPostfix", Any)), null, null, null);
                _ready = true;
            }
            catch (Exception e)
            {
                ShaderListPlugin.Log.LogWarning("Copy slots are off: " + e);
            }
        }

        private static string Version()
        {
            PluginInfo info;
            return Chainloader.PluginInfos.TryGetValue(MaterialEditorGuid, out info) && info != null ? " (" + info.Metadata.Version + ")" : "";
        }

        private static Assembly MaterialEditorAssembly()
        {
            PluginInfo info;
            if (Chainloader.PluginInfos.TryGetValue(MaterialEditorGuid, out info) && info != null && info.Instance != null)
                return info.Instance.GetType().Assembly;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetType("MaterialEditorAPI.ListEntry") != null || assembly.GetType("MaterialEditorAPI.RowBinder") != null) return assembly;
            return null;
        }

        // MaterialEditor reuses its row objects and makes new ones by copying a row, which copies
        // the handler but not its row reference; so the reference is set again at every bind.
        private static void BindPostfix(object __instance)
        {
            try
            {
                Attach(__instance, _rows.CopyEdits, false);
                Attach(__instance, _rows.CopyMaterial, false);
                Attach(__instance, _rows.PasteEdits, true);
            }
            catch (Exception e) { Warn(e); }
        }

        private static void Attach(object entry, MemberInfo member, bool paste)
        {
            Button button = RowButton(entry, member);
            if (button == null) return;
            CopySlotButton handler = button.GetComponent<CopySlotButton>();
            if (handler == null) handler = button.gameObject.AddComponent<CopySlotButton>();
            handler.Entry = entry;
            handler.Paste = paste;
        }

        private static Button RowButton(object entry, MemberInfo member)
        {
            return member != null ? _rows.Get(entry, member) as Button : null;
        }

        internal static void Warn(Exception e)
        {
            if (_warned) return;
            _warned = true;
            ShaderListPlugin.Log.LogWarning("Copy slots: " + e);
        }

        private static string MaterialName(object entry)
        {
            Text text = _rows.Name != null ? _rows.Get(entry, _rows.Name) as Text : null;
            return text != null && !string.IsNullOrEmpty(text.text) ? text.text : "?";
        }

        private static object CurrentItem(object entry)
        {
            return _rows.CurrentItem != null ? RowLayout.Read(entry, _rows.CurrentItem) : null;
        }

        internal static void OpenMenu(CopySlotButton source, PointerEventData eventData)
        {
            if (!Ready) return;
            if (source.Entry == null) source.Entry = source.GetComponentInParent(_rows.Row);
            if (source.Entry == null) return;
            if (source.Paste) PasteMenu(source, eventData);
            else CopyMenu(source, eventData);
        }

        // Copy: MaterialEditor's Copy Edits runs at the right-click, so the menu can say what was found.
        private static void CopyMenu(CopySlotButton source, PointerEventData eventData)
        {
            object entry = source.Entry;
            Button copy = RowButton(entry, _rows.CopyEdits);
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
            Button paste = RowButton(entry, _rows.PasteEdits);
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

        // Images: MaterialTexturePropertyList, and MaterialCubemapPropertyList in MaterialEditor 5.
        private static bool IsTexture(FieldInfo field)
        {
            return field.Name.IndexOf("Texture", StringComparison.OrdinalIgnoreCase) >= 0
                || field.Name.IndexOf("Cubemap", StringComparison.OrdinalIgnoreCase) >= 0;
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
