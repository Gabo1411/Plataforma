using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Piezas gráficas de la interfaz generadas por código: piedra con esquinas cortadas (como tallada),
/// bisel de luz, filete grabado, sombra suave, grano de piedra y la moneda con hueco cuadrado
/// del propio juego. Todas se dibujan una sola vez y se reutilizan.
/// </summary>
public static class UIArt
{
    private const int PlateSize = 48;
    private const float Chamfer = 9f;
    private const float PlateBorder = 16f;

    private static Sprite _fill, _bevel, _frame, _shadow, _grain, _coin, _diamond, _disc, _thinRing;

    // ------------------------------------------------------------------
    // GEOMETRÍA
    // ------------------------------------------------------------------

    /// <summary>Distancia con signo (negativa dentro) a un rectángulo de esquinas cortadas en 45°.</summary>
    private static float ChamferDistance(float x, float y, float half, float cut)
    {
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
        float box = Mathf.Max(ax - half, ay - half);
        float diagonal = (ax + ay - (2f * half - cut)) * 0.70710678f;
        return Mathf.Max(box, diagonal);
    }

    private static Sprite Make(string name, int size, System.Func<int, int, Color> pixel, Vector4 border, bool repeat = false)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
            name = name
        };

        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = pixel(x, y);
        tex.SetPixels(px);
        tex.Apply();

        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        s.name = name;
        return s;
    }

    // ------------------------------------------------------------------
    // SPRITES DE PIEDRA (9-slice)
    // ------------------------------------------------------------------

    /// <summary>Relleno de la piedra: blanco con un degradado de luz cenital en los bordes (se tiñe con Image.color).</summary>
    public static Sprite PlateFill()
    {
        if (_fill != null) return _fill;
        float half = PlateSize * 0.5f;
        _fill = Make("UIPiedra", PlateSize, (x, y) =>
        {
            float px = x + 0.5f - half, py = y + 0.5f - half;
            float d = ChamferDistance(px, py, half, Chamfer);
            float a = Mathf.Clamp01(0.5f - d);
            // Luz desde arriba: la parte alta es algo más clara y la baja más oscura
            float shade = Mathf.Lerp(0.82f, 1.06f, Mathf.InverseLerp(-half, half, py));
            return new Color(shade, shade, shade, a);
        }, new Vector4(PlateBorder, PlateBorder, PlateBorder, PlateBorder));
        return _fill;
    }

    /// <summary>Bisel: contorno oscuro, filo de luz arriba-izquierda y sombra abajo-derecha. Sin color propio (no se tiñe).</summary>
    public static Sprite PlateBevel()
    {
        if (_bevel != null) return _bevel;
        float half = PlateSize * 0.5f;
        _bevel = Make("UIBisel", PlateSize, (x, y) =>
        {
            float px = x + 0.5f - half, py = y + 0.5f - half;
            float d = ChamferDistance(px, py, half, Chamfer);
            if (d > 0.5f) return Color.clear;

            // Normal exterior por diferencias finitas
            float nx = ChamferDistance(px + 0.5f, py, half, Chamfer) - ChamferDistance(px - 0.5f, py, half, Chamfer);
            float ny = ChamferDistance(px, py + 0.5f, half, Chamfer) - ChamferDistance(px, py - 0.5f, half, Chamfer);
            Vector2 n = new Vector2(nx, ny);
            n = n.sqrMagnitude > 1e-6f ? n.normalized : Vector2.zero;

            float outline = Mathf.Clamp01(Mathf.Min(d + 1.6f, 0.5f - d) * 1.2f);                 // contorno oscuro de 1,5 px
            float band = Mathf.Clamp01(Mathf.Min(d + 3.4f, -1.4f - d) * 1.5f);                   // banda interior de 2 px
            float lit = Mathf.Clamp01(Vector2.Dot(n, new Vector2(-0.55f, 0.83f)));
            float dark = Mathf.Clamp01(Vector2.Dot(n, new Vector2(0.55f, -0.83f)));

            // Capas: contorno negro, luz y sombra interiores
            Color c = new Color(0f, 0f, 0f, 0.62f * outline);
            Color hi = new Color(1f, 0.97f, 0.9f, 0.3f * band * lit);
            Color lo = new Color(0f, 0f, 0f, 0.34f * band * dark);
            return Over(Over(c, lo), hi);
        }, new Vector4(PlateBorder, PlateBorder, PlateBorder, PlateBorder));
        return _bevel;
    }

    /// <summary>Filete grabado: una línea fina, a unos 5 px del borde, que sigue el corte de las esquinas (se tiñe).</summary>
    public static Sprite PlateFrame()
    {
        if (_frame != null) return _frame;
        float half = PlateSize * 0.5f;
        _frame = Make("UIFilete", PlateSize, (x, y) =>
        {
            float px = x + 0.5f - half, py = y + 0.5f - half;
            float d = ChamferDistance(px, py, half, Chamfer);
            // Línea centrada a 5,2 px del borde, 1,1 px de grosor
            float a = Mathf.Clamp01(0.62f - Mathf.Abs(d + 5.2f));
            return new Color(1f, 1f, 1f, a);
        }, new Vector4(PlateBorder, PlateBorder, PlateBorder, PlateBorder));
        return _frame;
    }

    /// <summary>Sombra suave y amplia bajo una pieza (se tiñe de negro y se coloca desplazada hacia abajo).</summary>
    public static Sprite SoftShadow()
    {
        if (_shadow != null) return _shadow;
        const int size = 64;
        const float edge = 24f;                       // distancia del borde del sprite al borde de la pieza
        float half = size * 0.5f - edge;              // semiancho de la pieza dentro del sprite
        _shadow = Make("UISombra", size, (x, y) =>
        {
            float px = x + 0.5f - size * 0.5f, py = y + 0.5f - size * 0.5f;
            float d = ChamferDistance(px, py, half, 9f);
            float t = Mathf.Clamp01(d / edge);
            float a = (1f - t) * (1f - t) * (1f - t);
            return new Color(1f, 1f, 1f, a * (d <= 0f ? 1f : 1f));
        }, new Vector4(28f, 28f, 28f, 28f));
        return _shadow;
    }

    /// <summary>Grano de piedra: ruido fino y repetible (se usa en mosaico con muy poca opacidad).</summary>
    public static Sprite Grain()
    {
        if (_grain != null) return _grain;
        const int size = 96;
        var rng = new System.Random(7);
        var values = new float[size * size];
        for (int i = 0; i < values.Length; i++) values[i] = (float)rng.NextDouble();
        _grain = Make("UIGrano", size, (x, y) =>
        {
            // Suaviza un poco con los vecinos (con repetición) para un grano menos duro
            float v = values[y * size + x] * 0.5f
                + values[y * size + (x + 1) % size] * 0.15f + values[y * size + (x + size - 1) % size] * 0.15f
                + values[((y + 1) % size) * size + x] * 0.1f + values[((y + size - 1) % size) * size + x] * 0.1f;
            return new Color(1f, 1f, 1f, v);
        }, Vector4.zero, true);
        return _grain;
    }

    // ------------------------------------------------------------------
    // ICONOS
    // ------------------------------------------------------------------

    /// <summary>La moneda del juego: disco dorado con hueco cuadrado, borde elevado y luz desde arriba.</summary>
    public static Sprite Coin()
    {
        if (_coin != null) return _coin;
        const int size = 96;
        const int ss = 3;
        _coin = Make("UIMoneda", size, (x, y) =>
        {
            float r = 0f, g = 0f, b = 0f, a = 0f;
            for (int sy = 0; sy < ss; sy++)
            {
                for (int sx = 0; sx < ss; sx++)
                {
                    float u = (x + (sx + 0.5f) / ss) / size * 2f - 1f;
                    float v = (y + (sy + 0.5f) / ss) / size * 2f - 1f;
                    Color c = CoinPixel(u, v);
                    r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                }
            }
            if (a <= 0f) return Color.clear;
            return new Color(r / a, g / a, b / a, a / (ss * ss));
        }, Vector4.zero);
        return _coin;
    }

    private static Color CoinPixel(float u, float v)
    {
        float dist = Mathf.Sqrt(u * u + v * v);
        if (dist > 0.96f) return Color.clear;

        // Hueco cuadrado central
        float hole = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
        if (hole < 0.27f) return Color.clear;

        // Luz desde arriba-izquierda
        float light = Mathf.Clamp01(0.5f + 0.5f * Vector2.Dot(new Vector2(u, v).normalized, new Vector2(-0.6f, 0.8f)));
        Color body = Color.Lerp(new Color(0.62f, 0.41f, 0.12f), new Color(1f, 0.86f, 0.46f), light);

        if (dist > 0.82f)                                   // reborde elevado
            return Color.Lerp(new Color(0.5f, 0.32f, 0.09f), new Color(1f, 0.9f, 0.55f), light * 0.85f);
        if (dist > 0.76f)                                   // ranura entre reborde y cara
            return new Color(0.42f, 0.27f, 0.07f, 1f);
        if (hole < 0.34f)                                   // canto del hueco
            return new Color(0.4f, 0.26f, 0.07f, 1f);
        return body;
    }


    /// <summary>Disco de piedra con luz desde arriba, reborde oscuro y un filo de luz en el arco superior izquierdo (se tiñe).</summary>
    public static Sprite Disc()
    {
        if (_disc != null) return _disc;
        const int size = 128;
        const int ss = 2;
        _disc = Make("UIDisco", size, (x, y) =>
        {
            float a = 0f, shade = 0f, hi = 0f;
            for (int sy = 0; sy < ss; sy++)
            {
                for (int sx = 0; sx < ss; sx++)
                {
                    float u = (x + (sx + 0.5f) / ss) / size * 2f - 1f;
                    float v = (y + (sy + 0.5f) / ss) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    if (r > 0.985f) continue;
                    a += 1f;
                    float lightDir = r > 1e-4f ? Vector2.Dot(new Vector2(u, v) / r, new Vector2(-0.6f, 0.8f)) : 0f;
                    float s = 0.9f + 0.14f * lightDir * Mathf.Clamp01(r * 1.2f);   // más claro hacia la luz
                    if (r > 0.93f) s *= 0.55f;                                       // reborde oscuro
                    shade += s;
                    // Filo de luz justo dentro del reborde, solo hacia la luz
                    if (r > 0.86f && r <= 0.93f) hi += Mathf.Clamp01(lightDir) * 0.35f;
                }
            }
            float n = ss * ss;
            if (a <= 0f) return Color.clear;
            float sh = shade / a;
            float h = hi / n;
            return new Color(Mathf.Clamp01(sh + h), Mathf.Clamp01(sh + h), Mathf.Clamp01(sh + h * 0.9f), a / n);
        }, Vector4.zero);
        return _disc;
    }

    /// <summary>Anillo fino (para pistas y arcos de recarga).</summary>
    public static Sprite ThinRing()
    {
        if (_thinRing != null) return _thinRing;
        _thinRing = Make("UIAnilloFino", 128, (x, y) =>
        {
            float u = (x + 0.5f) / 128f * 2f - 1f, v = (y + 0.5f) / 128f * 2f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            float outer = Mathf.Clamp01((0.99f - r) * 64f);
            float inner = Mathf.Clamp01((r - 0.915f) * 64f);
            return new Color(1f, 1f, 1f, outer * inner);
        }, Vector4.zero);
        return _thinRing;
    }

    /// <summary>Rombo pequeño (adorno de los separadores).</summary>
    public static Sprite Diamond()
    {
        if (_diamond != null) return _diamond;
        const int size = 32;
        _diamond = Make("UIRombo", size, (x, y) =>
        {
            float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
            float d = (Mathf.Abs(u) + Mathf.Abs(v) - 0.9f) * size * 0.5f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
        }, Vector4.zero);
        return _diamond;
    }

    // ------------------------------------------------------------------
    // PIEZA COMPLETA
    // ------------------------------------------------------------------

    private static Color Over(Color under, Color over)
    {
        float a = over.a + under.a * (1f - over.a);
        if (a <= 0f) return Color.clear;
        Vector3 c = (new Vector3(over.r, over.g, over.b) * over.a + new Vector3(under.r, under.g, under.b) * under.a * (1f - over.a)) / a;
        return new Color(c.x, c.y, c.z, a);
    }

    /// <summary>
    /// Panel de piedra tallada: sombra suave, piedra con grano, bisel de luz y, si se indica, un filete grabado
    /// del color de acento. Devuelve el RectTransform raíz (los hijos se añaden encima).
    /// </summary>
    public static RectTransform Plate(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
        Color fill, Color? inlay = null, bool shadow = true, float grain = 0.024f, float detail = 1f)
    {
        RectTransform root = UIFactory.CreateRect(name, parent, anchor, position, size);
        Vector2 mid = new Vector2(0.5f, 0.5f);

        if (shadow)
        {
            Image sh = UIFactory.CreateImage("Sombra", root, mid, new Vector2(0f, -7f), size + new Vector2(48f, 48f), SoftShadow(), new Color(0f, 0f, 0f, 0.5f));
            sh.type = Image.Type.Sliced;
            sh.pixelsPerUnitMultiplier = detail;
        }

        Image body = UIFactory.CreateImage("Piedra", root, mid, Vector2.zero, size, PlateFill(), fill);
        body.type = Image.Type.Sliced;
        body.pixelsPerUnitMultiplier = detail;
        Stretch(body.rectTransform);

        if (grain > 0f)
        {
            Image g = UIFactory.CreateImage("Grano", root, mid, Vector2.zero, size, Grain(), new Color(1f, 1f, 1f, grain));
            g.type = Image.Type.Tiled;
            Stretch(g.rectTransform);
            g.rectTransform.offsetMin = new Vector2(4f, 4f);
            g.rectTransform.offsetMax = new Vector2(-4f, -4f);
        }

        Image bevel = UIFactory.CreateImage("Bisel", root, mid, Vector2.zero, size, PlateBevel(), Color.white);
        bevel.type = Image.Type.Sliced;
        bevel.pixelsPerUnitMultiplier = detail;
        Stretch(bevel.rectTransform);

        if (inlay.HasValue)
        {
            Image frame = UIFactory.CreateImage("Filete", root, mid, Vector2.zero, size, PlateFrame(), inlay.Value);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = detail;
            Stretch(frame.rectTransform);
        }
        return root;
    }

    /// <summary>Cambia el color del filete de una pieza creada con Plate().</summary>
    public static void SetInlay(RectTransform plate, Color color)
    {
        Transform f = plate != null ? plate.Find("Filete") : null;
        if (f != null) f.GetComponent<Image>().color = color;
    }

    /// <summary>Cambia el color de la piedra de una pieza creada con Plate().</summary>
    public static void SetFill(RectTransform plate, Color color)
    {
        Transform f = plate != null ? plate.Find("Piedra") : null;
        if (f != null) f.GetComponent<Image>().color = color;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>Separador: dos filetes finos que se abren desde un rombo central.</summary>
    public static RectTransform Divider(string name, Transform parent, Vector2 anchor, Vector2 position, float width, Color color)
    {
        RectTransform root = UIFactory.CreateRect(name, parent, anchor, position, new Vector2(width, 12f));
        Vector2 mid = new Vector2(0.5f, 0.5f);
        float arm = (width - 22f) * 0.5f;
        Color faded = new Color(color.r, color.g, color.b, color.a * 0.7f);
        UIFactory.CreateImage("Izquierda", root, mid, new Vector2(-(11f + arm * 0.5f), 0f), new Vector2(arm, 1.5f), null, faded);
        UIFactory.CreateImage("Derecha", root, mid, new Vector2(11f + arm * 0.5f, 0f), new Vector2(arm, 1.5f), null, faded);
        UIFactory.CreateImage("Rombo", root, mid, Vector2.zero, new Vector2(10f, 10f), Diamond(), color);
        return root;
    }
}
