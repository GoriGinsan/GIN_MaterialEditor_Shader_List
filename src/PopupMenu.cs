// The small right-click menus of GIN MaterialEditor Shader List: a dark panel of
// lines, as wide as its longest line, opened at the pointer. The menus are in English.
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GIN.MaterialEditorShaderList
{
    internal static class PopupMenu
    {
        internal static readonly Color TitleColor = new Color(0.75f, 0.75f, 0.75f, 1f);

        internal static GameObject Panel(string name, Transform parent)
        {
            GameObject menu = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)menu.transform;
            rect.SetParent(parent, false);
            rect.SetAsLastSibling();

            Image background = menu.AddComponent<Image>();
            background.color = new Color(0.1f, 0.1f, 0.12f, 0.97f);
            VerticalLayoutGroup layout = menu.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.spacing = 2f;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            ContentSizeFitter fitter = menu.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return menu;
        }

        // A line of the menu: a button when action is given, otherwise plain text.
        internal static void AddLine(GameObject menu, Text style, string text, UnityAction action, Color color)
        {
            GameObject line = new GameObject(action == null ? "Title" : "Button", typeof(RectTransform));
            line.transform.SetParent(menu.transform, false);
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

        // Open at the pointer, growing away from the nearest screen edges.
        internal static void Place(RectTransform rect, RectTransform parent, Vector2 screen, Camera camera)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, camera, out local);
            rect.anchorMin = rect.anchorMax = parent.pivot;
            rect.pivot = new Vector2(screen.x > Screen.width * 0.6f ? 1f : 0f, screen.y < Screen.height * 0.4f ? 0f : 1f);
            rect.anchoredPosition = local;
        }
    }
}
