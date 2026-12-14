using UnityEngine;

/// <summary>
/// Runas de la hoja AltarRunes (las mismas que se graban en el monolito), convertidas en sprites de UI.
/// Los trazos se pasan a blanco con bordes nítidos para poder teñirlos con Image.color.
/// </summary>
public static class RuneAtlas
{
    /// <summary>Runa con flecha hacia abajo: la de la gravedad (al invertirla, el HUD la gira y apunta hacia arriba).</summary>
    public const int Gravity = 21;
    /// <summary>Runa que usa el dash.</summary>
    public const int Dash = 4;

    // Runas que se pueden repartir en cuadrículas: se excluyen las muy pequeñas y las flechas (tienen significado propio)
    private static readonly int[] Decorative =
    {
        0, 1, 2, 3, 5, 6, 8, 9, 10, 12, 13, 15, 17, 18, 19, 20, 22, 23, 24, 25, 26, 27, 28, 29, 31
    };

    private static Sprite[] _sprites;
    private static Texture2D _texture;

    /// <summary>Sprite de la runa indicada (0-31). Devuelve null si falta la hoja.</summary>
    public static Sprite Get(int index)
    {
        Build();
        if (_sprites == null || _sprites.Length == 0) return null;
        return _sprites[Mathf.Clamp(index, 0, _sprites.Length - 1)];
    }

    /// <summary>Runa decorativa número n (se repite al agotarse).</summary>
    public static Sprite Decor(int n)
    {
        return Get(Decorative[Mathf.Abs(n) % Decorative.Length]);
    }

    private static void Build()
    {
        if (_sprites != null) return;

        Texture2D sheet = Resources.Load<Texture2D>("AltarRunes");
        if (sheet == null)
        {
            _sprites = new Sprite[0];
            return;
        }

        Texture2D source = sheet;
        if (sheet.isReadable)
        {
            // Copia en blanco con la opacidad endurecida: se queda el trazo y se pierde el halo difuso
            Color32[] px = sheet.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                float t = Mathf.Clamp01((px[i].a / 255f - 0.45f) / 0.4f);
                float a = t * t * (3f - 2f * t);
                px[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }

            _texture = new Texture2D(sheet.width, sheet.height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RuneAtlas"
            };
            _texture.SetPixels32(px);
            _texture.Apply();
            source = _texture;
        }

        float scaleX = source.width / Monolith.SheetWidth;
        float scaleY = source.height / Monolith.SheetHeight;
        const float pad = 5f;

        _sprites = new Sprite[Monolith.RuneCount];
        for (int i = 0; i < _sprites.Length; i++)
        {
            // Margen alrededor de la runa, sin salirse de la hoja
            float x0 = Mathf.Max(0f, Monolith.RuneRects[i * 4] - pad);
            float x1 = Mathf.Min(Monolith.SheetWidth, Monolith.RuneRects[i * 4 + 1] + pad);
            float y0 = Mathf.Max(0f, Monolith.RuneRects[i * 4 + 2] - pad);      // desde arriba
            float y1 = Mathf.Min(Monolith.SheetHeight, Monolith.RuneRects[i * 4 + 3] + pad);

            Rect rect = new Rect(x0 * scaleX, source.height - y1 * scaleY, (x1 - x0) * scaleX, (y1 - y0) * scaleY);
            _sprites[i] = Sprite.Create(source, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _sprites[i].name = "Runa_" + i;
        }
    }
}
