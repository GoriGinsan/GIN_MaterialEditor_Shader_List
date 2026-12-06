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
// - The selected index is recalculated after reordering without raising
//   onValueChanged, so nothing is applied to any material by this plugin.
// - Nothing is saved to cards or scenes; the lists live in this plugin's config.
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
[assembly: AssemblyDescription("Hide or favorite shaders in MaterialEditor's shader dropdown (KK / KKS)")]
[assembly: AssemblyVersion(GIN.MaterialEditorShaderList.ShaderListPlugin.Version)]
[assembly: AssemblyFileVersion(GIN.MaterialEditorShaderList.ShaderListPlugin.Version)]

namespace GIN.MaterialEditorShaderList
{
    [BepInPlugin(GUID, PluginName, Version)]
    public class ShaderListPlugin : BaseUnityPlugin
    {
        public const string GUID = "local.kkworkshop.0a52b20541f5.gin-me-shader-list";
        public const string PluginName = "GIN MaterialEditor Shader List";
        public const string Version = "1.0.0";

        internal const string DropdownName = "ShaderDropdown";
        internal const string ResetOption = "Reset";
        private const char Separator = '|';

        internal static ShaderListPlugin Instance;
        internal static ManualLogSource Log;

        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<string> _hidden;
        private static ConfigEntry<string> _favorites;

        private static readonly HashSet<string> HiddenSet = new HashSet<string>();
        private static readonly HashSet<string> FavoriteSet = new HashSet<string>();
        private static bool _showHidden;

