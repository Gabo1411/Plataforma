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

    private TMP_Text _powerMessageText;
    private TMP_Text _promptText;
    private float _powerMessageTimer;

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

    /// <summary>Aviso temporal en la parte alta de la pantalla.</summary>
    private void ShowTimedMessage(string message)
    {
        if (_powerMessageText == null)
            _powerMessageText = CreateRuntimeText("PowerMessage", 0.8f, 40f, new Vector2(900f, 120f));
        if (_powerMessageText == null) return;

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
        if (livesText != null)
        {
            // Formato compatible con LiberationSans SDF (sin emojis)
            livesText.text = $"Vidas: x{lives}";
        }
    }

    private void ShowWinScreen()
    {
        if (winPanel != null)
        {
            winPanel.SetActive(true);
            if (winMessageText != null)
                winMessageText.text = "SALVASTE LA ISLA!\nLas monedas ancestrales han restaurado\nel equilibrio de la isla.";
        }
    }

    private void ShowLoseScreen()
    {
        if (losePanel != null)
        {
            losePanel.SetActive(true);
            if (loseMessageText != null)
                loseMessageText.text = "LA ISLA FUE DESTRUIDA...\nNo lograste reunir las monedas a tiempo.\nIntentar de nuevo?";
        }
    }

    private void OnRestartClicked()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.RestartLevel();
    }
}
