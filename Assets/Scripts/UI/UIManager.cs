using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Maneja toda la interfaz del juego: HUD (monedas, vidas)
/// y paneles de victoria/derrota con temática de "salvar la isla".
/// Usa TextMeshPro para los textos.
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
    [Tooltip("Segundos que se muestra el aviso al desbloquear el poder.")]
    public float powerMessageDuration = 5f;

    [Header("Corazones de vida")]
    [Tooltip("Tamaño de cada corazón en píxeles de referencia.")]
    public float heartSize = 44f;
    public float heartSpacing = 8f;
    public Color heartFullColor = new Color(0.95f, 0.22f, 0.3f, 1f);
    public Color heartEmptyColor = new Color(0.18f, 0.1f, 0.12f, 0.75f);

    private static readonly Color GoldColor = new Color(1f, 0.88f, 0.4f, 1f);

    private TMP_Text _powerMessageText;
    private TMP_Text _promptText;
    private float _powerMessageTimer;

    private Image[] _hearts = new Image[0];
    private AbilityHud _hud;
    private EndScreenView _winScreen;
    private EndScreenView _loseScreen;

    private TMP_FontAsset Font => coinsText != null ? coinsText.font : null;

    void Update()
    {
        if (_powerMessageText != null && _powerMessageText.gameObject.activeSelf)
        {
            _powerMessageTimer -= Time.unscaledDeltaTime;
            if (_powerMessageTimer <= 0f)
                _powerMessageText.gameObject.SetActive(false);
        }
    }

    void Start()
    {
        // Ocultar paneles al inicio
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);

        // Mejoras visuales construidas por código
        SetupCanvasScaler();
        _winScreen = EndScreenView.Build(winPanel, winMessageText, winRestartButton, Font);
        _loseScreen = EndScreenView.Build(losePanel, loseMessageText, loseRestartButton, Font);
        BuildHearts();
        BuildAbilityHud();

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

    private void ShowPowerUnlockedMessage()
    {
        ShowTimedMessage("PODER DESBLOQUEADO: GRAVEDAD INVERTIDA\nPulsa E (o clic derecho) para invertir la gravedad");
    }

    private void ShowRunesActivatedMessage()
    {
        ShowTimedMessage("Las runas del monolito se han encendido...\nAcércate a él para despertar su poder");
    }

    private void ShowAllCoinsMessage()
    {
        ShowTimedMessage("Tienes todas las monedas ancestrales\nVuelve al monolito para salvar la isla");
    }

    private void ShowAllLevelCoinsMessage()
    {
        ShowTimedMessage("¡HAS REUNIDO TODAS LAS MONEDAS!\nUn resplandor dorado te envuelve", GoldColor);
    }

    /// <summary>Aviso temporal en la parte alta de la pantalla.</summary>
    private void ShowTimedMessage(string message, Color? color = null)
    {
        if (_powerMessageText == null)
            _powerMessageText = CreateRuntimeText("PowerMessage", 0.8f, 40f, new Vector2(900f, 120f));
        if (_powerMessageText == null) return;

        _powerMessageText.color = color ?? new Color(0.6f, 0.9f, 1f, 1f);
        _powerMessageText.text = message;
        _powerMessageText.gameObject.SetActive(true);
        _powerMessageTimer = powerMessageDuration;
    }

    /// <summary>Indicación fija "Pulsa F..." mientras el jugador está cerca del monolito.</summary>
    private void ShowInteractionPrompt(string text)
    {
        if (_promptText == null)
        {
            if (string.IsNullOrEmpty(text)) return;
            _promptText = CreateRuntimeText("InteractionPrompt", 0.22f, 36f, new Vector2(900f, 80f));
            if (_promptText == null) return;
        }

        bool show = !string.IsNullOrEmpty(text);
        if (show) _promptText.text = text;
        _promptText.gameObject.SetActive(show);
    }

    /// <summary>
    /// Crea un texto TMP por código (copiando la fuente de coinsText) para no depender
    /// de más objetos en la escena. anchorY es la altura relativa en pantalla (0-1).
    /// </summary>
    private TMP_Text CreateRuntimeText(string objectName, float anchorY, float fontSize, Vector2 size)
    {
        if (coinsText == null) return null;

        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(coinsText.transform.parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, anchorY);
        rt.anchorMax = new Vector2(0.5f, anchorY);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = coinsText.font;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.6f, 0.9f, 1f, 1f);
        tmp.raycastTarget = false;
        return tmp;
    }

    private void UpdateCoinsUI(int coins)
    {
        if (coinsText != null)
        {
            int target = GameManager.Instance != null ? GameManager.Instance.coinsToWin : 0;
            coinsText.text = $"Monedas: {coins} / {target}";
        }
    }

    private void UpdateLivesUI(int lives)
    {
        if (_hearts.Length > 0)
        {
            for (int i = 0; i < _hearts.Length; i++)
                _hearts[i].color = i < lives ? heartFullColor : heartEmptyColor;
            return;
        }

        if (livesText != null)
        {
            // Formato compatible con LiberationSans SDF (sin emojis)
            livesText.text = $"Vidas: x{lives}";
        }
    }

    // ============================================================
    // MEJORAS DE UI CONSTRUIDAS POR CÓDIGO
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

    /// <summary>Sustituye el texto "Vidas: x3" por corazones que se apagan al perder vidas.</summary>
    private void BuildHearts()
    {
        if (coinsText == null || GameManager.Instance == null) return;

        int count = Mathf.Max(1, GameManager.Instance.startingLives);
        Transform canvas = coinsText.transform.parent;

        // Mismo sitio donde estaba el texto de vidas: esquina superior derecha
        Vector2 anchor = new Vector2(1f, 1f);
        float step = heartSize + heartSpacing;
        float rightEdge = -28f;

        _hearts = new Image[count];
        for (int i = 0; i < count; i++)
        {
            // El primer corazón (más a la izquierda) es el último en apagarse
            float x = rightEdge - heartSize * 0.5f - (count - 1 - i) * step;
            Image heart = UIFactory.CreateImage("Corazon_" + (i + 1), canvas, anchor,
                new Vector2(x, -42f), new Vector2(heartSize, heartSize), UIFactory.HeartSprite(), heartFullColor);
            UIFactory.AddShadow(heart, 0.5f, 2f);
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

    /// <summary>Muestra una pantalla final con las estadísticas de la partida.</summary>
    private void ShowEndScreen(GameObject panel, EndScreenView view, EndScreenStyle style, string title, string body)
    {
        if (panel == null) return;
        panel.SetActive(true);
        if (_hud != null) _hud.gameObject.SetActive(false); // los indicadores no pintan nada en la pantalla final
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