        private static readonly FieldInfo ValueField = typeof(Dropdown).GetField("m_Value", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ListField = typeof(Dropdown).GetField("m_Dropdown", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _warned;

        // The full list as MaterialEditor made it, and the list this plugin wrote last.
        private class State
        {
            public List<string> Full;
            public List<string> Written;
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

            if (ValueField == null)
                Logger.LogWarning("Dropdown.m_Value not found; the shader dropdown is left as it is.");
            Harmony.CreateAndPatchAll(typeof(Hooks), GUID);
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

            List<string> current = Texts(dropdown.options);
            State state;
            if (!States.TryGetValue(dropdown, out state) || !SameList(current, state.Written))
            {
                // First time, or MaterialEditor rebuilt the options: take them as the full list.
                state = new State();
                state.Full = current;
                States[dropdown] = state;
                if (States.Count > 64) ForgetDestroyed();
            }

            string selected = dropdown.captionText != null ? dropdown.captionText.text : null;
            if (string.IsNullOrEmpty(selected) && dropdown.value >= 0 && dropdown.value < current.Count)
                selected = current[dropdown.value];

            List<string> wanted = Arrange(state.Full, selected);
            state.Written = wanted;
            if (!SameList(current, wanted))
            {
                // The options setter rewrites the caption from the old index; MaterialEditor's caption is kept.
                string caption = dropdown.captionText != null ? dropdown.captionText.text : null;
                List<Dropdown.OptionData> options = new List<Dropdown.OptionData>(wanted.Count);
                for (int i = 0; i < wanted.Count; i++) options.Add(new Dropdown.OptionData(wanted[i]));
                dropdown.options = options;
                if (caption != null) dropdown.captionText.text = caption;
            }
            // MaterialEditor's own rule: the shader's index, or 0 ("Reset") when it is not listed.
            int index = selected != null ? wanted.IndexOf(selected) : -1;
            ValueField.SetValue(dropdown, index < 0 ? 0 : index);
        }

        private static List<string> Arrange(List<string> full, string selected)
        {
            List<string> result = new List<string>(full.Count);
            if (full.Count == 0) return result;
            result.Add(full[0]); // "Reset" stays first
            bool on = _enabled.Value;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 1; i < full.Count; i++)
                {
                    string name = full[i];
                    bool favorite = on && FavoriteSet.Contains(name);
                    if (favorite != (pass == 0)) continue;
                    if (on && !_showHidden && HiddenSet.Contains(name) && name != selected) continue;
                    result.Add(name);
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

        private static List<string> Texts(List<Dropdown.OptionData> options)
        {
            List<string> texts = new List<string>(options.Count);
            for (int i = 0; i < options.Count; i++) texts.Add(options[i].text);
            return texts;
        }

        private static bool SameList(List<string> a, List<string> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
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

        // Menu language: null follows Windows (Japanese or English). Set only by
        // the verification harness, to take screenshots in both languages.
        internal static bool? LanguageOverride = null;

        private Dropdown _dropdown;
        private GameObject _menu;
        private readonly Dictionary<Text, Color> _labelColors = new Dictionary<Text, Color>();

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
                if (click.Label != null) _labelColors[click.Label] = click.Label.color;
                Mark(click);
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
        }

        public void OpenMenu(ShaderItemClick click, PointerEventData eventData)
        {
            CloseMenu();
            _menu = new GameObject("GIN Shader List Menu", typeof(RectTransform));
            RectTransform rect = (RectTransform)_menu.transform;
            rect.SetParent(transform, false);
            rect.SetAsLastSibling();

            Image background = _menu.AddComponent<Image>();
            background.color = new Color(0.1f, 0.1f, 0.12f, 0.97f);
            VerticalLayoutGroup layout = _menu.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.spacing = 2f;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            ContentSizeFitter fitter = _menu.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Text style = click.Label;
            bool japanese = LanguageOverride.HasValue ? LanguageOverride.Value : Application.systemLanguage == SystemLanguage.Japanese;
            string shader = click.Shader;
            if (!click.IsReset)
            {
                AddLine(style, shader, null, new Color(0.75f, 0.75f, 0.75f, 1f));
                bool favorite = ShaderListPlugin.IsFavorite(shader);
                AddLine(style, favorite ? (japanese ? "お気に入りから外す" : "Remove from favorites") : (japanese ? "お気に入りに追加" : "Add to favorites"),
                    delegate { ShaderListPlugin.SetFavorite(shader, !favorite); Mark(click); CloseMenu(); }, Color.white);
                bool hidden = ShaderListPlugin.IsHidden(shader);
                AddLine(style, hidden ? (japanese ? "隠すのをやめる" : "Unhide") : (japanese ? "一覧から隠す" : "Hide from this list"),
                    delegate { ShaderListPlugin.SetHidden(shader, !hidden); Mark(click); CloseMenu(); }, Color.white);
            }
            string show;
            if (ShaderListPlugin.ShowingHidden) show = japanese ? "隠したシェーダーを再び隠す" : "Stop showing hidden shaders";
            else show = (japanese ? "隠したシェーダーを表示（" : "Show hidden shaders (") + ShaderListPlugin.HiddenCount + (japanese ? "）" : ")");
            Dropdown dropdown = _dropdown;
            AddLine(style, show, delegate { CloseMenu(); ShaderListPlugin.ToggleShowHidden(dropdown); }, Color.white);

            // Open at the pointer, growing away from the nearest screen edges.
            Vector2 local;
            RectTransform parent = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out local);
            rect.anchorMin = rect.anchorMax = parent.pivot;
            rect.pivot = new Vector2(eventData.position.x > Screen.width * 0.6f ? 1f : 0f, eventData.position.y < Screen.height * 0.4f ? 0f : 1f);
            rect.anchoredPosition = local;
        }

        private void AddLine(Text style, string text, UnityEngine.Events.UnityAction action, Color color)
        {
            GameObject line = new GameObject(action == null ? "Title" : "Button", typeof(RectTransform));
            line.transform.SetParent(_menu.transform, false);
            LayoutElement element = line.AddComponent<LayoutElement>();
            float height = style != null ? Mathf.Max(20f, style.fontSize + 8f) : 22f;
            element.minHeight = height;
            element.preferredHeight = height;
            element.minWidth = 200f;
            if (action != null)
            {
                Image image = line.AddComponent<Image>();
                image.color = new Color(0.22f, 0.22f, 0.26f, 1f);
                Button button = line.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(action);
            }

            GameObject label = new GameObject("Text", typeof(RectTransform));
            label.transform.SetParent(line.transform, false);
            RectTransform labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(6f, 0f);
            labelRect.offsetMax = new Vector2(-6f, 0f);
            Text t = label.AddComponent<Text>();
            if (style != null)
            {
                t.font = style.font;
                t.fontSize = style.fontSize;
            }
            else t.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.color = color;
            t.raycastTarget = false;
            t.text = text;
            // The menu is as wide as its longest line.
            element.preferredWidth = Mathf.Max(200f, t.preferredWidth + 16f);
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

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Right || Decorator == null) return;
            try { Decorator.OpenMenu(this, eventData); }
            catch (Exception e) { ShaderListPlugin.Warn(e); }
        }
    }
}
