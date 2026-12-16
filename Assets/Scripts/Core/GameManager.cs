using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Singleton central que controla el flujo del juego:
/// monedas recogidas, vidas, estados de victoria/derrota.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState { Playing, Won, Lost }

    [Header("Configuración de Victoria")]
    [Tooltip("Cantidad total de monedas necesarias para ganar y salvar la isla (principales + las de gravedad invertida).")]
    public int coinsToWin = 20;

    [Header("Superpoder")]
    [Tooltip("Monedas principales que hay que recoger para encender las runas del monolito. Con las runas encendidas, el monolito concede la gravedad invertida.")]
    public int coinsToUnlockPower = 10;

    [Header("Configuración de Vidas")]
    [Tooltip("Cantidad de vidas con las que empieza el jugador.")]
    public int startingLives = 3;

    // Estado actual
    public GameState CurrentState { get; private set; } = GameState.Playing;
    public int CoinsCollected { get; private set; }
    public int CurrentLives { get; private set; }
    /// <summary>Las monedas principales ya se recogieron: las runas del monolito están encendidas.</summary>
    public bool RunesActive { get; private set; }
    /// <summary>El jugador ya interactuó con el monolito y tiene la gravedad invertida.</summary>
    public bool PowerUnlocked { get; private set; }
    /// <summary>Se recogieron todas las monedas: falta volver al monolito para terminar.</summary>
    public bool AllCoinsCollected { get; private set; }
    /// <summary>Monedas que hay en el nivel al empezar (las necesarias para ganar y las opcionales).</summary>
    public int TotalCoinsInLevel { get; private set; }
    /// <summary>Se recogieron TODAS las monedas del nivel, también las opcionales: final al 100 %.</summary>
    public bool AllLevelCoinsCollected { get; private set; }

    // Eventos para que la UI y otros sistemas reaccionen
    public System.Action<int> OnCoinsChanged;
    public System.Action<int> OnLivesChanged;
    public System.Action OnGameWon;
    public System.Action OnGameLost;
    public System.Action OnPowerUnlocked;
    public System.Action OnRunesActivated;
    public System.Action OnAllCoinsCollected;
    /// <summary>Se recogió la última moneda del nivel (solo si había monedas opcionales además de las necesarias).</summary>
    public System.Action OnAllLevelCoinsCollected;
    /// <summary>Texto de "Pulsa F para..." cerca del monolito. Null o vacío = ocultar.</summary>
    public System.Action<string> OnInteractionPromptChanged;

    void Awake()
    {
        // Singleton pattern
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Inicializar estado aquí (Awake) para que esté listo
        // antes de que UIManager.Start() lea los valores
        CurrentLives = startingLives;
        CoinsCollected = 0;
        RunesActive = false;
        PowerUnlocked = false;
        AllCoinsCollected = false;
        AllLevelCoinsCollected = false;
        CurrentState = GameState.Playing;
    }

    void Start()
    {
        TotalCoinsInLevel = FindObjectsOfType<Coin>().Length;

        // Asegurar que el cursor esté visible y el tiempo corra
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>
    /// Llamado por Coin.cs cuando el jugador recoge una moneda.
    /// </summary>
    public void CollectCoin()
    {
        if (CurrentState != GameState.Playing) return;

        CoinsCollected++;
        OnCoinsChanged?.Invoke(CoinsCollected);

        Debug.Log($"Moneda recogida: {CoinsCollected}/{coinsToWin}");

        // Al llegar a las monedas principales, se encienden las runas del monolito
        if (!RunesActive && CoinsCollected >= coinsToUnlockPower)
        {
            RunesActive = true;
            Debug.Log("Las runas del monolito se han encendido.");
            OnRunesActivated?.Invoke();
        }

        // Con todas las monedas, hay que volver al monolito para completar el juego
        if (!AllCoinsCollected && CoinsCollected >= coinsToWin)
        {
            AllCoinsCollected = true;
            Debug.Log("Todas las monedas recogidas: vuelve al monolito.");
            OnAllCoinsCollected?.Invoke();
        }

        // Con todas las monedas del nivel (incluidas las opcionales): final al 100 %
        if (!AllLevelCoinsCollected && TotalCoinsInLevel > coinsToWin && CoinsCollected >= TotalCoinsInLevel)
        {
            AllLevelCoinsCollected = true;
            Debug.Log("¡Todas las monedas del nivel recogidas!");
            OnAllLevelCoinsCollected?.Invoke();
        }
    }

    /// <summary>
    /// Llamado por el Monolith al interactuar con las runas encendidas.
    /// Concede la gravedad invertida. Devuelve false si no se puede (runas apagadas o ya concedido).
    /// </summary>
    public bool UnlockPower()
    {
        if (CurrentState != GameState.Playing || !RunesActive || PowerUnlocked) return false;

        PowerUnlocked = true;
        Debug.Log("¡Poder desbloqueado: Gravedad Invertida!");
        OnPowerUnlocked?.Invoke();
        return true;
    }

    /// <summary>
    /// Llamado por el Monolith cuando el jugador vuelve con todas las monedas.
    /// Completa el juego. Devuelve false si todavía faltan monedas.
    /// </summary>
    public bool CompleteGame()
    {
        if (CurrentState != GameState.Playing || !AllCoinsCollected) return false;

        PowerUnlocked = true;
        SetInteractionPrompt(null);
        WinGame();
        return true;
    }

    public void SetInteractionPrompt(string text)
    {
        OnInteractionPromptChanged?.Invoke(text);
    }

    /// <summary>
    /// Llamado por PlayerHealth cuando el jugador pierde una vida.
    /// Retorna true si el jugador aún tiene vidas, false si se acabaron.
    /// </summary>
    public bool LoseLife()
    {
        if (CurrentState != GameState.Playing) return false;

        CurrentLives--;
        OnLivesChanged?.Invoke(CurrentLives);

        Debug.Log($"Vida perdida. Vidas restantes: {CurrentLives}");

        if (CurrentLives <= 0)
        {
            LoseGame();
            return false;
        }

        return true; // Aún tiene vidas, puede hacer respawn
    }

    private void WinGame()
    {
        CurrentState = GameState.Won;
        Debug.Log("¡VICTORIA! ¡La isla ha sido salvada!");

        // Desbloquear cursor para interactuar con la UI
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;

        OnGameWon?.Invoke();
    }

    private void LoseGame()
    {
        CurrentState = GameState.Lost;
        Debug.Log("DERROTA. La isla fue destruida...");

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;

        OnGameLost?.Invoke();
    }

    /// <summary>Vuelve al menú principal: recarga el nivel desde cero y deja el menú abierto.</summary>
    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        MainMenu.SkipNext = false;   // al cargar la escena se muestra el menú principal
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>
    /// Reinicia el nivel actual desde cero (todas las vidas, monedas, etc.)
    /// </summary>
    public void RestartLevel()
    {
        Time.timeScale = 1f;
        MainMenu.SkipNext = true;   // al reiniciar no se vuelve a mostrar el menú principal
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
