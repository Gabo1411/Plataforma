using UnityEngine;
using TMPro;

/// <summary>
/// Identidad visual de la interfaz: paleta, tipografía y estilos de texto.
/// Dirección: piedra grabada del monolito con luz de runa. Materiales oscuros y fríos, tinta marfil
/// para el texto, y tres luces con significado propio:
///   cian (la luz de las runas del monolito), oro (las monedas) y violeta (la gravedad).
/// </summary>
public static class UITheme
{
    // ---------- Paleta ----------
    /// <summary>Piedra base de los paneles.</summary>
    public static readonly Color Basalt = new Color(0.072f, 0.085f, 0.115f, 1f);
    /// <summary>Piedra algo más clara, para piezas elevadas (casillas, botones).</summary>
    public static readonly Color BasaltRaised = new Color(0.115f, 0.135f, 0.172f, 1f);
    /// <summary>Línea de unión entre piedras y bordes grabados.</summary>
    public static readonly Color StoneLine = new Color(0.27f, 0.31f, 0.39f, 1f);
    /// <summary>Texto principal: marfil cálido (no blanco puro).</summary>
    public static readonly Color Ivory = new Color(0.91f, 0.88f, 0.8f, 1f);
    /// <summary>Texto secundario.</summary>
    public static readonly Color IvoryDim = new Color(0.91f, 0.88f, 0.8f, 0.62f);
    /// <summary>La luz de las runas del monolito.</summary>
    public static readonly Color RuneCyan = new Color(0.56f, 0.89f, 0.94f, 1f);
    /// <summary>El oro de las monedas.</summary>
    public static readonly Color CoinGold = new Color(0.93f, 0.74f, 0.31f, 1f);
    /// <summary>La gravedad invertida.</summary>
    public static readonly Color GravityViolet = new Color(0.64f, 0.56f, 1f, 1f);
    /// <summary>El dash.</summary>
    public static readonly Color DashCyan = new Color(0.4f, 0.82f, 1f, 1f);
    /// <summary>Vida.</summary>
    public static readonly Color Life = new Color(0.82f, 0.25f, 0.3f, 1f);
    public static readonly Color Ash = new Color(0.55f, 0.58f, 0.66f, 1f);
    public static readonly Color Ember = new Color(0.83f, 0.34f, 0.23f, 1f);

    // ---------- Tipografía ----------
    private static TMP_FontAsset _font;
    private static bool _fontSearched;
    private static Material _shadowMaterial;
    private static bool _shadowSearched;

    /// <summary>Fuente de la interfaz (Marcellus). Si falta el archivo, devuelve null y se usa la fuente por defecto.</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            if (!_fontSearched)
            {
                _fontSearched = true;
                _font = Resources.Load<TMP_FontAsset>("Fonts/Marcellus SDF");
            }
            return _font;
        }
    }

    /// <summary>Material de la fuente con sombra suave integrada (para títulos grandes). Null si no existe.</summary>
    public static Material ShadowMaterial
    {
        get
        {
            if (!_shadowSearched)
            {
                _shadowSearched = true;
                foreach (Material m in Resources.LoadAll<Material>("Fonts/Marcellus SDF"))
                {
                    if (m != null && m.name == "Marcellus SDF Sombra") { _shadowMaterial = m; break; }
                }
            }
            return _shadowMaterial;
        }
    }

    /// <summary>
    /// Envuelve cifras en una etiqueta de fuente con numerales claros (Liberation Sans): en Marcellus, "1" y "0"
    /// se parecen a "I" y "O", y en un contador eso estorba. Se usa solo para números dentro de un texto con rich text.
    /// </summary>
    public static string Digits(object value)
    {
        return "<font=\"LiberationSans SDF\">" + value + "</font>";
    }

    /// <summary>
    /// Aplica el estilo de la interfaz a un texto TMP.
    /// tracking: espaciado extra entre letras (unidades de TMP, aproximadamente centésimas de em).
    /// </summary>
    public static void Style(TMP_Text text, float size, Color color, float tracking = 0f, bool shadow = false)
    {
        if (text == null) return;
        if (Font != null) text.font = Font;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = FontStyles.Normal;   // Marcellus tiene un solo peso: no se simula negrita
        text.characterSpacing = tracking;
        text.enableWordWrapping = true;
        text.raycastTarget = false;
        if (shadow && ShadowMaterial != null) text.fontSharedMaterial = ShadowMaterial;
    }
}
