using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Utilidades para construir elementos de UI por código: sprites generados
/// (círculo, corazón) y creación rápida de imágenes y textos TMP.
/// No necesita ningún archivo de imagen en el proyecto.
/// </summary>
public static class UIFactory
{
    private static Sprite _circle;
    private static Sprite _heart;

    /// <summary>Círculo blanco con borde suave, útil como fondo o con Image.Filled.</summary>
    public static Sprite CircleSprite()
    {
        if (_circle != null) return _circle;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "UICircle"
        };

        float r = size * 0.5f - 1f;
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        _circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        _circle.name = "UICircle";
        return _circle;
    }

    /// <summary>Corazón blanco (se tiñe con Image.color) dibujado con la curva implícita clásica.</summary>
    public static Sprite HeartSprite()
    {
        if (_heart != null) return _heart;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "UIHeart"
        };

        Color[] px = new Color[size * size];
        const int ss = 3; // supermuestreo 3x3 para bordes suaves
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < ss; sy++)
                {
                    for (int sx = 0; sx < ss; sx++)
                    {
                        float u = (x + (sx + 0.5f) / ss) / size * 2f - 1f;
                        float v = (y + (sy + 0.5f) / ss) / size * 2f - 1f;
                        float hx = u * 1.25f;
                        float hy = v * 1.25f + 0.1f;
                        float a = hx * hx + hy * hy - 1f;
                        if (a * a * a - hx * hx * hy * hy * hy <= 0f) inside++;
                    }
                }
                px[y * size + x] = new Color(1f, 1f, 1f, inside / (float)(ss * ss));
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        _heart = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        _heart.name = "UIHeart";
        return _heart;
    }

    /// <summary>Crea un RectTransform hijo con anclas y posición.</summary>
    public static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    public static Image CreateImage(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Sprite sprite, Color color)
    {
        RectTransform rt = CreateRect(name, parent, anchor, position, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static TextMeshProUGUI CreateText(string name, Transform parent, TMP_FontAsset font, string text, float fontSize,
        Color color, Vector2 anchor, Vector2 position, Vector2 size, FontStyles style = FontStyles.Normal)
    {
        RectTransform rt = CreateRect(name, parent, anchor, position, size);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = true;
        tmp.raycastTarget = false;
        return tmp;
    }

    /// <summary>Añade una sombra/contorno sutil para que el elemento se lea sobre cualquier fondo.</summary>
    public static void AddShadow(Graphic graphic, float alpha = 0.55f, float distance = 2f)
    {
        Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = new Vector2(distance, -distance);
    }
}
