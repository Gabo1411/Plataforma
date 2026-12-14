using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Indicadores de habilidades en la parte baja de la pantalla. Cada habilidad es un engarce de piedra
/// con la runa del monolito grabada en el centro:
///  - Dash: un anillo se rellena mientras se recarga; al terminar, la runa se enciende y una onda lo avisa.
///  - Gravedad: bloqueada (runa apagada) hasta tocar el monolito; después la runa se da la vuelta
///    cuando la gravedad está invertida, y los bordes de la pantalla se tiñen de violeta mientras dura.
/// Se construye por código (ver UIManager) y se actualiza solo.
/// </summary>
public class AbilityHud : MonoBehaviour
{
    private class Socket
    {
        public RectTransform root;
        public Image plate, track, arc, glow, glyph, ping, keycap;
        public RectTransform glyphRt, pingRt;
        public TMP_Text keyText, label;
        public Color color;
        public float punch;          // 1 al recibir un golpe de atención, baja a 0
        public float pingTime = 99f; // segundos desde que salió la onda
        public float pop = 99f;      // segundos desde el encendido inicial
    }

    private static readonly Color DashColor = new Color(0.37f, 0.82f, 1f, 1f);
    private static readonly Color GravityColor = new Color(0.64f, 0.54f, 1f, 1f);
    private static readonly Color PlateColor = new Color(0.045f, 0.055f, 0.08f, 0.86f);
    private static readonly Color DimGlyph = new Color(0.55f, 0.6f, 0.7f, 1f);

    private const float SocketSize = 84f;
    private const float PingDuration = 0.5f;

    private Socket _dash;
    private Socket _gravity;
    private Image _edgeTint;
    private PlayerMovement _player;

    private float _time;
    private bool _wasDashReady = true;
    private bool _wasDashing;
    private bool _wasUnlocked;
    private bool _wasInverted;
    private float _flipPulse;
    private float _glyphAngle;
    private float _edgeAlpha;

    /// <summary>Crea los indicadores dentro del canvas indicado.</summary>
    public static AbilityHud Build(Transform canvas, TMP_FontAsset font, PlayerMovement player)
    {
        GameObject root = new GameObject("AbilityHud", typeof(RectTransform));
        root.transform.SetParent(canvas, false);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        AbilityHud hud = root.AddComponent<AbilityHud>();
        hud._player = player;

        // Tinte de los bordes de la pantalla: avisa de que la gravedad está invertida
        hud._edgeTint = UIFactory.CreateImage("Gravedad_Bordes", root.transform, new Vector2(0.5f, 0.5f), Vector2.zero,
            Vector2.zero, UIFactory.VignetteSprite(), Color.clear);
        RectTransform et = hud._edgeTint.rectTransform;
        et.anchorMin = Vector2.zero;
        et.anchorMax = Vector2.one;
        et.offsetMin = Vector2.zero;
        et.offsetMax = Vector2.zero;

        hud._dash = hud.CreateSocket(root.transform, font, "Dash", new Vector2(-66f, 98f), "Ctrl", RuneAtlas.Dash, DashColor);
        hud._gravity = hud.CreateSocket(root.transform, font, "Gravedad", new Vector2(66f, 98f), "E", RuneAtlas.Gravity, GravityColor);
        return hud;
    }

