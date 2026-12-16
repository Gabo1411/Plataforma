using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum EndScreenStyle { Victory, Perfect, Defeat }

/// <summary>
/// Pantalla de fin de partida construida y animada por código. Idea: el resultado se lee como
/// una inscripción del monolito. A la izquierda, el título y el texto; a la derecha, un tablero
/// con una runa por cada moneda del nivel:
///  - Victoria: las runas se encienden una a una, en dorado, hasta completar el tablero.
///  - Victoria al 100 %: igual, con todas las monedas del nivel, y el tablero queda enmarcado en oro.
///  - Derrota: se encienden las runas que lograste reunir y después se apagan, una a una, hasta quedar brasas.
/// Usa tiempo sin escala, porque el juego está en pausa (timeScale = 0) al terminar.
/// </summary>
public class EndScreenView : MonoBehaviour
{
    // ---------- Paletas ----------
    private struct Palette
    {
        public Color overlay;   // fondo
        public Color title;     // título
        public Color accent;    // runas encendidas, botón y contador
        public Color core;      // destello al encenderse
        public Color slabLit;   // piedra de una runa encendida
        public Color button;    // botón
    }

    private static Palette PaletteFor(EndScreenStyle style)
    {
        switch (style)
        {
            case EndScreenStyle.Perfect:
                return new Palette
                {
                    overlay = new Color(0.07f, 0.05f, 0.03f, 0.94f),
                    title = new Color(1f, 0.9f, 0.58f, 1f),
                    accent = new Color(1f, 0.82f, 0.36f, 1f),
                    core = new Color(1f, 0.97f, 0.82f, 1f),
                    slabLit = new Color(0.25f, 0.19f, 0.08f, 1f),
                    button = new Color(1f, 0.85f, 0.42f, 1f)
                };
            case EndScreenStyle.Defeat:
                return new Palette
                {
                    overlay = new Color(0.07f, 0.035f, 0.045f, 0.95f),
                    title = new Color(0.9f, 0.86f, 0.88f, 1f),
                    accent = new Color(0.88f, 0.4f, 0.27f, 1f),
                    core = new Color(1f, 0.75f, 0.55f, 1f),
                    slabLit = new Color(0.22f, 0.1f, 0.08f, 1f),
                    button = new Color(0.88f, 0.86f, 0.9f, 1f)
                };
            default:
                return new Palette
                {
                    overlay = new Color(0.035f, 0.05f, 0.07f, 0.94f),
                    title = new Color(0.98f, 0.95f, 0.87f, 1f),
                    accent = new Color(0.96f, 0.79f, 0.36f, 1f),
                    core = new Color(1f, 0.95f, 0.78f, 1f),
                    slabLit = new Color(0.21f, 0.16f, 0.08f, 1f),
                    button = new Color(0.96f, 0.8f, 0.4f, 1f)
                };
        }
    }

    private static readonly Color Slab = UITheme.BasaltRaised;
    private static readonly Color DimGlyph = new Color(0.55f, 0.62f, 0.75f, 0.2f);

    private class Tile
    {
        public RectTransform root;
        public Image edge, slab, glow, glyph;
        public float igniteAt;   // cuándo se enciende (solo si recibe moneda)
        public float outAt;      // cuándo se apaga (solo en derrota)
        public bool earned;
        public float phase;
    }

    private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
    private const float Margin = 96f;
    private const float TitleTop = 244f;
    private const float BodyTop = 40f;
    private const float StatsY = -92f;
    private const float ButtonY = -178f;
    private const float GridY = 36f;
    private const float MenuY = ButtonY - 76f;        // segunda fila de botones
    private const float QuitWidth = 170f;
    private const float QuitX = Margin + 300f + 16f;   // a la derecha del botón de jugar de nuevo

