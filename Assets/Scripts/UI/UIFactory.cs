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
    private static Sprite _glow, _vignette, _star, _rays, _ring, _rounded;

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


    // ============================================================
    // SPRITES PARA LAS PANTALLAS FINALES
    // ============================================================

    /// <summary>Crea un sprite blanco cuya opacidad la da una función de (u, v) en el rango -1..1 desde el centro.</summary>
    private static Sprite BuildSprite(string name, int size, System.Func<float, float, float> alpha,
        Vector4 border = default, int supersample = 1)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = name
        };

        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float sum = 0f;
                for (int sy = 0; sy < supersample; sy++)
                {
                    for (int sx = 0; sx < supersample; sx++)
                    {
                        float u = (x + (sx + 0.5f) / supersample) / size * 2f - 1f;
                        float v = (y + (sy + 0.5f) / supersample) / size * 2f - 1f;
                        sum += alpha(u, v);
                    }
                }
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(sum / (supersample * supersample)));
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        return sprite;
    }

    /// <summary>Resplandor circular suave: opaco en el centro y transparente en el borde.</summary>
    public static Sprite GlowSprite()
    {
        if (_glow != null) return _glow;
        _glow = BuildSprite("UIGlow", 128, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            float t = Mathf.Clamp01(1f - d);
            return t * t * (3f - 2f * t);
        });
        return _glow;
    }

    /// <summary>Viñeta: transparente en el centro y oscura hacia los bordes.</summary>
    public static Sprite VignetteSprite()
    {
        if (_vignette != null) return _vignette;
        _vignette = BuildSprite("UIVignette", 256, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u * 0.8f + v * v);
            float t = Mathf.Clamp01((d - 0.35f) / 0.85f);
            return t * t * (3f - 2f * t);
        });
        return _vignette;
    }

    /// <summary>Estrella de cinco puntas.</summary>
    public static Sprite StarSprite()
    {
        if (_star != null) return _star;

        const float outer = 0.95f;
        const float inner = 0.4f;
        float sector = Mathf.PI * 2f / 5f;
        float half = sector * 0.5f;
        Vector2 p0 = new Vector2(outer, 0f);
        Vector2 p1 = new Vector2(inner * Mathf.Cos(half), inner * Mathf.Sin(half));
        Vector2 edge = p1 - p0;
        Vector2 normal = new Vector2(edge.y, -edge.x);
        float c = Vector2.Dot(normal, p0);

        _star = BuildSprite("UIStar", 128, (u, v) =>
        {
            float dist = Mathf.Sqrt(u * u + v * v);
            if (dist < 1e-4f) return 1f;
            // Ángulo medido desde la punta superior
            float ang = Mathf.Atan2(v, u) - Mathf.PI * 0.5f;
            ang = Mathf.Repeat(ang, sector);
            if (ang > half) ang = sector - ang;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            float boundary = c / Vector2.Dot(normal, dir);
            return dist <= boundary ? 1f : 0f;
        }, default, 3);
        return _star;
    }

    /// <summary>Rayos de sol: cuñas alternas que se desvanecen hacia el exterior.</summary>
    public static Sprite RaysSprite()
    {
        if (_rays != null) return _rays;
        const int rays = 16;
        _rays = BuildSprite("UIRays", 256, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            if (d > 1f) return 0f;
            float ang = Mathf.Atan2(v, u) / (Mathf.PI * 2f) * rays;
            float wedge = Mathf.Abs(Mathf.Repeat(ang, 1f) - 0.5f) * 2f;   // 0 en el centro del rayo, 1 entre rayos
            float edge = Mathf.Clamp01((wedge - 0.35f) / 0.3f);
            float ray = 1f - edge * edge * (3f - 2f * edge);
            float fade = Mathf.Clamp01(1f - d);
            float core = Mathf.Clamp01(d * 6f);                            // sin rayos justo en el centro
            return ray * fade * fade * core;
        });
        return _rays;
    }

    /// <summary>Anillo (círculo hueco).</summary>
    public static Sprite RingSprite()
    {
        if (_ring != null) return _ring;
        _ring = BuildSprite("UIRing", 128, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            float outer = Mathf.Clamp01((0.98f - d) * 64f);
            float inner = Mathf.Clamp01((d - 0.78f) * 64f);
            return outer * inner;
        });
        return _ring;
    }

    /// <summary>Rectángulo de esquinas redondeadas para usar con Image.Type.Sliced.</summary>
    public static Sprite RoundedSprite()
    {
        if (_rounded != null) return _rounded;
        const int size = 64;
        const float radius = 20f;
        _rounded = BuildSprite("UIRounded", size, (u, v) =>
        {
            float half = size * 0.5f;
            float px = Mathf.Abs(u) * half - (half - radius);
            float py = Mathf.Abs(v) * half - (half - radius);
            float d = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - radius;
            return Mathf.Clamp01(0.5f - d);
        }, new Vector4(22f, 22f, 22f, 22f));
        return _rounded;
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
