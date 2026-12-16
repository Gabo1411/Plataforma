using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Menú principal: aparece al iniciar el juego, con el nivel detenido detrás.
///  - Jugar: empieza la partida.
///  - Opciones: volumen de la música y de los efectos (se guarda).
///  - Controles: las teclas asignadas.
///  - Salir: cierra el juego.
/// Al reiniciar el nivel (Jugar de nuevo) no vuelve a aparecer. Misma identidad visual que el resto de la interfaz.
/// </summary>
public class MainMenu : MonoBehaviour
{
    /// <summary>Si es true, la próxima escena que se cargue no muestra el menú (lo pone GameManager al reiniciar el nivel).</summary>
    public static bool SkipNext;
    public static bool IsShowing { get; private set; }
    public static MainMenu Instance { get; private set; }

    /// <summary>Nombre del juego que se muestra sobre los botones. Vacío = sin título.</summary>
    public const string GameTitle = "Antípoda";

    public enum Page { Main, Options, Controls }

    private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 Left = new Vector2(0f, 0.5f);
    private const float Margin = 96f;
    private const float ButtonWidth = 320f;
    private const float ButtonHeight = 62f;

    private CanvasGroup _group;
    private RectTransform _mainRoot, _optionsPlate, _controlsPlate, _monolithPlate;
    private Image[] _runes, _runeGlows;
    private TMP_Text _musicValue, _sfxValue;
    private Slider _musicSlider, _sfxSlider;
    private Button _playButton;

    private System.Action<bool> _onVisibilityChanged;
    private Page _page = Page.Main;
    private bool _open;
    private float _shown;
    private float _age;

    private PlayerMovement _player;
    private bool _previousCanMove = true;

