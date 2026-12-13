// GIN MaterialEditor Shader List
//
// Lets the user tidy MaterialEditor's shader dropdown: right-click a shader in
// the open list to add it to the favorites (moved to the top) or to hide it.
// Hidden shaders can be shown again from the same right-click menu (right-click
// "Reset" works even when everything else is hidden), or by editing the lists
// in the plugin settings (F1).
//
// Design, to stay small and survive MaterialEditor updates:
// - No reference to MaterialEditor. The only hook is a prefix/postfix on
//   UnityEngine.UI.Dropdown.Show, and it does nothing unless the dropdown is
//   named "ShaderDropdown" and its first option is "Reset" (MaterialEditor's
//   shader dropdown, KK and KKS).
// - Option texts are never changed. MaterialEditor maps the chosen entry back to
//   a shader by its text (OptionText / OptionIndex), so removing and reordering
//   entries is safe. Marks (star, cross) are drawn on the shown labels only.
// - The entries stay MaterialEditor's own objects. MaterialEditor 5 adds one entry
//   to the dropdown while a row shows a shader that is not listed (such as a hidden
//   one) and takes it out again by reference; only that entry is added to or
//   removed from the full list then.
// - The selected index is recalculated after reordering without raising
//   onValueChanged, so nothing is applied to any material by this plugin.
// - Nothing is saved to cards or scenes; the lists live in this plugin's config.
//
// It also keeps three parameter copy slots for MaterialEditor's material rows
// (right-click Copy Edits / Copy Material / Paste Edits); see CopySlots.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[assembly: AssemblyTitle(GIN.MaterialEditorShaderList.ShaderListPlugin.PluginName)]
[assembly: AssemblyProduct(GIN.MaterialEditorShaderList.ShaderListPlugin.PluginName)]
[assembly: AssemblyDescription("Hide or favorite shaders in MaterialEditor's shader dropdown, and copy material parameters without textures to three slots (KK / KKS)")]
[assembly: AssemblyVersion(GIN.MaterialEditorShaderList.ShaderListPlugin.Version)]
[assembly: AssemblyFileVersion(GIN.MaterialEditorShaderList.ShaderListPlugin.Version)]

namespace GIN.MaterialEditorShaderList
{
    [BepInPlugin(GUID, PluginName, Version)]
    public class ShaderListPlugin : BaseUnityPlugin
    {
        public const string GUID = "local.kkworkshop.0a52b20541f5.gin-me-shader-list";
        public const string PluginName = "GIN MaterialEditor Shader List";
        public const string Version = "1.2.0";

        internal const string DropdownName = "ShaderDropdown";
        internal const string ResetOption = "Reset";
        private const char Separator = '|';

        internal static ShaderListPlugin Instance;
        internal static ManualLogSource Log;

        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<string> _hidden;
        private static ConfigEntry<string> _favorites;
        private static ConfigEntry<bool> _copySlots;

        private static readonly HashSet<string> HiddenSet = new HashSet<string>();
        private static readonly HashSet<string> FavoriteSet = new HashSet<string>();
        private static bool _showHidden;

