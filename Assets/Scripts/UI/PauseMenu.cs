using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Menú de pausa (tecla P). Detiene el juego y deja elegir si la cámara se da la vuelta junto al personaje
/// cuando se invierte la gravedad. La elección se guarda y se recuerda en la siguiente partida.
/// Usa el mismo lenguaje visual que el resto de la interfaz (piedra grabada, Marcellus, runas).
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private const float PanelWidth = 600f;
    private const float PanelHeight = 396f;
    private const float SwitchWidth = 84f;
    private const float SwitchHeight = 36f;

    private CanvasGroup _group;
    private RectTransform _panelRt;
    private Image _dim;
    private Image _switchTrack, _switchGlow, _knob;
    private RectTransform _knobRt;
    private RectTransform _switchPlate;
    private TMP_Text _stateText, _hintText;
    private Button _switchButton, _continueButton;

    private bool _open;
    private float _shown;
    private float _knobPos;           // 0 = desactivada, 1 = activada
    private bool _flipOn = true;
    private bool _previousCanMove = true;
    private CursorLockMode _previousLock;
    private bool _previousCursorVisible;

    public bool IsOpen => _open;

    /// <summary>Crea el menú dentro del canvas (oculto hasta pulsar P).</summary>
    public static PauseMenu Build(Transform canvas)
    {
        GameObject go = new GameObject("MenuPausa", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        PauseMenu menu = go.AddComponent<PauseMenu>();
        menu.Init();
        return menu;
    }

    private void Init()
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform root = (RectTransform)transform;
        UIArt.Stretch(root);
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        // Fondo atenuado con viñeta
        _dim = UIFactory.CreateImage("Atenuado", root, mid, Vector2.zero, Vector2.zero, null, new Color(0.02f, 0.025f, 0.04f, 0.62f));
        UIArt.Stretch(_dim.rectTransform);
        _dim.raycastTarget = true; // bloquea los clics hacia lo que haya detrás
        Image vignette = UIFactory.CreateImage("Vineta", root, mid, Vector2.zero, Vector2.zero, UIFactory.VignetteSprite(), new Color(0f, 0f, 0f, 0.5f));
        UIArt.Stretch(vignette.rectTransform);

        // Placa de piedra
        _panelRt = UIArt.Plate("Placa", root, mid, Vector2.zero, new Vector2(PanelWidth, PanelHeight),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.96f),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.6f));

        TMP_Text title = UIFactory.CreateText("Titulo", _panelRt, UITheme.Font, "Pausa", 50f, UITheme.Ivory, mid,
            new Vector2(0f, 136f), new Vector2(PanelWidth - 80f, 64f));
        UITheme.Style(title, 50f, UITheme.Ivory, 2f, true);

        UIArt.Divider("Separador", _panelRt, mid, new Vector2(0f, 96f), 320f, UITheme.StoneLine);

        // Opción: la cámara gira con el personaje
        TMP_Text label = UIFactory.CreateText("Opcion", _panelRt, UITheme.Font, "Cámara que gira", 30f, UITheme.Ivory, mid,
            new Vector2(-PanelWidth * 0.5f + 40f + 170f, 40f), new Vector2(340f, 40f));
        UITheme.Style(label, 30f, UITheme.Ivory, 0.5f);
        label.alignment = TextAlignmentOptions.Left;
        label.enableWordWrapping = false;

        _hintText = UIFactory.CreateText("Descripcion", _panelRt, UITheme.Font, "", 22f, UITheme.IvoryDim, mid,
            new Vector2(-PanelWidth * 0.5f + 40f + 170f, -26f), new Vector2(340f, 64f));
        UITheme.Style(_hintText, 22f, UITheme.IvoryDim, 0.3f);
        _hintText.alignment = TextAlignmentOptions.TopLeft;
        _hintText.rectTransform.pivot = new Vector2(0.5f, 1f);
        _hintText.rectTransform.anchoredPosition = new Vector2(-PanelWidth * 0.5f + 40f + 170f, 20f);
        _hintText.lineSpacing = 6f;

        BuildSwitch(_panelRt, new Vector2(PanelWidth * 0.5f - 40f - SwitchWidth * 0.5f, 44f));

        // Botón continuar
        _continueButton = BuildButton(_panelRt, "Continuar", new Vector2(-140f, -112f), new Vector2(250f, 56f));
        _continueButton.onClick.AddListener(Close);

        Button menuButton = BuildButton(_panelRt, "Menú principal", new Vector2(140f, -112f), new Vector2(250f, 56f));
        menuButton.onClick.AddListener(() =>
        {
            if (GameManager.Instance != null) GameManager.Instance.GoToMainMenu();
        });

        TMP_Text footer = UIFactory.CreateText("Pista", _panelRt, UITheme.Font, "P o Esc para continuar", 20f, UITheme.IvoryDim, mid,
            new Vector2(0f, -164f), new Vector2(PanelWidth - 80f, 28f));
        UITheme.Style(footer, 20f, new Color(UITheme.Ivory.r, UITheme.Ivory.g, UITheme.Ivory.b, 0.45f), 2f);
    }

    /// <summary>Interruptor de piedra: una ranura con un disco que se desliza; cian cuando está activado.</summary>
    private void BuildSwitch(RectTransform parent, Vector2 position)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        _switchPlate = UIFactory.CreateRect("Interruptor", parent, mid, position, new Vector2(SwitchWidth, SwitchHeight));

        _switchGlow = UIFactory.CreateImage("Luz", _switchPlate, mid, Vector2.zero, new Vector2(SwitchWidth + 40f, SwitchHeight + 40f),
            UIFactory.GlowSprite(), Color.clear);

        _switchTrack = UIFactory.CreateImage("Ranura", _switchPlate, mid, Vector2.zero, new Vector2(SwitchWidth, SwitchHeight), UIArt.PlateFill(), UITheme.Basalt);
        _switchTrack.type = Image.Type.Sliced;
        _switchTrack.pixelsPerUnitMultiplier = 2.6f;
        _switchTrack.raycastTarget = true;

        Image bevel = UIFactory.CreateImage("Bisel", _switchPlate, mid, Vector2.zero, new Vector2(SwitchWidth, SwitchHeight), UIArt.PlateBevel(), Color.white);
        bevel.type = Image.Type.Sliced;
        bevel.pixelsPerUnitMultiplier = 2.6f;

        _knob = UIFactory.CreateImage("Disco", _switchPlate, mid, Vector2.zero, new Vector2(SwitchHeight - 8f, SwitchHeight - 8f), UIArt.Disc(), UITheme.Ivory);
        _knobRt = _knob.rectTransform;

        _switchButton = _switchPlate.gameObject.AddComponent<Button>();
        _switchButton.targetGraphic = _switchTrack;
        ColorBlock colors = _switchButton.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        _switchButton.colors = colors;
        _switchButton.onClick.AddListener(ToggleFlip);

        _stateText = UIFactory.CreateText("Estado", parent, UITheme.Font, "", 20f, UITheme.IvoryDim, mid,
            position + new Vector2(0f, -34f), new Vector2(160f, 26f));
        UITheme.Style(_stateText, 20f, UITheme.IvoryDim, 2f);
    }

    private Button BuildButton(RectTransform parent, string text, Vector2 position, Vector2 size)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform rt = UIFactory.CreateRect("Boton_" + text, parent, mid, position, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = UIArt.PlateFill();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1.5f;
        img.color = UITheme.BasaltRaised;

        Image bevel = UIFactory.CreateImage("Bisel", rt, mid, Vector2.zero, Vector2.zero, UIArt.PlateBevel(), Color.white);
        bevel.type = Image.Type.Sliced;
        bevel.pixelsPerUnitMultiplier = 1.5f;
        UIArt.Stretch(bevel.rectTransform);
        Image inlay = UIFactory.CreateImage("Filete", rt, mid, Vector2.zero, Vector2.zero, UIArt.PlateFrame(),
            new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.75f));
        inlay.type = Image.Type.Sliced;
        inlay.pixelsPerUnitMultiplier = 1.5f;
        UIArt.Stretch(inlay.rectTransform);

        TMP_Text label = UIFactory.CreateText("Texto", rt, UITheme.Font, text, 27f, UITheme.Ivory, mid, Vector2.zero, size);
        UITheme.Style(label, 27f, UITheme.Ivory, 1.5f);

        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.fadeDuration = 0.12f;
        button.colors = colors;
        return button;
    }

    // ------------------------------------------------------------------
    // ABRIR / CERRAR
    // ------------------------------------------------------------------

    void Update()
    {
        GameManager gm = GameManager.Instance;
        bool playing = gm == null || gm.CurrentState == GameManager.GameState.Playing;

        if (_open && !playing) Close();   // una pantalla final tiene prioridad

        if (playing && !MainMenu.IsShowing && (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)))
        {
            if (_open) Close();
            else Open();
        }

        Tick(Time.unscaledDeltaTime);
    }

    /// <summary>Abre el menú y detiene el juego.</summary>
    public void Open()
    {
        if (_open) return;
        _open = true;

        _flipOn = CurrentFlipSetting();
        _knobPos = _flipOn ? 1f : 0f;
        RefreshTexts();

        // Se detiene el juego y se libera el cursor; se recuerda cómo estaba todo para dejarlo igual al cerrar
        _previousLock = Cursor.lockState;
        _previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            _previousCanMove = player.CanMove;
            player.CanMove = false;   // así no se acumulan saltos ni cambios de gravedad pulsados durante la pausa
        }

        _group.blocksRaycasts = true;
        _group.interactable = true;
    }

    /// <summary>Cierra el menú y reanuda el juego.</summary>
    public void Close()
    {
        if (!_open) return;
        _open = false;

        GameManager gm = GameManager.Instance;
        bool playing = gm == null || gm.CurrentState == GameManager.GameState.Playing;
        if (playing)
        {
            // Se deja todo como estaba antes de abrir el menú
            Time.timeScale = 1f;
            Cursor.lockState = _previousLock;
            Cursor.visible = _previousCursorVisible;

            PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
            if (player != null) player.CanMove = _previousCanMove;
        }

        _group.blocksRaycasts = false;
        _group.interactable = false;
    }

    private static bool CurrentFlipSetting()
    {
        GravityCamera camera = GravityCamera.Current;
        if (camera != null) return camera.FlipWithGravity;
        return !PlayerPrefs.HasKey(GravityCamera.PreferenceKey) || PlayerPrefs.GetInt(GravityCamera.PreferenceKey) == 1;
    }

    private void ToggleFlip()
    {
        _flipOn = !_flipOn;

        GravityCamera camera = GravityCamera.Current;
        if (camera != null)
        {
            camera.FlipWithGravity = _flipOn;
        }
        else
        {
            PlayerPrefs.SetInt(GravityCamera.PreferenceKey, _flipOn ? 1 : 0);
            PlayerPrefs.Save();
        }
        RefreshTexts();
    }

    private void RefreshTexts()
    {
        _stateText.text = _flipOn ? "Activada" : "Desactivada";
        _hintText.text = _flipOn
            ? "Con la gravedad invertida, la cámara se da la vuelta junto al personaje."
            : "La cámara se mantiene derecha aunque inviertas la gravedad.";
    }

    // ------------------------------------------------------------------
    // ANIMACIÓN
    // ------------------------------------------------------------------

    /// <summary>Avanza las transiciones dt segundos (público para poder probarlo).</summary>
    public void Tick(float dt)
    {
        _shown = Mathf.MoveTowards(_shown, _open ? 1f : 0f, dt * 6f);
        float eased = _shown * _shown * (3f - 2f * _shown);
        _group.alpha = eased;
        _panelRt.localScale = Vector3.one * (0.97f + 0.03f * eased);

        _knobPos = Mathf.MoveTowards(_knobPos, _flipOn ? 1f : 0f, dt * 7f);
        float k = _knobPos * _knobPos * (3f - 2f * _knobPos);
        float travel = (SwitchWidth - SwitchHeight) * 0.5f;
        _knobRt.anchoredPosition = new Vector2(Mathf.Lerp(-travel, travel, k), 0f);

        // Activado: la ranura se tiñe de cian apagado y el disco se enciende; desactivado: piedra oscura y disco ceniza
        Color off = UITheme.Basalt;
        Color on = new Color(0.1f, 0.26f, 0.3f, 1f);
        _switchTrack.color = Color.Lerp(off, on, k);
        _knob.color = Color.Lerp(UITheme.Ash, UITheme.Ivory, k);
        _switchGlow.color = new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.12f * k);
        Color text = Color.Lerp(UITheme.IvoryDim, UITheme.RuneCyan, k * 0.8f);
        _stateText.color = text;
    }
}