    private Socket CreateSocket(Transform parent, TMP_FontAsset font, string name, Vector2 position, string key, int rune, Color color)
    {
        Vector2 anchor = new Vector2(0.5f, 0f);
        Vector2 mid = new Vector2(0.5f, 0.5f);
        var s = new Socket { color = color };

        s.root = UIFactory.CreateRect(name, parent, anchor, position, new Vector2(SocketSize, SocketSize));

        s.glow = UIFactory.CreateImage("Halo", s.root, mid, Vector2.zero, new Vector2(150f, 150f), UIFactory.GlowSprite(), Color.clear);
        s.plate = UIFactory.CreateImage("Piedra", s.root, mid, Vector2.zero, new Vector2(SocketSize, SocketSize), UIFactory.CircleSprite(), PlateColor);
        s.track = UIFactory.CreateImage("Pista", s.root, mid, Vector2.zero, new Vector2(SocketSize - 2f, SocketSize - 2f), UIFactory.RingSprite(), new Color(1f, 1f, 1f, 0.12f));

        s.arc = UIFactory.CreateImage("Recarga", s.root, mid, Vector2.zero, new Vector2(SocketSize - 2f, SocketSize - 2f), UIFactory.RingSprite(), color);
        s.arc.type = Image.Type.Filled;
        s.arc.fillMethod = Image.FillMethod.Radial360;
        s.arc.fillOrigin = (int)Image.Origin360.Top;
        s.arc.fillClockwise = true;

        s.ping = UIFactory.CreateImage("Onda", s.root, mid, Vector2.zero, new Vector2(SocketSize, SocketSize), UIFactory.RingSprite(), Color.clear);
        s.pingRt = s.ping.rectTransform;

        s.glyph = UIFactory.CreateImage("Runa", s.root, mid, Vector2.zero, new Vector2(46f, 46f), RuneAtlas.Get(rune), Color.white);
        s.glyph.preserveAspect = true;
        s.glyphRt = s.glyph.rectTransform;

        // Tecla: pequeña etiqueta apoyada en el borde inferior del engarce
        float keyWidth = key.Length > 1 ? 50f : 30f;
        s.keycap = UIFactory.CreateImage("Tecla", s.root, mid, new Vector2(0f, -SocketSize * 0.5f - 2f), new Vector2(keyWidth, 24f),
            UIFactory.RoundedSprite(), new Color(0.93f, 0.95f, 1f, 0.95f));
        s.keycap.type = Image.Type.Sliced;
        s.keycap.pixelsPerUnitMultiplier = 3f;
        s.keyText = UIFactory.CreateText("TeclaTexto", s.keycap.transform, font, key, 16f, new Color(0.08f, 0.09f, 0.13f, 1f),
            mid, Vector2.zero, new Vector2(keyWidth, 24f), FontStyles.Bold);

        s.label = UIFactory.CreateText("Nombre", s.root, font, name, 16f, new Color(1f, 1f, 1f, 0.78f),
            mid, new Vector2(0f, -SocketSize * 0.5f - 28f), new Vector2(150f, 24f));
        UIFactory.AddShadow(s.label, 0.7f, 1.5f);
        return s;
    }

    void Update()
    {
        Tick(Time.unscaledDeltaTime);
    }

    /// <summary>Avanza la animación dt segundos (se llama cada frame; público para poder probarlo).</summary>
    public void Tick(float dt)
    {
        if (_player == null) return;
        _time += dt;

        UpdateDash(dt);
        UpdateGravity(dt);
        UpdateEdgeTint(dt);
    }

    // ------------------------------------------------------------------
    // DASH
    // ------------------------------------------------------------------

    private void UpdateDash(float dt)
    {
        Socket s = _dash;
        float ready = _player.DashReadiness;
        bool isReady = ready >= 0.999f;
        bool dashing = _player.IsDashing;

        // Eventos: se usó el dash (golpe) y terminó la recarga (onda)
        if (dashing && !_wasDashing) s.punch = 1f;
        if (isReady && !_wasDashReady) { s.pingTime = 0f; s.punch = Mathf.Max(s.punch, 0.5f); }
        _wasDashing = dashing;
        _wasDashReady = isReady;

        s.arc.fillAmount = ready;
        s.arc.color = isReady ? s.color : new Color(s.color.r, s.color.g, s.color.b, 0.9f);
        s.track.color = new Color(1f, 1f, 1f, isReady ? 0f : 0.14f);

        Color glyph = isReady ? Color.Lerp(Color.white, s.color, 0.25f) : Color.Lerp(DimGlyph, s.color, 0.3f);
        glyph.a = isReady ? 1f : 0.42f;
        s.glyph.color = glyph;

        float glow = isReady ? 0.2f + 0.07f * Mathf.Sin(_time * 3f) : 0f;
        s.glow.color = new Color(s.color.r, s.color.g, s.color.b, glow);
        s.plate.color = PlateColor;
        s.keyText.alpha = 1f;
        s.keycap.color = new Color(0.93f, 0.95f, 1f, isReady ? 0.95f : 0.5f);
        s.label.alpha = isReady ? 0.8f : 0.5f;

        ApplySocketMotion(s, dt, 1f);
    }

    // ------------------------------------------------------------------
    // GRAVEDAD
    // ------------------------------------------------------------------

