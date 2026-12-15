using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Maneja toda la interfaz del juego: HUD (monedas, vidas, habilidades), los avisos del monolito
/// y las pantallas de victoria/derrota. La presentación sigue una única dirección visual
/// (piedra grabada, runas y tipografía Marcellus; ver UITheme y UIArt).
/// </summary>
public class UIManager : MonoBehaviour
{
    [Header("HUD - Elementos en pantalla")]
    [Tooltip("Texto TMP que muestra el contador de monedas (ej: '5 / 10').")]
    public TMP_Text coinsText;
    [Tooltip("Texto TMP que muestra las vidas restantes.")]
    public TMP_Text livesText;

    [Header("Panel de Victoria")]
    public GameObject winPanel;
    public TMP_Text winMessageText;
    public Button winRestartButton;

    [Header("Panel de Derrota")]
    public GameObject losePanel;
    public TMP_Text loseMessageText;
    public Button loseRestartButton;

    [Header("Aviso de poder")]
    [Tooltip("Segundos que se muestra el aviso del monolito.")]
    public float powerMessageDuration = 5f;

    private static readonly Color BrightGold = new Color(1f, 0.86f, 0.5f, 1f);

    // Piezas del HUD
    private const float HudMargin = 28f;
    private const float HudPlateHeight = 54f;
    private const float HeartSize = 27f;
    private const float HeartSpacing = 11f;

    private InscriptionBanner _banner;
    private InteractionPrompt _prompt;

    private RectTransform _coinPlate;
    private float _coinPunch;
    private int _lastCoins = -1;

    private RectTransform _heartsPlate;
    private Image[] _hearts = new Image[0];
    private Image[] _heartOutlines = new Image[0];
    private float[] _heartFlash = new float[0];
    private int _lastLives = -1;

    private AbilityHud _hud;
    private PauseMenu _pause;
    private MainMenu _mainMenu;
    private EndScreenView _winScreen;
    private EndScreenView _loseScreen;

    private TMP_FontAsset Font => UITheme.Font != null ? UITheme.Font : (coinsText != null ? coinsText.font : null);

    void Update()
    {
        // Pequeño golpe de la pieza de monedas al recoger una
        if (_coinPlate != null)
        {
            _coinPunch = Mathf.MoveTowards(_coinPunch, 0f, Time.unscaledDeltaTime * 4.5f);
            _coinPlate.localScale = Vector3.one * (1f + 0.05f * _coinPunch * _coinPunch);
        }

        // Un corazón perdido parpadea una vez y se apaga
        for (int i = 0; i < _hearts.Length && i < _heartFlash.Length; i++)
        {
            if (_heartFlash[i] <= 0f) continue;
            _heartFlash[i] = Mathf.MoveTowards(_heartFlash[i], 0f, Time.unscaledDeltaTime * 2.5f);
            Color empty = HeartEmpty;
            _hearts[i].color = Color.Lerp(empty, Color.white, _heartFlash[i] * 0.6f);
            _hearts[i].rectTransform.localScale = Vector3.one * (1f + 0.25f * _heartFlash[i]);
        }
    }

    private static readonly Color HeartEmpty = new Color(0.045f, 0.052f, 0.07f, 0.95f);

    void Start()
    {
        // Ocultar paneles al inicio
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);

        // Presentación construida por código
        SetupCanvasScaler();
        BuildCoinCounter();
        BuildHearts();
        BuildAbilityHud();
        BuildMonolithMessages();
        BuildPauseMenu();
        BuildMainMenu();
        _winScreen = EndScreenView.Build(winPanel, winMessageText, winRestartButton, Font);
        _loseScreen = EndScreenView.Build(losePanel, loseMessageText, loseRestartButton, Font);

        // Suscribirse a eventos del GameManager
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnCoinsChanged += UpdateCoinsUI;
            GameManager.Instance.OnLivesChanged += UpdateLivesUI;
            GameManager.Instance.OnGameWon += ShowWinScreen;
            GameManager.Instance.OnGameLost += ShowLoseScreen;
            GameManager.Instance.OnPowerUnlocked += ShowPowerUnlockedMessage;
            GameManager.Instance.OnRunesActivated += ShowRunesActivatedMessage;
            GameManager.Instance.OnAllCoinsCollected += ShowAllCoinsMessage;
            GameManager.Instance.OnAllLevelCoinsCollected += ShowAllLevelCoinsMessage;
            GameManager.Instance.OnInteractionPromptChanged += ShowInteractionPrompt;