        private static readonly FieldInfo ValueField = typeof(Dropdown).GetField("m_Value", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ListField = typeof(Dropdown).GetField("m_Dropdown", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _warned;

        // MaterialEditor's full list, and the list this plugin wrote last.
        private class State
        {
            public List<Dropdown.OptionData> Full;
            public List<Dropdown.OptionData> Written;
        }
        private static readonly Dictionary<Dropdown, State> States = new Dictionary<Dropdown, State>();

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            _enabled = Config.Bind("General", "Enabled", true,
                "Apply the favorites and hidden shaders to MaterialEditor's shader dropdown. Turn off to see the full list.");
            _favorites = Config.Bind("Lists", "Favorite shaders", "",
                "Shader names shown at the top of the shader dropdown, separated by |. Right-click a shader in the dropdown to change this.");
            _hidden = Config.Bind("Lists", "Hidden shaders", "",
                "Shader names left out of the shader dropdown, separated by |. Right-click a shader in the dropdown to change this. Clear it to show every shader again.");
            ReadList(_favorites.Value, FavoriteSet);
            ReadList(_hidden.Value, HiddenSet);
            _favorites.SettingChanged += delegate { ReadList(_favorites.Value, FavoriteSet); };
            _hidden.SettingChanged += delegate { ReadList(_hidden.Value, HiddenSet); };

            _copySlots = Config.Bind("General", "Copy slots", true,
                "Right-click Copy Edits or Copy Material on a material in MaterialEditor to keep its edits in one of 3 slots, and right-click Paste Edits to paste a slot. " +
                "The same as MaterialEditor's Copy Edits / Paste Edits, except that textures (image, offset and scale) are left out. Slots are kept until the game is closed.");

            if (ValueField == null)
                Logger.LogWarning("Dropdown.m_Value not found; the shader dropdown is left as it is.");
            Harmony.CreateAndPatchAll(typeof(Hooks), GUID);
        }

        // MaterialEditor is looked up after every plugin has been loaded, whatever the load order.
        private void Start()
        {
            CopySlots.Setup(_copySlots, new Harmony(GUID + ".copyslots"));
        }

        private static void ReadList(string value, HashSet<string> set)
        {
            set.Clear();
            if (string.IsNullOrEmpty(value)) return;
            foreach (string part in value.Split(Separator))
            {
                string name = part.Trim();
                if (name.Length > 0) set.Add(name);
            }
        }

        private static string WriteList(HashSet<string> set)
        {
            List<string> names = new List<string>(set);
            names.Sort(StringComparer.Ordinal);
            return string.Join(" " + Separator + " ", names.ToArray());
        }

        internal static bool IsFavorite(string shader) { return FavoriteSet.Contains(shader); }
        internal static bool IsHidden(string shader) { return HiddenSet.Contains(shader); }
        internal static bool ShowingHidden { get { return _showHidden; } }
        internal static int HiddenCount { get { return HiddenSet.Count; } }

        internal static void SetFavorite(string shader, bool on)
        {
            if (on) FavoriteSet.Add(shader); else FavoriteSet.Remove(shader);
            _favorites.Value = WriteList(FavoriteSet);
        }

        internal static void SetHidden(string shader, bool on)
        {
            if (on) HiddenSet.Add(shader); else HiddenSet.Remove(shader);
            _hidden.Value = WriteList(HiddenSet);
        }

        internal static void ToggleShowHidden(Dropdown dropdown)
        {
            _showHidden = !_showHidden;
            if (dropdown == null) return;
            dropdown.Hide();
            Instance.StartCoroutine(Reopen(dropdown));
        }

        // Dropdown.Hide fades the list out and destroys it after 0.15 s; Show does nothing until then.
        private static IEnumerator Reopen(Dropdown dropdown)
        {
            float until = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                if (dropdown == null) yield break;
                if (OpenList(dropdown) == null) break;
            }
            if (dropdown != null && dropdown.isActiveAndEnabled) dropdown.Show();
        }

        internal static bool IsShaderDropdown(Dropdown dropdown)
        {
            if (dropdown == null || dropdown.name != DropdownName) return false;
            List<Dropdown.OptionData> options = dropdown.options;
            return options != null && options.Count > 0 && options[0].text == ResetOption;
        }

        internal static GameObject OpenList(Dropdown dropdown)
        {
            if (ListField != null)
            {
                GameObject list = ListField.GetValue(dropdown) as GameObject;
                return list;
            }
            Transform child = dropdown.transform.Find("Dropdown List");
            return child != null ? child.gameObject : null;
        }

        // Before the list is built: rewrite the options from the full list.
        internal static void BeforeShow(Dropdown dropdown)
        {
            if (ValueField == null) return;
            if (OpenList(dropdown) != null) return; // already open: Show does nothing, and the indices must not move

            List<Dropdown.OptionData> current = new List<Dropdown.OptionData>(dropdown.options);
            State state;
            if (States.TryGetValue(dropdown, out state) && state.Full[0] == current[0])
            {
                FollowChanges(state, current);
            }
            else
            {
                // First time, or the options were rebuilt: take them as the full list.
                state = new State();
                state.Full = new List<Dropdown.OptionData>(current);
                States[dropdown] = state;
                if (States.Count > 64) ForgetDestroyed();
            }

            string selected = SelectedShader(dropdown, current);
            List<Dropdown.OptionData> wanted = Arrange(state.Full, selected);
            state.Written = wanted;
            if (!SameList(current, wanted))
            {
                // The options setter rewrites the caption from the old index; MaterialEditor's caption is kept.
                string caption = dropdown.captionText != null ? dropdown.captionText.text : null;
                dropdown.options = new List<Dropdown.OptionData>(wanted);
                if (caption != null) dropdown.captionText.text = caption;
            }
            // MaterialEditor's own rule: the shader's index, or 0 ("Reset") when it is not listed.
            int index = selected != null ? IndexOfText(wanted, selected) : -1;
            ValueField.SetValue(dropdown, index < 0 ? 0 : index);
        }