    private void UpdateGravity(float dt)
    {
        Socket s = _gravity;
        GameManager gm = GameManager.Instance;
        bool unlocked = gm != null && gm.PowerUnlocked;
        bool inverted = unlocked && _player.IsGravityInverted;

        // Evento: el poder acaba de desbloquearse (la runa se enciende con un golpe de luz)
        if (unlocked && !_wasUnlocked)
        {
            s.pop = 0f;
            s.pingTime = 0f;
            s.punch = 1f;
        }
        _wasUnlocked = unlocked;

        // Evento: cambio de gravedad (onda, golpe y destello en los bordes)
        if (unlocked && inverted != _wasInverted)
        {
            s.pingTime = 0f;
            s.punch = 1f;
            _flipPulse = 1f;
        }
        _wasInverted = inverted;
        s.pop += dt;

        if (!unlocked)
        {
            s.arc.fillAmount = 0f;
            s.track.color = new Color(1f, 1f, 1f, 0.1f);
            s.glyph.color = new Color(DimGlyph.r, DimGlyph.g, DimGlyph.b, 0.2f);
            s.glow.color = Color.clear;
            s.plate.color = new Color(PlateColor.r * 0.8f, PlateColor.g * 0.8f, PlateColor.b * 0.8f, 0.7f);
            s.keyText.text = "?";
            s.keycap.color = new Color(0.93f, 0.95f, 1f, 0.35f);
            s.keyText.alpha = 0.6f;
            s.label.text = "Bloqueada";
            s.label.alpha = 0.4f;
            _glyphAngle = 0f;
            ApplySocketMotion(s, dt, 1f);
            return;
        }

        float ready = _player.GravityReadiness;
        bool isReady = ready >= 0.999f;

        s.arc.fillAmount = ready;
        s.arc.color = new Color(s.color.r, s.color.g, s.color.b, isReady ? 1f : 0.9f);
        s.track.color = new Color(1f, 1f, 1f, isReady ? 0f : 0.14f);

        // La runa se da la vuelta con la gravedad
        _glyphAngle = Mathf.MoveTowardsAngle(_glyphAngle, inverted ? 180f : 0f, 700f * dt * (0.4f + 0.6f * Mathf.Abs(Mathf.DeltaAngle(_glyphAngle, inverted ? 180f : 0f)) / 180f + 0.2f));

        Color glyph = Color.Lerp(Color.white, s.color, inverted ? 0.55f : 0.2f);
        glyph.a = isReady ? 1f : 0.55f;
        s.glyph.color = glyph;

        float baseGlow = inverted ? 0.34f + 0.1f * Mathf.Sin(_time * 3.2f) : 0.14f;
        float pop = Mathf.Clamp01(1f - s.pop / 0.9f);
        s.glow.color = new Color(s.color.r, s.color.g, s.color.b, Mathf.Clamp01(baseGlow + pop * 0.6f));
        s.plate.color = inverted
            ? Color.Lerp(PlateColor, new Color(0.18f, 0.12f, 0.35f, 0.92f), 0.8f)
            : PlateColor;

        s.keyText.text = "E";
        s.keyText.alpha = 1f;
        s.keycap.color = new Color(0.93f, 0.95f, 1f, isReady ? 0.95f : 0.5f);
        s.label.text = inverted ? "Invertida" : "Gravedad";
        s.label.alpha = inverted ? 1f : 0.8f;

        ApplySocketMotion(s, dt, 1f);
        if (s.pop < 0.6f)
        {
            // Al desbloquearse, la runa nace grande y se asienta
            float k = s.pop / 0.6f;
            s.glyphRt.localScale = Vector3.one * Mathf.LerpUnclamped(1.7f, 1f, EaseOutBack(k));
        }
    }

    // ------------------------------------------------------------------
    // COMUNES
    // ------------------------------------------------------------------

    /// <summary>Golpe de escala, onda expansiva y giro de la runa.</summary>
    private void ApplySocketMotion(Socket s, float dt, float scale)
    {
        s.punch = Mathf.MoveTowards(s.punch, 0f, dt * 5f);
        s.root.localScale = Vector3.one * (scale * (1f - 0.1f * s.punch * s.punch));

        s.pingTime += dt;
        float p = Mathf.Clamp01(s.pingTime / PingDuration);
        if (p < 1f)
        {
            s.pingRt.localScale = Vector3.one * Mathf.Lerp(1f, 1.75f, 1f - (1f - p) * (1f - p));
            s.ping.color = new Color(s.color.r, s.color.g, s.color.b, 0.85f * (1f - p));
        }
        else
        {
            s.ping.color = Color.clear;
        }

        s.glyphRt.localScale = Vector3.one;
        s.glyphRt.localRotation = Quaternion.Euler(0f, 0f, s == _gravity ? _glyphAngle : 0f);
    }

    private void UpdateEdgeTint(float dt)
    {
        bool inverted = _wasInverted;
        float target = inverted ? 0.17f + 0.03f * Mathf.Sin(_time * 2.4f) : 0f;
        _edgeAlpha = Mathf.Lerp(_edgeAlpha, target, 1f - Mathf.Exp(-6f * dt));

        _flipPulse = Mathf.MoveTowards(_flipPulse, 0f, dt * 2.6f);
        float alpha = _edgeAlpha + 0.4f * _flipPulse * _flipPulse;
        Color c = GravityColor;
        _edgeTint.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float k = x - 1f;
        return 1f + c3 * k * k * k + c1 * k * k;
    }
}
