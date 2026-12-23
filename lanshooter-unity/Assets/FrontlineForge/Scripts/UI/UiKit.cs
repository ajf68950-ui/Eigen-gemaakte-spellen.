using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FF
{
    /// <summary>
    /// Bouwstenen voor de menu's (uGUI in code, zoals ui_theme.gd): donkere
    /// panelen, warme accentkleur, knoppen, keuzes met pijltjes (werkt ook
    /// fijn met een controller) en tekstvelden.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Accent = new Color(0.93f, 0.62f, 0.24f);
        public static readonly Color AccentDark = new Color(0.55f, 0.33f, 0.1f);
        public static readonly Color PanelColor = new Color(0.06f, 0.065f, 0.07f, 0.86f);
        public static readonly Color ButtonColor = new Color(0.16f, 0.17f, 0.18f, 0.95f);
        public static readonly Color TextColor = new Color(0.93f, 0.92f, 0.88f);
        public static readonly Color Muted = new Color(0.65f, 0.65f, 0.62f);
        public static readonly Color Team1Color = new Color(0.35f, 0.62f, 0.95f);
        public static readonly Color Team2Color = new Color(0.95f, 0.42f, 0.32f);

        static Font _font;
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Color TeamColor(int team) => team == 0 ? Team1Color : team == 1 ? Team2Color : Muted;

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();   // muis, toetsenbord en controller in menu's
        }

        public static Canvas CreateCanvas(string name, int order)
        {
            EnsureEventSystem();
            var go = new GameObject(name);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name = "vlak") => Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        /// <summary>Vak in het midden met vaste grootte.</summary>
        public static RectTransform Centered(Transform parent, string name, Vector2 size, Vector2 offset = default)
        {
            var rt = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            return rt;
        }

        public static Image Panel(RectTransform rt, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string text, int size = 26, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("tekst", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? TextColor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = size + 12;
            return t;
        }

        public static VerticalLayoutGroup VList(RectTransform rt, float spacing = 10, int padding = 0)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlHeight = true; v.childControlWidth = true;
            v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            return v;
        }

        public static HorizontalLayoutGroup HList(RectTransform rt, float spacing = 10)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlHeight = true; h.childControlWidth = true;
            h.childForceExpandHeight = true; h.childForceExpandWidth = true;
            return h;
        }

        public static RectTransform Row(Transform parent, float height, float spacing = 10)
        {
            var go = new GameObject("rij", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            HList(rt, spacing);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.flexibleHeight = 0;   // niet uitrekken over de rest van het venster
            return rt;
        }

        public static Button Button(Transform parent, string text, Action onClick, float height = 58, int fontSize = 28)
        {
            var go = new GameObject("knop_" + text, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Color.white;
            var b = go.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = ButtonColor;
            cb.highlightedColor = AccentDark;
            cb.selectedColor = AccentDark;
            cb.pressedColor = Accent;
            cb.disabledColor = new Color(0.12f, 0.12f, 0.12f, 0.6f);
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => { Sfx.Play2D(Sfx.Click, 0.5f); onClick(); });
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            var t = Label(go.transform, text, fontSize, TextAnchor.MiddleCenter);
            var tr = (RectTransform)t.transform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(10, 0); tr.offsetMax = new Vector2(-10, 0);
            return b;
        }

        public static void SetButtonText(Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        /// <summary>Keuze met pijltjes: "Label    [<]  Waarde  [>]".</summary>
        public static Text Stepper(Transform parent, string label, Func<string> value, Action<int> change, float height = 52)
        {
            var row = Row(parent, height, 8);
            var lbl = Label(row, label, 24);
            lbl.GetComponent<LayoutElement>().flexibleWidth = 2;
            Text val = null;
            var left = Button(row, "<", () => { change(-1); val.text = value(); }, height, 30);
            left.GetComponent<LayoutElement>().preferredWidth = 56;
            left.GetComponent<LayoutElement>().flexibleWidth = 0;
            val = Label(row, value(), 24, TextAnchor.MiddleCenter, Accent);
            val.GetComponent<LayoutElement>().flexibleWidth = 2;
            var right = Button(row, ">", () => { change(1); val.text = value(); }, height, 30);
            right.GetComponent<LayoutElement>().preferredWidth = 56;
            right.GetComponent<LayoutElement>().flexibleWidth = 0;
            return val;
        }

        public static InputField Input(Transform parent, string label, string value, Action<string> onChanged, float height = 52, bool password = false)
        {
            var row = Row(parent, height, 8);
            if (!string.IsNullOrEmpty(label))
            {
                var lbl = Label(row, label, 24);
                lbl.GetComponent<LayoutElement>().flexibleWidth = 1;
            }
            var go = new GameObject("invoer", typeof(RectTransform));
            go.transform.SetParent(row, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.02f, 0.02f, 0.025f, 0.9f);
            go.AddComponent<LayoutElement>().flexibleWidth = 2;
            var field = go.AddComponent<InputField>();
            var text = Label(go.transform, "", 24, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            var tr = (RectTransform)text.transform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(12, 2); tr.offsetMax = new Vector2(-12, -2);
            var ph = Label(go.transform, "...", 24, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.25f), FontStyle.Italic);
            var pr = (RectTransform)ph.transform;
            pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one; pr.offsetMin = new Vector2(12, 2); pr.offsetMax = new Vector2(-12, -2);
            field.textComponent = text;
            field.placeholder = ph;
            field.targetGraphic = img;
            if (password) field.contentType = InputField.ContentType.Password;
            field.text = value ?? "";
            if (onChanged != null) field.onValueChanged.AddListener(v => onChanged(v));
            return field;
        }

        public static Image Bar(Transform parent, float value, Color color, float height = 14)
        {
            var go = new GameObject("balk", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.AddComponent<Image>().color = new Color(1, 1, 1, 0.1f);
            go.AddComponent<LayoutElement>().preferredHeight = height;
            var fill = Rect(go.transform, "vulling", Vector2.zero, new Vector2(Mathf.Clamp01(value), 1), Vector2.zero, Vector2.zero);
            var img = fill.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static void Select(Component c)
        {
            if (c != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(c.gameObject);
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }
}