        // Entries MaterialEditor added or removed since the last time, applied to the full list.
        private static void FollowChanges(State state, List<Dropdown.OptionData> current)
        {
            for (int i = 0; i < state.Written.Count; i++)
                if (!current.Contains(state.Written[i])) state.Full.Remove(state.Written[i]);
            for (int i = 0; i < current.Count; i++)
                if (!state.Full.Contains(current[i])) state.Full.Add(current[i]);
        }

        // The shader of the row. The caption has its name, also when the shader is not in the list; MaterialEditor 5
        // shortens a long name there ("..."), but always lists the shader and keeps the index on it.
        private static string SelectedShader(Dropdown dropdown, List<Dropdown.OptionData> current)
        {
            string caption = dropdown.captionText != null ? dropdown.captionText.text : null;
            if (!string.IsNullOrEmpty(caption) && IndexOfText(current, caption) >= 0) return caption;
            int value = dropdown.value;
            bool listed = value >= 0 && value < current.Count;
            if (listed && (value > 0 || string.IsNullOrEmpty(caption))) return current[value].text;
            return caption;
        }

        private static List<Dropdown.OptionData> Arrange(List<Dropdown.OptionData> full, string selected)
        {
            List<Dropdown.OptionData> result = new List<Dropdown.OptionData>(full.Count);
            result.Add(full[0]); // "Reset" stays first
            bool on = _enabled.Value;
            HashSet<string> listed = new HashSet<string>();
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 1; i < full.Count; i++)
                {
                    string name = full[i].text;
                    if (string.IsNullOrEmpty(name)) continue;
                    bool favorite = on && FavoriteSet.Contains(name);
                    if (favorite != (pass == 0)) continue;
                    if (on && !_showHidden && HiddenSet.Contains(name) && name != selected) continue;
                    if (listed.Add(name)) result.Add(full[i]); // MaterialEditor's extra entry may repeat a hidden shader
                }
            }
            return result;
        }

        // After the list is built: marks and the right-click menu.
        internal static void AfterShow(Dropdown dropdown)
        {
            if (!_enabled.Value) return;
            GameObject list = OpenList(dropdown);
            if (list == null || list.GetComponent<ShaderListDecorator>() != null) return;
            ShaderListDecorator decorator = list.AddComponent<ShaderListDecorator>();
            decorator.Setup(dropdown);
        }

        internal static void Warn(Exception e)
        {
            if (_warned) return;
            _warned = true;
            Log.LogWarning("Shader dropdown left as it is: " + e);
        }

        private static int IndexOfText(List<Dropdown.OptionData> options, string text)
        {
            for (int i = 0; i < options.Count; i++)
                if (options[i].text == text) return i;
            return -1;
        }

        private static bool SameList(List<Dropdown.OptionData> a, List<Dropdown.OptionData> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static void ForgetDestroyed()
        {
            List<Dropdown> gone = new List<Dropdown>();
            foreach (Dropdown key in States.Keys)
                if (key == null) gone.Add(key);
            for (int i = 0; i < gone.Count; i++) States.Remove(gone[i]);
        }
    }

    internal static class Hooks
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(Dropdown), "Show")]
        private static void ShowPrefix(Dropdown __instance)
        {
            try
            {
                if (ShaderListPlugin.IsShaderDropdown(__instance)) ShaderListPlugin.BeforeShow(__instance);
            }
            catch (Exception e) { ShaderListPlugin.Warn(e); }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Dropdown), "Show")]
        private static void ShowPostfix(Dropdown __instance)
        {
            try
            {
                if (ShaderListPlugin.IsShaderDropdown(__instance)) ShaderListPlugin.AfterShow(__instance);
            }
            catch (Exception e) { ShaderListPlugin.Warn(e); }
        }
    }

    // Lives on the open list ("Dropdown List") and is destroyed with it.
    internal class ShaderListDecorator : MonoBehaviour
    {
        private const string Star = "★ ";
        private const string Cross = "× ";
        private static readonly Color HiddenTint = new Color(1f, 1f, 1f, 0.4f);

        private Dropdown _dropdown;
        private GameObject _menu;
        private readonly Dictionary<Text, Color> _labelColors = new Dictionary<Text, Color>();
        private readonly List<ShaderItemClick> _marked = new List<ShaderItemClick>();

        public void Setup(Dropdown dropdown)
        {
            _dropdown = dropdown;
            string labelName = dropdown.itemText != null ? dropdown.itemText.name : null;
            // Each entry is a Toggle named "Item <index>: <text>" (Dropdown.DropdownItem is not public).
            Toggle[] toggles = GetComponentsInChildren<Toggle>(true);
            for (int i = 0; i < toggles.Length; i++)
            {
                GameObject item = toggles[i].gameObject;
                int index = IndexOf(item.name);
                if (index < 0 || index >= dropdown.options.Count) continue; // the inactive item template
                ShaderItemClick click = item.AddComponent<ShaderItemClick>();
                click.Decorator = this;
                click.Shader = dropdown.options[index].text;
                click.IsReset = index == 0;
                click.Label = FindLabel(item, labelName);
                if (click.Label == null || click.IsReset) continue;
                _labelColors[click.Label] = click.Label.color;
                _marked.Add(click);
                Mark(click);
            }
        }

        // MaterialEditor 5 colors the entries itself after the list is built: take its color as the normal one and mark again.
        private void LateUpdate()
        {
            for (int i = 0; i < _marked.Count; i++)
            {
                Text label = _marked[i].Label;
                if (label == null || label.color == _marked[i].LabelColor) continue;
                _labelColors[label] = label.color;
                Mark(_marked[i]);
            }
        }

        private static Text FindLabel(GameObject item, string labelName)
        {
            Text[] texts = item.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
                if (texts[i].name == labelName) return texts[i];
            return texts.Length > 0 ? texts[0] : null;
        }

        // Unity names the entries "Item <index>: <option text>".
        private static int IndexOf(string name)
        {
            if (!name.StartsWith("Item ")) return -1;
            int colon = name.IndexOf(':');
            string number = colon > 5 ? name.Substring(5, colon - 5) : name.Substring(5);
            try { return int.Parse(number); }
            catch (FormatException) { return -1; }
        }

        private void Mark(ShaderItemClick click)
        {
            Text label = click.Label;
            if (label == null || click.IsReset) return;
            string text = click.Shader;
            bool hidden = ShaderListPlugin.IsHidden(text);
            if (hidden) text = Cross + text;
            else if (ShaderListPlugin.IsFavorite(text)) text = Star + text;
            label.text = text;
            Color color;
            if (_labelColors.TryGetValue(label, out color))
                label.color = hidden ? color * HiddenTint : color;
            click.LabelColor = label.color;
        }

        public void OpenMenu(ShaderItemClick click, PointerEventData eventData)
        {
            CloseMenu();
            _menu = PopupMenu.Panel("GIN Shader List Menu", transform);
            RectTransform rect = (RectTransform)_menu.transform;

            Text style = click.Label;
            string shader = click.Shader;
            if (!click.IsReset)
            {
                AddLine(style, shader, null, PopupMenu.TitleColor);
                bool favorite = ShaderListPlugin.IsFavorite(shader);
                AddLine(style, favorite ? "Remove from favorites" : "Add to favorites",
                    delegate { ShaderListPlugin.SetFavorite(shader, !favorite); Mark(click); CloseMenu(); }, Color.white);
                bool hidden = ShaderListPlugin.IsHidden(shader);
                AddLine(style, hidden ? "Unhide" : "Hide from this list",
                    delegate { ShaderListPlugin.SetHidden(shader, !hidden); Mark(click); CloseMenu(); }, Color.white);
            }
            string show;
            if (ShaderListPlugin.ShowingHidden) show = "Stop showing hidden shaders";
            else show = "Show hidden shaders (" + ShaderListPlugin.HiddenCount + ")";
            Dropdown dropdown = _dropdown;
            AddLine(style, show, delegate { CloseMenu(); ShaderListPlugin.ToggleShowHidden(dropdown); }, Color.white);

            PopupMenu.Place(rect, (RectTransform)transform, eventData.position, eventData.pressEventCamera);
        }

        private void AddLine(Text style, string text, UnityEngine.Events.UnityAction action, Color color)
        {
            PopupMenu.AddLine(_menu, style, text, action, color);
        }

        public void CloseMenu()
        {
            if (_menu != null) Destroy(_menu);
            _menu = null;
        }
    }

    // On each entry of the open list. Left clicks stay with the entry's Toggle;
    // Unity's Toggle ignores the right button, so this does not select anything.
    internal class ShaderItemClick : MonoBehaviour, IPointerClickHandler
    {
        public ShaderListDecorator Decorator;
        public string Shader;
        public bool IsReset;
        public Text Label;
        public Color LabelColor; // as marked

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Right || Decorator == null) return;
            try { Decorator.OpenMenu(this, eventData); }
            catch (Exception e) { ShaderListPlugin.Warn(e); }
        }
    }
}