    private Image _background;
    private CanvasGroup _group;
    private Image _vignette;
    private TMP_Text _title, _body, _time, _caption;
    private CanvasGroup _bodyGroup, _statsGroup;
    private RectTransform _titleRt, _statsRoot, _ledger, _buttonRt;
    private CanvasGroup _buttonGroup;
    private RectTransform _plateRoot;
    private CanvasGroup _plateGroup;
    private Image _buttonImage;
    private RectTransform _buttonInlay;
    private RectTransform _quitRt;
    private CanvasGroup _quitGroup;
    private Image _quitInlay;
    private RectTransform _menuRt;
    private CanvasGroup _menuGroup;
    private Image _menuInlay;
    private readonly List<Image> _hearts = new List<Image>();
    private readonly List<Tile> _tiles = new List<Tile>();
    private TMP_FontAsset _font;
    private Image _separator;

    private EndScreenStyle _style;
    private Palette _palette;
    private float _t;
    private bool _playing;
    private int _earned, _total, _lives, _maxLives;

    // ------------------------------------------------------------------
    // CONSTRUCCIÓN
    // ------------------------------------------------------------------

    /// <summary>Convierte un panel de la escena en una pantalla final. Devuelve null si no hay panel.</summary>
    public static EndScreenView Build(GameObject panel, TMP_Text oldMessage, Button restart, TMP_FontAsset font)
    {
        if (panel == null) return null;

        EndScreenView view = panel.GetComponent<EndScreenView>();
        if (view == null) view = panel.AddComponent<EndScreenView>();
        view.Init(panel, oldMessage, restart, font);
        return view;
    }

