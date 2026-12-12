using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Shared skin for the two views. Coordinates are in Canvas units; only the root
// CanvasScaler knows about pixels. Decorative graphics never intercept pointer input.
internal sealed class MapUI
{
    internal static readonly Color Ink = ColorOf(0x10232c);
    internal static readonly Color Gold = ColorOf(0xf1cc86);
    internal static readonly Color Paper = ColorOf(0xf8efd7);
    internal static readonly Color Muted = ColorOf(0xafc4c6);
    internal static readonly Color Mint = ColorOf(0x8ce1ce);
    internal static readonly Color Rule = ColorOf(0x9d8255, .62f);
    internal static readonly Vector2 Center = new(.5f, .5f);
    internal static readonly Vector2 Top = new(.5f, 1);
    internal static readonly Vector2 Bottom = new(.5f, 0);
    internal static readonly Vector2 Left = new(0, .5f);
    internal static readonly Vector2 Right = new(1, .5f);
    internal static readonly Vector2 NW = new(0, 1);
    internal static readonly Vector2 SE = new(1, 0);

    private readonly MapAtlas atlas;
    internal MapUI(MapAtlas atlas) => this.atlas = atlas;

    internal static Color ColorOf(int rgb, float alpha = 1) =>
        new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(255 * alpha));

    internal static RectTransform Node(Transform parent, string name, Vector2 anchor,
        float x, float y, float width, float height)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.gameObject.layer = parent.gameObject.layer;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(width, height);
        rt.anchoredPosition = new Vector2(x, y);
        return rt;
    }

    internal static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    internal static Image Panel(Transform parent, string name, Vector2 anchor, float x, float y,
        float width, float height, Color color)
    {
        var image = Node(parent, name, anchor, x, y, width, height).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    internal static Image Fill(Transform parent, string name, Color color)
    {
        var image = Panel(parent, name, Center, 0, 0, 0, 0, color);
        Stretch(image.rectTransform);
        return image;
    }

    internal static TextMeshProUGUI Text(Transform parent, string value, Vector2 anchor,
        float x, float y, float width, float height, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false)
    {
        var text = Node(parent, value.Length > 0 ? value : "Text", anchor, x, y, width, height)
            .gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Truncate;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.richText = false;
        text.raycastTarget = false;
        return text;
    }

    internal Text Serif(Transform parent, string title, Vector2 anchor, float x, float y, float width, int size,
        Color color, TextAnchor align = TextAnchor.MiddleCenter)
    {
        var text = Node(parent, title, anchor, x, y, width, size * 1.6f).gameObject.AddComponent<Text>();
        text.font = atlas.heading;
        text.fontSize = size;
        text.color = color;
        text.text = title;
        text.alignment = align;
        text.raycastTarget = false;
        text.supportRichText = false;
        return text;
    }

    internal static Button Button(Image background, UnityAction action)
    {
        var button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        background.raycastTarget = true;
        var style = button.colors;
        style.highlightedColor = new Color(1.7f, 1.65f, 1.38f, 1);
        style.pressedColor = new Color(.73f, .8f, .9f, 1);
        style.disabledColor = new Color(.5f, .6f, .66f, 1);
        style.fadeDuration = .075f;
        button.colors = style;
        button.onClick.AddListener(action);
        return button;
    }

    internal RawImage Symbol(Transform parent, MapSymbol id, Vector2 anchor, float x, float y, float size,
        Color? color = null)
    {
        var image = Node(parent, id.ToString(), anchor, x, y, size, size).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = atlas.symbols;
        image.color = color ?? Color.white;
        SetSymbol(image, id);
        return image;
    }

    internal static void SetSymbol(RawImage image, MapSymbol id)
    {
        int index = (int)id;
        // Leave the SVG's 8% transparent gutters outside the sampled rect. Minification
        // can then blend mips without picking up an adjacent pictogram.
        const float gutter = .08f;
        const float cell = 1f - 2f * gutter;
        image.uvRect = new Rect((index % 8 + gutter) / 8f, (3 - index / 8 + gutter) / 4f, cell / 8f, cell / 4f);
    }
}

internal sealed class MapBadge
{
    internal readonly RawImage Icon;
    private Image art;
    private MapSymbol current = MapSymbol.Quest;
    internal RectTransform Rect => Icon.rectTransform;

    internal MapBadge(MapUI ui, Transform root, float size)
    {
        Icon = ui.Symbol(root, MapSymbol.Quest, MapUI.Center, 0, 0, size);
    }

    internal void Set(MapSymbol symbol, Sprite image = null)
    {
        if (current != symbol)
        {
            current = symbol;
            MapUI.SetSymbol(Icon, symbol);
        }
        // Only the ruin gems need a sprite overlay. Other POIs stay on the shared sheet.
        if (art == null)
        {
            if (image == null) return;
            art = MapUI.Panel(Rect, "Quest art", MapUI.Center, 0, 0, 0, 0, Color.white);
            art.rectTransform.anchorMin = new Vector2(.19f, .19f);
            art.rectTransform.anchorMax = new Vector2(.81f, .81f);
            art.preserveAspect = true;
        }
        if (art.sprite == image) return;
        art.enabled = image != null;
        art.sprite = image;
    }
}
