using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Reproductor central de efectos de sonido. Se crea solo al empezar la partida y sobrevive a los reinicios de nivel.
///
/// Los sonidos se sintetizan por código (SfxSynth), así que no hace falta importar audio. Si quieres usar uno propio,
/// pon un clip en Assets/Resources/Audio con el nombre del efecto (Footstep, Jump, Land, Coin, MonolithAwaken,
/// PowerUnlock, GravityFlipOn, GravityFlipOff, Dash, LevelComplete) y tendrá prioridad sobre el sintetizado.
///
/// Uso desde otros scripts: GameAudio.Play(GameAudio.Sfx.Jump);
///
/// También reproduce la música de fondo (Resources/Music/treasure_hunter, "Treasure Hunter" de TAD, CC0) en bucle.
/// Entra con un fundido al empezar, no se reinicia al reiniciar el nivel y baja de volumen mientras el juego está
/// en pausa o en una pantalla final. Para cambiarla, sustituye ese archivo o cambia MusicResource.
/// </summary>
public class GameAudio : MonoBehaviour
{
    public enum Sfx
    {
        Footstep,
        Jump,
        Land,
        Coin,
        MonolithAwaken,   // se encienden las runas (monedas mínimas recogidas)
        PowerUnlock,      // el monolito concede la gravedad invertida
        GravityFlipOn,    // cambio a gravedad invertida
        GravityFlipOff,   // vuelta a la gravedad normal
        Dash,
        LevelComplete
    }

    /// <summary>Volumen base de cada efecto (se multiplica por el volumen con el que se pide).</summary>
    private static readonly float[] BaseVolume =
    {
        0.40f, // Footstep
        0.45f, // Jump
        0.65f, // Land
        0.55f, // Coin
        0.80f, // MonolithAwaken
        0.80f, // PowerUnlock
        0.60f, // GravityFlipOn
        0.60f, // GravityFlipOff
        0.55f, // Dash
        0.85f  // LevelComplete
    };

    private const int PoolSize = 10;
    private const int FootstepVariants = 4;

    // Música de fondo
    private const string MusicResource = "Music/treasure_hunter";
    private const float MusicVolume = 0.35f;       // por debajo de los efectos
    private const float MusicDuckedFactor = 0.3f;  // en pausa y pantallas finales
    private const float MusicFadeSpeed = 0.25f;    // volumen por segundo (fundido de entrada y de bajada)
    private AudioSource _music;

    // Volúmenes elegidos por el jugador en Opciones (0 a 1). Se guardan.
    private const string MusicPrefKey = "VolumenMusica";
    private const string SfxPrefKey = "VolumenEfectos";
    private static float _musicSetting = -1f, _sfxSetting = -1f;