    /// <summary>Crea el menú dentro del canvas. Se abre solo, salvo que se esté reiniciando el nivel.</summary>
    public static MainMenu Build(Transform canvas, System.Action<bool> onVisibilityChanged)
    {
        GameObject go = new GameObject("MenuPrincipal", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        MainMenu menu = go.AddComponent<MainMenu>();
        menu._onVisibilityChanged = onVisibilityChanged;
        menu.Init();

        if (SkipNext) SkipNext = false;
        else menu.Open();
        return menu;
    }

    // ------------------------------------------------------------------
    // CONSTRUCCIÓN
    // ------------------------------------------------------------------

    private void Init()
    {
        Instance = this;

        RectTransform root = (RectTransform)transform;
        UIArt.Stretch(root);
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        BuildBackground(root);
        Image vignette = UIFactory.CreateImage("Vineta", root, Mid, Vector2.zero, Vector2.zero, UIFactory.VignetteSprite(), new Color(0f, 0f, 0f, 0.6f));
        UIArt.Stretch(vignette.rectTransform);

        BuildMain(root);
        BuildOptions(root);
        BuildControls(root);
        ShowPage(Page.Main);
    }

    // ------------------------------------------------------------------
    // FONDO: cielo nocturno opaco con estrellas e islas flotantes a lo lejos
    // ------------------------------------------------------------------

    private Image[] _stars;
    private float[] _starPhase;
    private RectTransform[] _islands;
    private Vector2[] _islandBase;
    private float[] _islandPhase, _islandAmp;

    private static Sprite _skySprite, _islandSprite;

    private void BuildBackground(RectTransform root)
    {
        RectTransform bg = UIFactory.CreateRect("Fondo", root, Mid, Vector2.zero, Vector2.zero);
        UIArt.Stretch(bg);
        bg.gameObject.AddComponent<RectMask2D>();   // lo que se salga de la pantalla se recorta

        Image sky = UIFactory.CreateImage("Cielo", bg, Mid, Vector2.zero, Vector2.zero, SkySprite(), Color.white);
        UIArt.Stretch(sky.rectTransform);
        sky.raycastTarget = true;   // bloquea los clics hacia el juego que hay detrás

        // Resplandor frío detrás de la placa de runas
        UIFactory.CreateImage("ResplandorRunas", bg, new Vector2(1f, 0.5f), new Vector2(-(Margin + 130f), 8f), new Vector2(760f, 760f),
            UIFactory.GlowSprite(), new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.07f));

        // Estrellas
        var rng = new System.Random(7);
        _stars = new Image[70];
        _starPhase = new float[_stars.Length];
        for (int i = 0; i < _stars.Length; i++)
        {
            float x = (float)(rng.NextDouble() * 2.0 - 1.0) * 760f;
            float y = Mathf.Lerp(-120f, 400f, (float)rng.NextDouble());
            float size = Mathf.Lerp(2f, 4.5f, (float)rng.NextDouble());
            _stars[i] = UIFactory.CreateImage("Estrella_" + i, bg, Mid, new Vector2(x, y), new Vector2(size, size), UIFactory.CircleSprite(),
                new Color(0.85f, 0.92f, 1f, 0.5f));
            _starPhase[i] = (float)rng.NextDouble() * 6.28f;
        }

        // Islas flotantes: lejanas (pequeñas y claras) a cercanas (grandes y oscuras)
        //                  x      y     ancho  profundidad (0 = lejana, 1 = cercana)
        float[][] islands =
        {
            new[] { -430f,  -90f, 150f, 0f }, new[] {  240f,  250f, 120f, 0f }, new[] {  560f,  -40f, 110f, 0f }, new[] { -160f,  275f, 100f, 0f },
            new[] { -540f,  190f, 230f, 0.5f }, new[] {   40f, -230f, 270f, 0.5f }, new[] {  470f,  215f, 170f, 0.5f },
            new[] {  330f, -385f, 460f, 1f }, new[] { -420f, -400f, 380f, 1f }
        };
        _islands = new RectTransform[islands.Length];
        _islandBase = new Vector2[islands.Length];
        _islandPhase = new float[islands.Length];
        _islandAmp = new float[islands.Length];
        for (int i = 0; i < islands.Length; i++)
        {
            float width = islands[i][2], depth = islands[i][3];
            Color tint = Color.Lerp(new Color(0.085f, 0.11f, 0.19f, 1f), new Color(0.03f, 0.04f, 0.075f, 1f), depth);
            Image island = UIFactory.CreateImage("Isla_" + i, bg, Mid, new Vector2(islands[i][0], islands[i][1]), new Vector2(width, width * 0.5f),
                IslandSprite(), tint);
            // Un filo de luz fría en el borde de arriba
            UIFactory.CreateImage("Filo", island.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(width * 0.96f, 2f), null,
                new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, Mathf.Lerp(0.1f, 0.22f, depth)));
            _islands[i] = island.rectTransform;
            _islandBase[i] = island.rectTransform.anchoredPosition;
            _islandPhase[i] = i * 1.7f;
            _islandAmp[i] = Mathf.Lerp(4f, 10f, depth);
        }
    }

    /// <summary>Degradado vertical: azul noche arriba y un fondo cálido abajo, como la lava del nivel.</summary>
    private static Sprite SkySprite()
    {
        if (_skySprite != null) return _skySprite;

        const int h = 128;
        var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "MenuCielo" };
        Color top = new Color(0.02f, 0.03f, 0.075f, 1f);
        Color mid = new Color(0.06f, 0.085f, 0.17f, 1f);
        Color bottom = new Color(0.17f, 0.085f, 0.075f, 1f);
        for (int y = 0; y < h; y++)
        {
            float t = y / (h - 1f);   // 0 abajo, 1 arriba
            Color c = t < 0.4f ? Color.Lerp(bottom, mid, Mathf.SmoothStep(0f, 1f, t / 0.4f))
                               : Color.Lerp(mid, top, Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.6f));
            tex.SetPixel(0, y, c);
            tex.SetPixel(1, y, c);
        }
        tex.Apply();
        _skySprite = Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
        return _skySprite;
    }

    /// <summary>Silueta de isla flotante: losa plana arriba y un cono de roca irregular debajo.</summary>
    private static Sprite IslandSprite()
    {
        if (_islandSprite != null) return _islandSprite;

        const int w = 256, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "MenuIsla" };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (h - 1f);   // 0 abajo, 1 arriba
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;   // -1 a 1
                float half;
                if (v >= 0.72f) half = 1f;            // losa de arriba
                else
                {
                    float k = v / 0.72f;              // 0 en la punta, 1 bajo la losa
                    float jag = 1f + 0.12f * Mathf.Sin(u * 17f) + 0.08f * Mathf.Sin(u * 41f + 1f);
                    half = Mathf.Pow(k, 1.25f) * jag;
                }
                float edge = Mathf.Clamp01((half - Mathf.Abs(u)) * w * 0.5f);   // borde suave de un píxel
                px[y * w + x] = new Color(1f, 1f, 1f, edge);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        _islandSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return _islandSprite;
    }

    private void BuildMain(RectTransform root)
    {
        _mainRoot = UIFactory.CreateRect("Principal", root, Mid, Vector2.zero, Vector2.zero);
        UIArt.Stretch(_mainRoot);

        // Título y subtítulo, alineados a la izquierda como en las pantallas finales
        if (!string.IsNullOrEmpty(GameTitle))
        {
            TMP_Text title = UIFactory.CreateText("Titulo", _mainRoot, UITheme.Font, GameTitle, 84f, UITheme.Ivory, Left,
                Vector2.zero, new Vector2(720f, 110f));
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.rectTransform.anchoredPosition = new Vector2(Margin, 178f);
            UITheme.Style(title, 84f, UITheme.Ivory, 0f, true);
            title.alignment = TextAlignmentOptions.Left;
            title.enableWordWrapping = false;
        }

        TMP_Text subtitle = UIFactory.CreateText("Subtitulo", _mainRoot, UITheme.Font, "Reúne las monedas ancestrales y salva la isla", 26f,
            UITheme.IvoryDim, Left, Vector2.zero, new Vector2(640f, 40f));
        subtitle.rectTransform.pivot = new Vector2(0f, 0.5f);
        subtitle.rectTransform.anchoredPosition = new Vector2(Margin + 4f, 112f);
        UITheme.Style(subtitle, 26f, new Color(UITheme.Ivory.r, UITheme.Ivory.g, UITheme.Ivory.b, 0.7f), 1f);
        subtitle.alignment = TextAlignmentOptions.Left;
        subtitle.enableWordWrapping = false;

        RectTransform divider = UIArt.Divider("Separador", _mainRoot, Left, new Vector2(Margin + 160f, 70f), ButtonWidth, UITheme.StoneLine);

        Color cyan = new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.8f);
        Color ember = new Color(UITheme.Ember.r, UITheme.Ember.g, UITheme.Ember.b, 0.7f);

        _playButton = AddMainButton("Jugar", 0f, cyan, Play);
        AddMainButton("Opciones", -76f, cyan, () => ShowPage(Page.Options));
        AddMainButton("Controles", -152f, cyan, () => ShowPage(Page.Controls));
        AddMainButton("Salir", -228f, ember, AppExit.Quit);

        // A la derecha, una placa con runas que laten despacio, como el monolito del nivel
        _monolithPlate = UIArt.Plate("Monolito", _mainRoot, new Vector2(1f, 0.5f), new Vector2(-(Margin + 130f), 8f), new Vector2(260f, 440f),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.92f),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.55f));

        const int cols = 2, rows = 4;
        _runes = new Image[cols * rows];
        _runeGlows = new Image[cols * rows];
        for (int i = 0; i < _runes.Length; i++)
        {
            int r = i / cols, c = i % cols;
            Vector2 pos = new Vector2((c - 0.5f) * 104f, (1.5f - r) * 96f);
            _runeGlows[i] = UIFactory.CreateImage("Halo_" + i, _monolithPlate, Mid, pos, new Vector2(110f, 110f), UIFactory.GlowSprite(), Color.clear);
            _runes[i] = UIFactory.CreateImage("Runa_" + i, _monolithPlate, Mid, pos, new Vector2(60f, 60f), RuneAtlas.Decor(i), UITheme.RuneCyan);
            _runes[i].preserveAspect = true;
        }
    }

    private Button AddMainButton(string text, float y, Color accent, UnityEngine.Events.UnityAction onClick)
    {
        Button b = UIControls.StoneButton(text, _mainRoot, Left, new Vector2(Margin + ButtonWidth * 0.5f, y), new Vector2(ButtonWidth, ButtonHeight), accent);
        b.onClick.AddListener(onClick);
        return b;
    }

    private void BuildOptions(RectTransform root)
    {
        const float w = 640f, h = 400f;
        _optionsPlate = UIArt.Plate("Opciones", root, Mid, Vector2.zero, new Vector2(w, h),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.96f),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.6f));

        PanelHeader(_optionsPlate, "Opciones", h * 0.5f - 60f, w);

        _musicSlider = AddVolumeRow("Música", 42f, w, GameAudio.MusicSetting, out _musicValue,
            v => { GameAudio.MusicSetting = v; _musicValue.text = Percent(v); },
            () => GameAudio.SaveSettings());
        _sfxSlider = AddVolumeRow("Efectos", -32f, w, GameAudio.SfxSetting, out _sfxValue,
            v => { GameAudio.SfxSetting = v; _sfxValue.text = Percent(v); },
            () => { GameAudio.SaveSettings(); GameAudio.Play(GameAudio.Sfx.Coin); });   // una muestra al soltar

        AddBackButton(_optionsPlate, -h * 0.5f + 62f);
    }

    private Slider AddVolumeRow(string label, float y, float panelWidth, float value, out TMP_Text valueText,
        UnityEngine.Events.UnityAction<float> onChanged, System.Action onRelease)
    {
        TMP_Text text = UIFactory.CreateText("Etiqueta_" + label, _optionsPlate, UITheme.Font, label, 30f, UITheme.Ivory, Mid,
            new Vector2(-panelWidth * 0.5f + 40f + 90f, y), new Vector2(180f, 40f));
        UITheme.Style(text, 30f, UITheme.Ivory, 0.5f);
        text.alignment = TextAlignmentOptions.Left;
        text.enableWordWrapping = false;

        Slider slider = UIControls.StoneSlider("Deslizador_" + label, _optionsPlate, new Vector2(40f, y), 260f, value, onChanged, onRelease);

        valueText = UIFactory.CreateText("Valor_" + label, _optionsPlate, UITheme.Font, Percent(value), 26f, UITheme.IvoryDim, Mid,
            new Vector2(panelWidth * 0.5f - 30f - 40f, y), new Vector2(80f, 36f));
        UITheme.Style(valueText, 26f, UITheme.RuneCyan, 1f);
        valueText.text = Percent(value);
        return slider;
    }

    private static string Percent(float v)
    {
        return UITheme.Digits(Mathf.RoundToInt(v * 100f)) + " %";
    }

    private void BuildControls(RectTransform root)
    {
        const float w = 720f, h = 580f;
        _controlsPlate = UIArt.Plate("Controles", root, Mid, Vector2.zero, new Vector2(w, h),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.96f),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.6f));

        PanelHeader(_controlsPlate, "Controles", h * 0.5f - 46f, w);

        // Acción -> teclas ("o" separa alternativas)
        string[][] rows =
        {
            new[] { "Moverse", "W", "A", "S", "D", "o", "Flechas" },
            new[] { "Cámara", "Ratón" },
            new[] { "Saltar", "Espacio" },
            new[] { "Dash", "Ctrl", "o", "C", "o", "Shift" },
            new[] { "Invertir gravedad", "E", "o", "Clic derecho" },
            new[] { "Interactuar", "F" },
            new[] { "Pausa", "P", "o", "Esc" }
        };

        float y = h * 0.5f - 138f;
        foreach (string[] row in rows)
        {
            TMP_Text label = UIFactory.CreateText("Accion_" + row[0], _controlsPlate, UITheme.Font, row[0], 27f, UITheme.Ivory, Mid,
                new Vector2(-w * 0.5f + 50f + 130f, y), new Vector2(260f, 36f));
            UITheme.Style(label, 27f, UITheme.Ivory, 0.5f);
            label.alignment = TextAlignmentOptions.Left;
            label.enableWordWrapping = false;

            float x = -w * 0.5f + 50f + 285f;
            for (int i = 1; i < row.Length; i++)
            {
                if (row[i] == "o")
                {
                    TMP_Text connector = UIFactory.CreateText("o", _controlsPlate, UITheme.Font, "o", 20f, UITheme.IvoryDim, Mid,
                        new Vector2(x + 14f, y), new Vector2(28f, 30f));
                    UITheme.Style(connector, 20f, UITheme.IvoryDim, 0f);
                    x += 34f;
                }
                else
                {
                    x += UIControls.KeyChip(_controlsPlate, row[i], x, y) + 8f;
                }
            }
            y -= 46f;
        }

        TMP_Text note = UIFactory.CreateText("Nota", _controlsPlate, UITheme.Font,
            "La gravedad invertida se consigue en el monolito.", 20f, UITheme.IvoryDim, Mid,
            new Vector2(0f, -h * 0.5f + 114f), new Vector2(w - 80f, 30f));
        UITheme.Style(note, 20f, new Color(UITheme.Ivory.r, UITheme.Ivory.g, UITheme.Ivory.b, 0.5f), 0.5f);

        AddBackButton(_controlsPlate, -h * 0.5f + 62f);
    }

    private static void PanelHeader(RectTransform plate, string title, float y, float width)
    {
        TMP_Text t = UIFactory.CreateText("Titulo", plate, UITheme.Font, title, 50f, UITheme.Ivory, Mid,
            new Vector2(0f, y), new Vector2(width - 80f, 64f));
        UITheme.Style(t, 50f, UITheme.Ivory, 2f, true);
        UIArt.Divider("Separador", plate, Mid, new Vector2(0f, y - 40f), 320f, UITheme.StoneLine);
    }

    private void AddBackButton(RectTransform plate, float y)
    {
        Button back = UIControls.StoneButton("Atrás", plate, Mid, new Vector2(0f, y), new Vector2(240f, 56f),
            new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.75f));
        back.onClick.AddListener(() => ShowPage(Page.Main));
    }

    // ------------------------------------------------------------------
    // PÁGINAS
    // ------------------------------------------------------------------

    /// <summary>Cambia de página (público para poder probarlo).</summary>
    public void ShowPage(Page page)
    {
        _page = page;
        _mainRoot.gameObject.SetActive(page == Page.Main);
        _optionsPlate.gameObject.SetActive(page == Page.Options);
        _controlsPlate.gameObject.SetActive(page == Page.Controls);

        if (page == Page.Options)
        {
            // Por si el volumen cambió desde fuera
            _musicSlider.SetValueWithoutNotify(GameAudio.MusicSetting);
            _sfxSlider.SetValueWithoutNotify(GameAudio.SfxSetting);
            _musicValue.text = Percent(GameAudio.MusicSetting);
            _sfxValue.text = Percent(GameAudio.SfxSetting);
        }
    }

    // ------------------------------------------------------------------
    // ABRIR / CERRAR
    // ------------------------------------------------------------------

    public void Open()
    {
        if (_open) return;
        _open = true;
        IsShowing = true;
        ShowPage(Page.Main);

        _player = FindFirstObjectByType<PlayerMovement>();
        if (_player != null)
        {
            _previousCanMove = _player.CanMove;
            _player.CanMove = false;
        }
        EnforcePause();

        _group.blocksRaycasts = true;
        _group.interactable = true;
        _onVisibilityChanged?.Invoke(false);
    }

    /// <summary>Empieza la partida.</summary>
    public void Play()
    {
        if (!_open) return;
        _open = false;
        IsShowing = false;

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (_player != null) _player.CanMove = _previousCanMove;

        _group.blocksRaycasts = false;
        _group.interactable = false;
        _onVisibilityChanged?.Invoke(true);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        IsShowing = false;
    }

    /// <summary>Mientras el menú está abierto el juego sigue detenido y el cursor libre (GameManager los reinicia en su Start).</summary>
    private void EnforcePause()
    {
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (_player != null) _player.CanMove = false;
    }

    void Update()
    {
        if (_open)
        {
            EnforcePause();

            if (_page != Page.Main && Input.GetKeyDown(KeyCode.Escape)) ShowPage(Page.Main);
            else if (_page == Page.Main && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Play();
        }

        Tick(Time.unscaledDeltaTime);
    }

    /// <summary>Avanza las animaciones dt segundos (público para poder probarlo).</summary>
    public void Tick(float dt)
    {
        _age += dt;
        _shown = Mathf.MoveTowards(_shown, _open ? 1f : 0f, dt * (_open ? 2.5f : 6f));
        float eased = _shown * _shown * (3f - 2f * _shown);
        _group.alpha = eased;

        // Estrellas que titilan e islas que flotan despacio
        if (_stars != null)
        {
            for (int i = 0; i < _stars.Length; i++)
            {
                Color c = _stars[i].color;
                c.a = 0.15f + 0.5f * (0.5f + 0.5f * Mathf.Sin(_age * 0.9f + _starPhase[i]));
                _stars[i].color = c;
            }
            for (int i = 0; i < _islands.Length; i++)
            {
                float bob = Mathf.Sin(_age * 0.45f + _islandPhase[i]) * _islandAmp[i];
                float sway = Mathf.Sin(_age * 0.23f + _islandPhase[i] * 1.3f) * _islandAmp[i] * 0.6f;
                _islands[i].anchoredPosition = _islandBase[i] + new Vector2(sway, bob);
            }
        }

        // Las runas laten despacio, desfasadas entre sí
        if (_runes != null)
        {
            for (int i = 0; i < _runes.Length; i++)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(_age * 1.3f + i * 0.9f);
                float on = 0.45f + 0.55f * pulse;
                Color c = UITheme.RuneCyan;
                _runes[i].color = new Color(c.r, c.g, c.b, 0.3f + 0.65f * on);
                _runeGlows[i].color = new Color(c.r, c.g, c.b, 0.07f + 0.2f * on);
            }
        }
    }
}