            // Inicializar UI con valores actuales
            UpdateCoinsUI(GameManager.Instance.CoinsCollected);
            UpdateLivesUI(GameManager.Instance.CurrentLives);
        }
        else
        {
            Debug.LogWarning("UIManager: No se encontró GameManager en la escena.");
        }

        // Configurar botones de reinicio
        if (winRestartButton != null)
            winRestartButton.onClick.AddListener(OnRestartClicked);
        if (loseRestartButton != null)
            loseRestartButton.onClick.AddListener(OnRestartClicked);
    }

    void OnDestroy()
    {
        // Desuscribirse de eventos para evitar errores
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnCoinsChanged -= UpdateCoinsUI;
            GameManager.Instance.OnLivesChanged -= UpdateLivesUI;
            GameManager.Instance.OnGameWon -= ShowWinScreen;
            GameManager.Instance.OnGameLost -= ShowLoseScreen;
            GameManager.Instance.OnPowerUnlocked -= ShowPowerUnlockedMessage;
            GameManager.Instance.OnRunesActivated -= ShowRunesActivatedMessage;
            GameManager.Instance.OnAllCoinsCollected -= ShowAllCoinsMessage;
            GameManager.Instance.OnAllLevelCoinsCollected -= ShowAllLevelCoinsMessage;
            GameManager.Instance.OnInteractionPromptChanged -= ShowInteractionPrompt;
        }
    }

    // ============================================================
    // AVISOS DEL MONOLITO
    // ============================================================

    private void BuildMonolithMessages()
    {
        if (coinsText == null) return;
        Transform canvas = coinsText.transform.parent;
        _banner = InscriptionBanner.Build(canvas);
        _prompt = InteractionPrompt.Build(canvas);
    }

    /// <summary>Menú de pausa (tecla P): por encima del resto del HUD.</summary>
    private void BuildPauseMenu()
    {
        if (coinsText == null) return;
        _pause = PauseMenu.Build(coinsText.transform.parent);
    }

    /// <summary>Menú principal al iniciar: por encima de todo, con el HUD oculto mientras está abierto.</summary>
    private void BuildMainMenu()
    {
        if (coinsText == null) return;
        _mainMenu = MainMenu.Build(coinsText.transform.parent, SetHudVisible);
    }

    private void SetHudVisible(bool visible)
    {
        if (_hud != null) _hud.gameObject.SetActive(visible);
        if (_banner != null) _banner.gameObject.SetActive(visible);
        if (_prompt != null) _prompt.gameObject.SetActive(visible);
        if (_coinPlate != null) _coinPlate.gameObject.SetActive(visible);
        if (_heartsPlate != null) _heartsPlate.gameObject.SetActive(visible);
        if (coinsText != null) coinsText.gameObject.SetActive(visible);
    }

    private void ShowRunesActivatedMessage()
    {
        if (_banner == null) return;
        _banner.Show("Las runas han despertado", "Acércate al monolito", UITheme.RuneCyan, powerMessageDuration);
    }

    private void ShowPowerUnlockedMessage()
    {
        if (_banner == null) return;
        // La runa central es la flecha de la gravedad, la misma del indicador de habilidades
        _banner.Show("Gravedad invertida", "Pulsa E o clic derecho para invertirla", UITheme.GravityViolet,
            powerMessageDuration, new[] { -1, RuneAtlas.Gravity, -1 });
    }

    private void ShowAllCoinsMessage()
    {
        if (_banner == null) return;
        _banner.Show("Todas las monedas ancestrales", "Vuelve al monolito para salvar la isla", UITheme.CoinGold, powerMessageDuration);
    }

    private void ShowAllLevelCoinsMessage()
    {
        if (_banner == null) return;
        _banner.Show("Ni una moneda quedó atrás", "Un resplandor dorado te envuelve", BrightGold, powerMessageDuration);
    }

    /// <summary>Indicación fija mientras el jugador está cerca del monolito.</summary>
    private void ShowInteractionPrompt(string text)
    {
        if (_prompt != null) _prompt.SetText(text);
    }

    // ============================================================
    // CONTADORES
    // ============================================================

    private void UpdateCoinsUI(int coins)
    {
        if (coinsText == null) return;

        int target = GameManager.Instance != null ? GameManager.Instance.coinsToWin : 0;
        // El número que importa va grande; el objetivo, más pequeño y apagado
        coinsText.text = $"{UITheme.Digits(coins)}<size=68%><color=#{ColorUtility.ToHtmlStringRGBA(UITheme.IvoryDim)}>  /  {UITheme.Digits(target)}</color></size>";

        if (_lastCoins >= 0 && coins > _lastCoins) _coinPunch = 1f;
        _lastCoins = coins;
    }

    private void UpdateLivesUI(int lives)
    {
        if (_hearts.Length > 0)
        {
            for (int i = 0; i < _hearts.Length; i++)
            {
                bool full = i < lives;
                // El corazón que acaba de perderse parpadea; el resto cambia sin más
                if (!full && _lastLives >= 0 && i < _lastLives)
                {
                    _heartFlash[i] = 1f;
                }
                else if (_heartFlash[i] <= 0f)
                {
                    _hearts[i].color = full ? UITheme.Life : HeartEmpty;
                }
                _heartOutlines[i].color = full
                    ? new Color(0f, 0f, 0f, 0.45f)
                    : new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.75f);
            }
            _lastLives = lives;
            return;
        }

        if (livesText != null)
            livesText.text = $"Vidas: x{lives}";
    }

    // ============================================================
    // HUD CONSTRUIDO POR CÓDIGO
    // ============================================================

    /// <summary>Hace que la UI escale con la resolución de pantalla en vez de tener tamaño fijo en píxeles.</summary>
    private void SetupCanvasScaler()
    {
        if (coinsText == null) return;
        Canvas canvas = coinsText.canvas != null ? coinsText.canvas.rootCanvas : null;
        if (canvas == null) return;

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) return;

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    /// <summary>
    /// Contador de monedas: una pieza de piedra arriba a la izquierda con la moneda del juego y el número.
    /// Se conserva el texto original de la escena (coinsText); solo cambia su presentación.
    /// </summary>
    private void BuildCoinCounter()
    {
        if (coinsText == null) return;
        Transform canvas = coinsText.transform.parent;
        Vector2 topLeft = new Vector2(0f, 1f);

        float width = 168f;
        _coinPlate = UIArt.Plate("PiezaMonedas", canvas, topLeft,
            new Vector2(HudMargin + width * 0.5f, -(HudMargin * 0.75f + HudPlateHeight * 0.5f)),
            new Vector2(width, HudPlateHeight),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.88f),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.5f));
        _coinPlate.SetSiblingIndex(coinsText.transform.GetSiblingIndex());

        // Moneda con hueco cuadrado, como la del juego
        UIFactory.CreateImage("Moneda", _coinPlate, new Vector2(0.5f, 0.5f), new Vector2(-width * 0.5f + 33f, 0f), new Vector2(32f, 32f),
            UIArt.Coin(), Color.white);

        // El texto original queda encima de la pieza
        coinsText.transform.SetAsLastSibling();
        coinsText.transform.SetSiblingIndex(_coinPlate.GetSiblingIndex() + 1);
        RectTransform rt = coinsText.rectTransform;
        rt.anchorMin = rt.anchorMax = topLeft;
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(HudMargin + 62f, -(HudMargin * 0.75f + HudPlateHeight * 0.5f) + 1f);
        rt.sizeDelta = new Vector2(width - 70f, 46f);
        UITheme.Style(coinsText, 30f, UITheme.Ivory, 1f);
        coinsText.alignment = TextAlignmentOptions.Left;
        coinsText.enableWordWrapping = false;
        coinsText.richText = true;
        coinsText.overflowMode = TextOverflowModes.Overflow;
    }

    /// <summary>Sustituye el texto "Vidas: x3" por corazones sobre una pieza de piedra, arriba a la derecha.</summary>
    private void BuildHearts()
    {
        if (coinsText == null || GameManager.Instance == null) return;

        int count = Mathf.Max(1, GameManager.Instance.startingLives);
        Transform canvas = coinsText.transform.parent;

        float inner = count * HeartSize + (count - 1) * HeartSpacing;
        float width = inner + 40f;
        Vector2 topRight = new Vector2(1f, 1f);
        RectTransform plate = UIArt.Plate("PiezaVidas", canvas, topRight,
            new Vector2(-(HudMargin + width * 0.5f), -(HudMargin * 0.75f + HudPlateHeight * 0.5f)),
            new Vector2(width, HudPlateHeight),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.88f),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.5f));

        _heartsPlate = plate;
        _hearts = new Image[count];
        _heartOutlines = new Image[count];
        _heartFlash = new float[count];
        Vector2 mid = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < count; i++)
        {
            // El primer corazón (más a la izquierda) es el último en apagarse
            float x = -inner * 0.5f + HeartSize * 0.5f + i * (HeartSize + HeartSpacing);
            Image outline = UIFactory.CreateImage("Contorno_" + (i + 1), plate, mid, new Vector2(x, -1f),
                new Vector2(HeartSize + 5f, HeartSize + 5f), UIFactory.HeartSprite(), new Color(0f, 0f, 0f, 0.45f));
            Image heart = UIFactory.CreateImage("Corazon_" + (i + 1), plate, mid, new Vector2(x, 0f),
                new Vector2(HeartSize, HeartSize), UIFactory.HeartSprite(), UITheme.Life);
            _heartOutlines[i] = outline;
            _hearts[i] = heart;
        }

        if (livesText != null) livesText.gameObject.SetActive(false);
    }

    private void BuildAbilityHud()
    {
        if (coinsText == null) return;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;

        _hud = AbilityHud.Build(coinsText.transform.parent, Font, player);
    }

    // ============================================================
    // PANTALLAS FINALES
    // ============================================================

    /// <summary>Muestra una pantalla final con las estadísticas de la partida.</summary>
    private void ShowEndScreen(GameObject panel, EndScreenView view, EndScreenStyle style, string title, string body)
    {
        if (panel == null) return;
        panel.SetActive(true);
        // El HUD y los avisos no pintan nada en la pantalla final
        if (_hud != null) _hud.gameObject.SetActive(false);
        if (_banner != null) _banner.gameObject.SetActive(false);
        if (_prompt != null) _prompt.gameObject.SetActive(false);
        if (_pause != null) _pause.gameObject.SetActive(false);
        if (_coinPlate != null) _coinPlate.gameObject.SetActive(false);
        if (_heartsPlate != null) _heartsPlate.gameObject.SetActive(false);
        if (coinsText != null) coinsText.gameObject.SetActive(false);
        if (view == null) return;

        GameManager gm = GameManager.Instance;
        int coins = 0, total = 0, lives = 0, maxLives = 3;
        if (gm != null)
        {
            // Con el final al 100 % se cuentan todas las monedas del nivel; si no, solo las necesarias
            bool all = gm.AllLevelCoinsCollected;
            coins = all ? gm.CoinsCollected : Mathf.Min(gm.CoinsCollected, gm.coinsToWin);
            total = all ? gm.TotalCoinsInLevel : gm.coinsToWin;
            lives = Mathf.Max(0, gm.CurrentLives);
            maxLives = gm.startingLives;
        }

        view.Show(style, title, body, coins, total, lives, maxLives, Time.timeSinceLevelLoad);
    }

    private void ShowWinScreen()
    {
        bool perfect = GameManager.Instance != null && GameManager.Instance.AllLevelCoinsCollected;
        if (perfect)
        {
            ShowEndScreen(winPanel, _winScreen, EndScreenStyle.Perfect, "Isla salvada\nal 100 %",
                "Ni una sola moneda quedó atrás. La isla brilla como nunca.");
        }
        else
        {
            ShowEndScreen(winPanel, _winScreen, EndScreenStyle.Victory, "La isla\nestá salvada",
                "Las monedas ancestrales han restaurado el equilibrio de la isla.");
        }

        if (_winScreen == null && winMessageText != null)
            winMessageText.text = "SALVASTE LA ISLA!\nLas monedas ancestrales han restaurado\nel equilibrio de la isla.";
    }

    private void ShowLoseScreen()
    {
        ShowEndScreen(losePanel, _loseScreen, EndScreenStyle.Defeat, "La isla\nfue destruida",
            "Te quedaste sin vidas antes de reunir las monedas ancestrales.");

        if (_loseScreen == null && loseMessageText != null)
            loseMessageText.text = "LA ISLA FUE DESTRUIDA...\nNo lograste reunir las monedas a tiempo.\nIntentar de nuevo?";
    }

    private void OnRestartClicked()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.RestartLevel();
    }
}