    private void Init(GameObject panel, TMP_Text oldMessage, Button restart, TMP_FontAsset font)
    {
        _font = font;
        _background = panel.GetComponent<Image>();
        _group = panel.GetComponent<CanvasGroup>();
        if (_group == null) _group = panel.AddComponent<CanvasGroup>();
        if (oldMessage != null) oldMessage.gameObject.SetActive(false);

        Transform root = panel.transform;

        // Viñeta suave en los bordes
        _vignette = UIFactory.CreateImage("Vineta", root, Mid, Vector2.zero, Vector2.zero, UIFactory.VignetteSprite(), new Color(0f, 0f, 0f, 0.55f));
        Stretch(_vignette.rectTransform, 0f);

        // Título (a la izquierda, alineado arriba)
        _title = UIFactory.CreateText("Titulo", root, font, "", 80f, Color.white, new Vector2(0f, 0.5f), Vector2.zero,
            new Vector2(660f, 200f));
        _titleRt = _title.rectTransform;
        PlaceLeft(_titleRt, new Vector2(Margin, TitleTop), new Vector2(660f, 200f), 1f);
        UITheme.Style(_title, 78f, UITheme.Ivory, 0f, true);
        _title.alignment = TextAlignmentOptions.TopLeft;
        _title.lineSpacing = -6f;
        _title.enableWordWrapping = false;

        // Texto
        _body = UIFactory.CreateText("Texto", root, font, "", 28f, UITheme.IvoryDim, new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(520f, 120f));
        UITheme.Style(_body, 27f, new Color(UITheme.Ivory.r, UITheme.Ivory.g, UITheme.Ivory.b, 0.78f), 0.5f);
        _body.lineSpacing = 8f;
        PlaceLeft(_body.rectTransform, new Vector2(Margin, BodyTop), new Vector2(520f, 120f), 1f);
        _body.alignment = TextAlignmentOptions.TopLeft;
        _bodyGroup = _body.gameObject.AddComponent<CanvasGroup>();

        // Vidas y tiempo
        _statsRoot = UIFactory.CreateRect("Estadisticas", root, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(520f, 40f));
        PlaceLeft(_statsRoot, new Vector2(Margin, StatsY), new Vector2(520f, 40f), 0.5f);
        _statsGroup = _statsRoot.gameObject.AddComponent<CanvasGroup>();

        // Tablero de runas
        _ledger = UIFactory.CreateRect("Tablero", root, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
        _caption = UIFactory.CreateText("Contador", _ledger, font, "", 28f, Color.white, Mid, Vector2.zero, new Vector2(520f, 56f));
        UITheme.Style(_caption, 28f, Color.white, 1f);

        // Botón de reiniciar (a la izquierda, bajo las estadísticas)
        if (restart != null)
        {
            _buttonRt = restart.GetComponent<RectTransform>();
            PlaceLeft(_buttonRt, new Vector2(Margin, ButtonY), new Vector2(300f, 62f), 0.5f);

            // Piedra tallada: la pieza se aclara al pasar el cursor
            ColorBlock colors = restart.colors;
            colors.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            colors.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.fadeDuration = 0.12f;
            restart.colors = colors;

            _buttonImage = _buttonRt.GetComponent<Image>();
            if (_buttonImage != null)
            {
                _buttonImage.sprite = UIArt.PlateFill();
                _buttonImage.type = Image.Type.Sliced;
                _buttonImage.pixelsPerUnitMultiplier = 1.5f;
                _buttonImage.color = UITheme.BasaltRaised;

                Image bevel = UIFactory.CreateImage("Bisel", _buttonRt, Mid, Vector2.zero, Vector2.zero, UIArt.PlateBevel(), Color.white);
                bevel.type = Image.Type.Sliced;
                bevel.pixelsPerUnitMultiplier = 1.5f;
                UIArt.Stretch(bevel.rectTransform);
                Image inlay = UIFactory.CreateImage("Filete", _buttonRt, Mid, Vector2.zero, Vector2.zero, UIArt.PlateFrame(), Color.white);
                inlay.type = Image.Type.Sliced;
                inlay.pixelsPerUnitMultiplier = 1.5f;
                UIArt.Stretch(inlay.rectTransform);
                _buttonInlay = inlay.rectTransform;
            }

            TMP_Text label = restart.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.text = "Jugar de nuevo";
                UITheme.Style(label, 27f, UITheme.Ivory, 1.5f);
                label.alignment = TextAlignmentOptions.Center;
                label.transform.SetAsLastSibling();
            }

            _buttonGroup = restart.GetComponent<CanvasGroup>();
            if (_buttonGroup == null) _buttonGroup = restart.gameObject.AddComponent<CanvasGroup>();
            restart.transform.SetAsLastSibling();

            // Salir del juego, al lado del botón de reiniciar
            Button quit = UIControls.StoneButton("Salir", root, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(QuitWidth, 62f),
                new Color(1f, 1f, 1f, 0.45f));
            quit.onClick.AddListener(AppExit.Quit);
            _quitRt = quit.GetComponent<RectTransform>();
            PlaceLeft(_quitRt, new Vector2(QuitX, ButtonY), new Vector2(QuitWidth, 62f), 0.5f);
            _quitInlay = _quitRt.Find("Filete").GetComponent<Image>();
            _quitGroup = quit.gameObject.AddComponent<CanvasGroup>();

            // Volver al menú principal, en una segunda fila bajo "Jugar de nuevo"
            Button menu = UIControls.StoneButton("Menú principal", root, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 62f),
                new Color(1f, 1f, 1f, 0.45f));
            menu.onClick.AddListener(() =>
            {
                if (GameManager.Instance != null) GameManager.Instance.GoToMainMenu();
            });
            _menuRt = menu.GetComponent<RectTransform>();
            PlaceLeft(_menuRt, new Vector2(Margin, MenuY), new Vector2(300f, 62f), 0.5f);
            _menuInlay = _menuRt.Find("Filete").GetComponent<Image>();
            _menuGroup = menu.gameObject.AddComponent<CanvasGroup>();
        }
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    /// <summary>Coloca un elemento pegado al borde izquierdo, a la altura indicada. pivotY: 1 = arriba, 0.5 = centro.</summary>
    private static void PlaceLeft(RectTransform rt, Vector2 position, Vector2 size, float pivotY)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, pivotY);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    // ------------------------------------------------------------------
    // MOSTRAR
    // ------------------------------------------------------------------

    /// <summary>Configura la pantalla con el estilo y los datos de la partida y arranca su animación.</summary>
    public void Show(EndScreenStyle style, string title, string body, int coins, int coinsTotal, int lives, int maxLives, float seconds)
    {
        _style = style;
        _palette = PaletteFor(style);
        _total = Mathf.Max(0, coinsTotal);
        _earned = Mathf.Clamp(coins, 0, _total);
        _lives = lives;
        _maxLives = Mathf.Max(1, maxLives);

        if (_background != null) _background.color = _palette.overlay;

        _title.text = title;
        _title.color = _palette.title;
        _body.text = body;

        if (_buttonInlay != null)
        {
            Color a = _palette.accent;
            _buttonInlay.GetComponent<Image>().color = new Color(a.r, a.g, a.b, 0.85f);
        }
        if (_quitInlay != null)
        {
            Color a = _palette.title;   // un filete más apagado que el del botón principal
            _quitInlay.color = new Color(a.r, a.g, a.b, 0.4f);
        }
        if (_menuInlay != null)
        {
            Color a = _palette.title;
            _menuInlay.color = new Color(a.r, a.g, a.b, 0.4f);
        }

        BuildStats(seconds);
        BuildLedger();

        _t = 0f;
        _playing = true;
        Apply();
    }

    private void BuildStats(float seconds)
    {
        for (int i = _statsRoot.childCount - 1; i >= 0; i--)
            Destroy(_statsRoot.GetChild(i).gameObject);
        _hearts.Clear();

        const float heart = 26f;
        const float step = 34f;
        Color alive = UITheme.Life;
        Color lost = new Color(1f, 1f, 1f, 0.14f);
        for (int i = 0; i < _maxLives; i++)
        {
            Vector2 pos = new Vector2(heart * 0.5f + i * step, 0f);
            UIFactory.CreateImage("Contorno_" + (i + 1), _statsRoot, new Vector2(0f, 0.5f), pos + new Vector2(0f, -1f),
                new Vector2(heart + 5f, heart + 5f), UIFactory.HeartSprite(), new Color(0f, 0f, 0f, i < _lives ? 0.4f : 0f));
            Image h = UIFactory.CreateImage("Corazon_" + (i + 1), _statsRoot, new Vector2(0f, 0.5f),
                pos, new Vector2(heart, heart), UIFactory.HeartSprite(), i < _lives ? alive : lost);
            _hearts.Add(h);
        }

        float x = _maxLives * step + 8f;
        _separator = UIFactory.CreateImage("Separador", _statsRoot, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(1.5f, 22f), null,
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.9f));

        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        _time = UIFactory.CreateText("Tiempo", _statsRoot, _font, UITheme.Digits($"{total / 60:00}:{total % 60:00}"), 28f, UITheme.IvoryDim,
            new Vector2(0f, 0.5f), new Vector2(x + 16f, 0f), new Vector2(160f, 36f));
        UITheme.Style(_time, 28f, new Color(UITheme.Ivory.r, UITheme.Ivory.g, UITheme.Ivory.b, 0.8f), 1.5f);
        _time.alignment = TextAlignmentOptions.Left;
        _time.rectTransform.pivot = new Vector2(0f, 0.5f);
    }

    private void BuildLedger()
    {
        for (int i = _ledger.childCount - 1; i >= 0; i--)
        {
            Transform child = _ledger.GetChild(i);
            if (child == _caption.transform) continue;
            Destroy(child.gameObject);
        }
        _tiles.Clear();

        int total = _total;
        bool big = total > 20;
        int cols = total <= 0 ? 1 : 5 + (big ? 1 : 0);
        int rows = Mathf.Max(1, Mathf.CeilToInt(total / (float)cols));
        float tile = big ? 66f : 76f;
        float gap = big ? 9f : 10f;
        float pad = 22f;

        float gridW = cols * tile + (cols - 1) * gap;
        float gridH = rows * tile + (rows - 1) * gap;
        float w = gridW + pad * 2f;
        float h = gridH + pad * 2f;

        _ledger.anchorMin = _ledger.anchorMax = new Vector2(1f, 0.5f);
        _ledger.pivot = Mid;
        _ledger.sizeDelta = new Vector2(w, h);
        _ledger.anchoredPosition = new Vector2(-(Margin + w * 0.5f), GridY);

        // Placa de piedra del tablero; con el final al 100 % lleva un filete dorado
        bool framed = _style == EndScreenStyle.Perfect;
        Color inlay = framed ? new Color(_palette.accent.r, _palette.accent.g, _palette.accent.b, 0.9f)
                             : new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.55f);
        _plateRoot = UIArt.Plate("Placa", _ledger, Mid, Vector2.zero, new Vector2(w, h),
            new Color(UITheme.Basalt.r * 0.8f, UITheme.Basalt.g * 0.8f, UITheme.Basalt.b * 0.8f, 0.92f), inlay);
        _plateRoot.SetAsFirstSibling();
        _plateGroup = _plateRoot.gameObject.AddComponent<CanvasGroup>();

        float spacing = _style == EndScreenStyle.Defeat ? 0.07f : (big ? 0.06f : 0.085f);
        float start = 0.55f;
        float outStart = start + _earned * spacing + 0.9f;

        for (int i = 0; i < total; i++)
        {
            int r = i / cols;
            int c = i % cols;
            Vector2 pos = new Vector2((c - (cols - 1) * 0.5f) * (tile + gap), -(r - (rows - 1) * 0.5f) * (tile + gap));

            var t = new Tile();
            t.earned = i < _earned;
            t.igniteAt = start + i * spacing;
            t.outAt = outStart + (_earned - 1 - i) * 0.11f;
            t.phase = i * 0.37f;

            t.root = UIFactory.CreateRect("Runa_" + (i + 1), _ledger, Mid, pos, new Vector2(tile, tile));
            // Casilla de piedra: relleno, bisel de luz y un filete que se enciende con la runa
            t.slab = UIFactory.CreateImage("Piedra", t.root, Mid, Vector2.zero, Vector2.zero, UIArt.PlateFill(), Slab);
            t.slab.type = Image.Type.Sliced;
            t.slab.pixelsPerUnitMultiplier = 2.3f;
            Stretch(t.slab.rectTransform, 0f);
            Image bevel = UIFactory.CreateImage("Bisel", t.root, Mid, Vector2.zero, Vector2.zero, UIArt.PlateBevel(), Color.white);
            bevel.type = Image.Type.Sliced;
            bevel.pixelsPerUnitMultiplier = 2.3f;
            Stretch(bevel.rectTransform, 0f);
            t.edge = UIFactory.CreateImage("Filete", t.root, Mid, Vector2.zero, Vector2.zero, UIArt.PlateFrame(), Color.clear);
            t.edge.type = Image.Type.Sliced;
            t.edge.pixelsPerUnitMultiplier = 2.3f;
            Stretch(t.edge.rectTransform, 0f);
            t.glow = UIFactory.CreateImage("Halo", t.root, Mid, Vector2.zero, new Vector2(tile * 1.5f, tile * 1.5f), UIFactory.GlowSprite(), Color.clear);
            t.glyph = UIFactory.CreateImage("Glifo", t.root, Mid, Vector2.zero, new Vector2(tile * 0.62f, tile * 0.62f), RuneAtlas.Decor(i), DimGlyph);
            t.glyph.preserveAspect = true;
            _tiles.Add(t);
        }

        // Contador debajo del tablero
        _caption.rectTransform.anchoredPosition = new Vector2(0f, -(h * 0.5f + 40f));
        _caption.rectTransform.SetAsLastSibling();
        _caption.color = _palette.accent;
    }

    // ------------------------------------------------------------------
    // ANIMACIÓN
    // ------------------------------------------------------------------

    void Update()
    {
        if (!_playing) return;
        _t += Time.unscaledDeltaTime;
        Apply();
    }

    private float P(float delay, float duration)
    {
        return Mathf.Clamp01((_t - delay) / Mathf.Max(0.0001f, duration));
    }

    private static float EaseOutCubic(float x)
    {
        float k = 1f - x;
        return 1f - k * k * k;
    }

    private void Apply()
    {
        bool defeat = _style == EndScreenStyle.Defeat;
        bool perfect = _style == EndScreenStyle.Perfect;

        _group.alpha = P(0f, 0.3f);

        // Título: aparece con un pequeño ascenso
        float tp = EaseOutCubic(P(0.15f, 0.55f));
        _titleRt.anchoredPosition = new Vector2(Margin, TitleTop - (1f - tp) * 18f);
        _title.color = new Color(_palette.title.r, _palette.title.g, _palette.title.b, tp);

        _bodyGroup.alpha = P(0.6f, 0.45f);
        _statsGroup.alpha = P(0.85f, 0.45f);

        if (_buttonRt != null && _buttonGroup != null)
        {
            float bp = EaseOutCubic(P(1.1f, 0.4f));
            _buttonGroup.alpha = bp;
            _buttonRt.anchoredPosition = new Vector2(Margin, ButtonY - 14f * (1f - bp));
            if (_quitRt != null)
            {
                _quitGroup.alpha = bp;
                _quitRt.anchoredPosition = new Vector2(QuitX, ButtonY - 14f * (1f - bp));
            }
            if (_menuRt != null)
            {
                _menuGroup.alpha = bp;
                _menuRt.anchoredPosition = new Vector2(Margin, MenuY - 14f * (1f - bp));
            }
        }

        // Tablero
        _ledger.localScale = Vector3.one;
        if (_plateGroup != null) _plateGroup.alpha = P(0.2f, 0.4f);

        foreach (Tile t in _tiles)
            UpdateTile(t, defeat, perfect);

        // Contador: sube con las runas y queda fijo
        int ignited = 0;
        foreach (Tile t in _tiles) if (t.earned && _t >= t.igniteAt) ignited++;
        _caption.text = $"<size=48>{UITheme.Digits(ignited)}</size> de {UITheme.Digits(_total)} monedas";
        _caption.color = new Color(_palette.accent.r, _palette.accent.g, _palette.accent.b, P(0.4f, 0.3f) * (defeat ? 0.9f : 1f));
    }

    private void UpdateTile(Tile t, bool defeat, bool perfect)
    {
        Color accent = _palette.accent;
        float ignite = t.earned ? P(t.igniteAt, 0.4f) : 0f;
        float flash = t.earned ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((_t - t.igniteAt) / 0.35f)) : 0f;
        float glow;
        Color glyph;

        if (defeat && t.earned && _t >= t.outAt)
        {
            // Se apaga con un parpadeo frío y queda en brasa
            float local = Mathf.Clamp01((_t - t.outAt) / 0.4f);
            float flicker = local < 1f ? (Mathf.Sin(local * 60f) > 0f ? 1f : 0.3f) * (1f - local) : 0f;
            glow = 0.3f * flicker;
            Color ember = new Color(0.8f, 0.3f, 0.18f, 0.34f);
            glyph = Color.Lerp(ember, accent, flicker);
            glyph.a = Mathf.Lerp(0.34f, 1f, flicker);
            t.slab.color = Color.Lerp(new Color(0.13f, 0.08f, 0.08f, 1f), _palette.slabLit, flicker);
            Color embers = new Color(0.55f, 0.24f, 0.17f, 0.4f);
            t.edge.color = Color.Lerp(embers, new Color(accent.r, accent.g, accent.b, 0.85f), flicker);
        }
        else
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_t * 2f + t.phase);
            glow = ignite * (0.2f + 0.06f * pulse) + flash * 0.4f;
            if (perfect) glow += ignite * 0.1f * (0.5f + 0.5f * Mathf.Sin(_t * 2.4f - t.phase * 1.7f));

            Color hot = Color.Lerp(accent, _palette.core, flash);
            glyph = Color.Lerp(DimGlyph, hot, ignite);
            t.slab.color = Color.Lerp(Slab, _palette.slabLit, ignite);
            t.edge.color = new Color(accent.r, accent.g, accent.b, 0.8f * ignite);
        }

        t.glyph.color = glyph;
        t.glow.color = new Color(accent.r, accent.g, accent.b, Mathf.Clamp01(glow));
        t.root.localScale = Vector3.one * (1f + 0.2f * flash);
    }
}