    /// <summary>Volumen de la música elegido por el jugador (0 a 1).</summary>
    public static float MusicSetting
    {
        get
        {
            if (_musicSetting < 0f) _musicSetting = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPrefKey, 1f));
            return _musicSetting;
        }
        set
        {
            _musicSetting = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicPrefKey, _musicSetting);
        }
    }

    /// <summary>Volumen de los efectos de sonido elegido por el jugador (0 a 1).</summary>
    public static float SfxSetting
    {
        get
        {
            if (_sfxSetting < 0f) _sfxSetting = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxPrefKey, 1f));
            return _sfxSetting;
        }
        set
        {
            _sfxSetting = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxPrefKey, _sfxSetting);
        }
    }

    public static void SaveSettings()
    {
        PlayerPrefs.Save();
    }

    private static GameAudio _instance;
    private static bool _hooked;

    private AudioClip[][] _clips;
    private AudioSource[] _sources;
    private GameManager _subscribedTo;

    // Encadenado de monedas: recoger varias seguidas sube el tono
    private float _lastCoinTime = -10f;
    private int _coinCombo;
    private static readonly int[] ComboSemitones = { 0, 2, 4, 7, 9, 12 };

    // ============================================================
    // ARRANQUE
    // ============================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
        OnSceneReady();
        if (_hooked) return;
        _hooked = true;
        SceneManager.sceneLoaded += (scene, mode) => OnSceneReady();
    }

    private static void EnsureInstance()
    {
        if (_instance != null || !Application.isPlaying) return;

        GameObject go = new GameObject("GameAudio");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GameAudio>();
        _instance.Initialize();
    }

    /// <summary>En cada escena (también al reiniciar el nivel): sonidos del jugador y eventos del GameManager.</summary>
    private static void OnSceneReady()
    {
        if (_instance == null) return;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null && player.GetComponent<PlayerAudio>() == null)
            player.gameObject.AddComponent<PlayerAudio>();

        _instance.SubscribeToGame(GameManager.Instance);
    }

    private void Initialize()
    {
        var names = (Sfx[])System.Enum.GetValues(typeof(Sfx));
        _clips = new AudioClip[names.Length][];

        foreach (Sfx sfx in names)
            _clips[(int)sfx] = LoadClips(sfx);

        _sources = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f; // 2D: suena igual desde cualquier punto
            _sources[i] = s;
        }

        StartMusic();
    }

    private void StartMusic()
    {
        AudioClip clip = Resources.Load<AudioClip>(MusicResource);
        if (clip == null)
        {
            Debug.LogWarning("GameAudio: no se encontró la música Resources/" + MusicResource + ".");
            return;
        }

        _music = gameObject.AddComponent<AudioSource>();
        _music.clip = clip;
        _music.loop = true;
        _music.playOnAwake = false;
        _music.spatialBlend = 0f;
        _music.volume = 0f; // entra con un fundido (ver Update)
        _music.Play();
    }

    void Update()
    {
        if (_music == null) return;

        // Con el tiempo detenido (pausa o pantalla final) la música baja para que se oiga el resto
        // (en el menú principal no baja: ahí es lo único que suena)
        bool ducked = Time.timeScale <= 0f && !MainMenu.IsShowing;
        float target = MusicVolume * MusicSetting * (ducked ? MusicDuckedFactor : 1f);
        _music.volume = Mathf.MoveTowards(_music.volume, target, MusicFadeSpeed * Time.unscaledDeltaTime);
    }

    private static AudioClip[] LoadClips(Sfx sfx)
    {
        // Un clip propio en Resources/Audio tiene prioridad
        AudioClip custom = Resources.Load<AudioClip>("Audio/" + sfx);
        if (custom != null) return new[] { custom };

        switch (sfx)
        {
            case Sfx.Footstep:
                var steps = new AudioClip[FootstepVariants];
                for (int i = 0; i < steps.Length; i++)
                    steps[i] = MakeClip("Footstep" + i, SfxSynth.Footstep(100 + i * 17));
                return steps;
            case Sfx.Jump: return new[] { MakeClip("Jump", SfxSynth.Jump()) };
            case Sfx.Land: return new[] { MakeClip("Land", SfxSynth.Land()) };
            case Sfx.Coin: return new[] { MakeClip("Coin", SfxSynth.Coin()) };
            case Sfx.MonolithAwaken: return new[] { MakeClip("MonolithAwaken", SfxSynth.MonolithAwaken()) };
            case Sfx.PowerUnlock: return new[] { MakeClip("PowerUnlock", SfxSynth.PowerUnlock()) };
            case Sfx.GravityFlipOn: return new[] { MakeClip("GravityFlipOn", SfxSynth.GravityFlip(true)) };
            case Sfx.GravityFlipOff: return new[] { MakeClip("GravityFlipOff", SfxSynth.GravityFlip(false)) };
            case Sfx.Dash: return new[] { MakeClip("Dash", SfxSynth.Dash()) };
            default: return new[] { MakeClip("LevelComplete", SfxSynth.LevelComplete()) };
        }
    }

    private static AudioClip MakeClip(string name, float[] samples)
    {
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, SfxSynth.SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // ============================================================
    // EVENTOS DEL JUEGO
    // ============================================================

    private void SubscribeToGame(GameManager gm)
    {
        if (gm == _subscribedTo) return;

        // El GameManager anterior se destruye con su escena, pero lo soltamos por si acaso
        if (_subscribedTo != null)
        {
            _subscribedTo.OnRunesActivated -= HandleRunesActivated;
            _subscribedTo.OnPowerUnlocked -= HandlePowerUnlocked;
            _subscribedTo.OnGameWon -= HandleGameWon;
        }

        _subscribedTo = gm;
        if (gm == null) return;

        gm.OnRunesActivated += HandleRunesActivated;
        gm.OnPowerUnlocked += HandlePowerUnlocked;
        gm.OnGameWon += HandleGameWon;
    }

    private void HandleRunesActivated() { Play(Sfx.MonolithAwaken); }
    private void HandlePowerUnlocked() { Play(Sfx.PowerUnlock); }
    private void HandleGameWon() { Play(Sfx.LevelComplete); }

    // ============================================================
    // REPRODUCCIÓN
    // ============================================================

    /// <summary>Reproduce un efecto. volume y pitch multiplican los valores base del efecto.</summary>
    public static void Play(Sfx sfx, float volume = 1f, float pitch = 1f)
    {
        EnsureInstance();
        if (_instance == null) return;
        _instance.PlayInternal(sfx, volume, pitch);
    }

    /// <summary>Sonido de moneda: si se recogen varias seguidas, el tono va subiendo.</summary>
    public static void PlayCoin()
    {
        EnsureInstance();
        if (_instance == null) return;

        float now = Time.unscaledTime;
        _instance._coinCombo = now - _instance._lastCoinTime < 1.2f
            ? Mathf.Min(_instance._coinCombo + 1, ComboSemitones.Length - 1)
            : 0;
        _instance._lastCoinTime = now;

        float pitch = Mathf.Pow(2f, ComboSemitones[_instance._coinCombo] / 12f);
        _instance.PlayInternal(Sfx.Coin, 1f, pitch);
    }

    private void PlayInternal(Sfx sfx, float volume, float pitch)
    {
        if (_clips == null) return;
        AudioClip[] variants = _clips[(int)sfx];
        if (variants == null || variants.Length == 0) return;

        AudioClip clip = variants[variants.Length == 1 ? 0 : Random.Range(0, variants.Length)];
        AudioSource source = FreeSource();
        source.clip = clip;
        source.volume = Mathf.Clamp01(BaseVolume[(int)sfx] * volume * SfxSetting);
        source.pitch = pitch;
        source.Play();
    }

    /// <summary>Una fuente libre; si todas suenan, la que está más cerca de terminar.</summary>
    private AudioSource FreeSource()
    {
        AudioSource best = _sources[0];
        float bestRemaining = float.MaxValue;
        foreach (AudioSource s in _sources)
        {
            if (!s.isPlaying) return s;

            float remaining = s.clip != null ? (s.clip.length - s.time) / Mathf.Max(0.1f, s.pitch) : 0f;
            if (remaining < bestRemaining)
            {
                bestRemaining = remaining;
                best = s;
            }
        }
        return best;
    }
}
