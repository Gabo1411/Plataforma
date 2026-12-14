using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Indicadores de habilidades en la parte baja de la pantalla. Una pieza de piedra con dos engarces,
/// cada uno con la runa del monolito grabada:
///  - Dash: un filete cian se rellena mientras se recarga; al terminar, la runa recupera su luz.
///  - Gravedad: la runa es una flecha hacia abajo; al invertir la gravedad se da la vuelta. Bloqueada
///    hasta tocar el monolito (runa apagada).
/// Los estados se distinguen por la orientación de la runa, el filete, el nombre y una luz muy tenue;
/// no hay efectos grandes. Se construye por código (ver UIManager) y se actualiza solo.
/// </summary>
public class AbilityHud : MonoBehaviour
{
    private class Socket
    {
        public RectTransform root;
        public Image disc, track, arc, glow, glyph, ping;
        public RectTransform glyphRt, pingRt;
        public RectTransform keyPlate;
        public TMP_Text keyText, label;
        public Color color;
        public float punch;          // 1 al recibir un golpe de atención, baja a 0
        public float pingTime = 99f; // segundos desde que salió la onda
        public float pop = 99f;      // segundos desde el encendido inicial
    }

    private static readonly Color DiscColor = new Color(0.055f, 0.065f, 0.092f, 1f);

    private const float SocketSize = 66f;
    private const float PingDuration = 0.55f;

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
    private float _invertedBlend;   // 0 = gravedad normal, 1 = invertida (transición suave)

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

        // Tinte muy suave en los bordes de la pantalla mientras la gravedad está invertida
        hud._edgeTint = UIFactory.CreateImage("Gravedad_Bordes", root.transform, new Vector2(0.5f, 0.5f), Vector2.zero,
            Vector2.zero, UIFactory.VignetteSprite(), Color.clear);
        UIArt.Stretch(hud._edgeTint.rectTransform);

        // Pieza de piedra que sostiene los dos engarces
        Vector2 anchor = new Vector2(0.5f, 0f);
        UIArt.Plate("Consola", root.transform, anchor, new Vector2(0f, 76f), new Vector2(262f, 112f),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.9f),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.5f));

        hud._dash = hud.CreateSocket(root.transform, "Dash", new Vector2(-62f, 92f), "Ctrl", RuneAtlas.Dash, UITheme.DashCyan);
        hud._gravity = hud.CreateSocket(root.transform, "Gravedad", new Vector2(62f, 92f), "E", RuneAtlas.Gravity, UITheme.GravityViolet);
        return hud;
    }

    private Socket CreateSocket(Transform parent, string name, Vector2 position, string key, int rune, Color color)
    {
        Vector2 anchor = new Vector2(0.5f, 0f);
        Vector2 mid = new Vector2(0.5f, 0.5f);
        var s = new Socket { color = color };

        s.root = UIFactory.CreateRect(name, parent, anchor, position, new Vector2(SocketSize, SocketSize));

        // Sombra bajo el engarce, para que parezca hundido en la piedra
        UIFactory.CreateImage("Sombra", s.root, mid, new Vector2(0f, -2f), new Vector2(SocketSize + 10f, SocketSize + 10f),
            UIFactory.GlowSprite(), new Color(0f, 0f, 0f, 0.55f));

        s.glow = UIFactory.CreateImage("Halo", s.root, mid, Vector2.zero, new Vector2(78f, 78f), UIFactory.GlowSprite(), Color.clear);
        s.disc = UIFactory.CreateImage("Disco", s.root, mid, Vector2.zero, new Vector2(SocketSize, SocketSize), UIArt.Disc(), DiscColor);
        s.track = UIFactory.CreateImage("Ranura", s.root, mid, Vector2.zero, new Vector2(SocketSize - 9f, SocketSize - 9f), UIArt.ThinRing(),
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.7f));

        s.arc = UIFactory.CreateImage("Recarga", s.root, mid, Vector2.zero, new Vector2(SocketSize - 9f, SocketSize - 9f), UIArt.ThinRing(), color);
        s.arc.type = Image.Type.Filled;
        s.arc.fillMethod = Image.FillMethod.Radial360;
        s.arc.fillOrigin = (int)Image.Origin360.Top;
        s.arc.fillClockwise = true;

        s.ping = UIFactory.CreateImage("Onda", s.root, mid, Vector2.zero, new Vector2(SocketSize - 9f, SocketSize - 9f), UIArt.ThinRing(), Color.clear);
        s.pingRt = s.ping.rectTransform;

        s.glyph = UIFactory.CreateImage("Runa", s.root, mid, Vector2.zero, new Vector2(40f, 40f), RuneAtlas.Get(rune), Color.white);
        s.glyph.preserveAspect = true;
        s.glyphRt = s.glyph.rectTransform;

        // Tecla: pequeña pieza de piedra apoyada en el borde inferior del engarce
        float keyWidth = key.Length > 1 ? 46f : 26f;
        s.keyPlate = UIArt.Plate("Tecla", s.root, mid, new Vector2(0f, -SocketSize * 0.5f - 3f), new Vector2(keyWidth, 20f),
            UITheme.BasaltRaised, null, true, 0f, 2.4f);
        TMP_Text keyText = UIFactory.CreateText("Texto", s.keyPlate, UITheme.Font, key, 14f, UITheme.Ivory, mid, new Vector2(0f, 0.5f), new Vector2(keyWidth, 20f));
        UITheme.Style(keyText, 14f, UITheme.Ivory, 3f);
        s.keyText = keyText;

        TMP_Text label = UIFactory.CreateText("Nombre", s.root, UITheme.Font, name, 15f, UITheme.IvoryDim, mid,
            new Vector2(0f, -SocketSize * 0.5f - 27f), new Vector2(120f, 22f));
        UITheme.Style(label, 15f, UITheme.IvoryDim, 4f);
        s.label = label;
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

        // Eventos: se usó el dash (golpe leve) y terminó la recarga (onda fina)
        if (dashing && !_wasDashing) s.punch = 1f;
        if (isReady && !_wasDashReady) { s.pingTime = 0f; s.punch = Mathf.Max(s.punch, 0.4f); }
        _wasDashing = dashing;
        _wasDashReady = isReady;

        s.arc.fillAmount = ready;
        s.arc.color = new Color(s.color.r, s.color.g, s.color.b, isReady ? 0.85f : 0.8f);
        s.track.color = new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, isReady ? 0.25f : 0.7f);

        Color glyph = isReady ? Color.Lerp(UITheme.Ivory, s.color, 0.4f) : Color.Lerp(UITheme.Ash, s.color, 0.25f);
        glyph.a = isReady ? 1f : 0.4f;
        s.glyph.color = glyph;

        float glow = isReady ? 0.09f + 0.025f * Mathf.Sin(_time * 2.2f) : 0f;
        s.glow.color = new Color(s.color.r, s.color.g, s.color.b, glow);
        s.disc.color = DiscColor;
        SetKey(s, isReady ? 1f : 0.5f);
        s.label.alpha = isReady ? 0.72f : 0.42f;

        ApplySocketMotion(s, dt);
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

        // Evento: el poder acaba de desbloquearse (la runa se enciende)
        if (unlocked && !_wasUnlocked)
        {
            s.pop = 0f;
            s.pingTime = 0f;
            s.punch = 0.6f;
        }
        _wasUnlocked = unlocked;

        // Evento: cambio de gravedad (onda fina, golpe leve y un destello suave en los bordes)
        if (unlocked && inverted != _wasInverted)
        {
            s.pingTime = 0f;
            s.punch = 0.7f;
            _flipPulse = 1f;
        }
        _wasInverted = inverted;
        s.pop += dt;
        _invertedBlend = Mathf.MoveTowards(_invertedBlend, inverted ? 1f : 0f, dt * 3.5f);

        if (!unlocked)
        {
            s.arc.fillAmount = 0f;
            s.track.color = new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.55f);
            s.glyph.color = new Color(UITheme.Ash.r, UITheme.Ash.g, UITheme.Ash.b, 0.24f);
            s.glow.color = Color.clear;
            s.disc.color = new Color(DiscColor.r * 0.85f, DiscColor.g * 0.85f, DiscColor.b * 0.85f, 1f);
            s.keyText.text = "?";
            SetKey(s, 0.4f);
            s.label.text = "Bloqueada";
            s.label.alpha = 0.38f;
            _glyphAngle = 0f;
            ApplySocketMotion(s, dt);
            return;
        }

        float ready = _player.GravityReadiness;
        bool isReady = ready >= 0.999f;

        // El filete está siempre completo salvo durante la breve espera entre cambios;
        // cuando la gravedad está invertida se queda más vivo
        s.arc.fillAmount = ready;
        s.arc.color = new Color(s.color.r, s.color.g, s.color.b, Mathf.Lerp(0.38f, 0.9f, _invertedBlend));
        s.track.color = new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.7f);

        // La runa se da la vuelta con la gravedad
        float target = inverted ? 180f : 0f;
        float remaining = Mathf.Abs(Mathf.DeltaAngle(_glyphAngle, target));
        _glyphAngle = Mathf.MoveTowardsAngle(_glyphAngle, target, 700f * dt * (0.4f + 0.6f * remaining / 180f + 0.2f));

        Color glyph = Color.Lerp(UITheme.Ivory, s.color, Mathf.Lerp(0.2f, 0.5f, _invertedBlend));
        glyph.a = isReady ? 1f : 0.6f;
        s.glyph.color = glyph;

        // Luz muy tenue: apenas se nota con la gravedad normal y algo más con la invertida
        float baseGlow = Mathf.Lerp(0.03f, 0.1f + 0.025f * Mathf.Sin(_time * 2.6f), _invertedBlend);
        float pop = Mathf.Clamp01(1f - s.pop / 0.9f);
        s.glow.color = new Color(s.color.r, s.color.g, s.color.b, Mathf.Clamp01(baseGlow + pop * 0.2f));
        s.disc.color = Color.Lerp(DiscColor, new Color(0.1f, 0.085f, 0.18f, 1f), _invertedBlend * 0.9f);

        s.keyText.text = "E";
        SetKey(s, isReady ? 1f : 0.5f);
        s.label.text = inverted ? "Invertida" : "Gravedad";
        s.label.alpha = Mathf.Lerp(0.72f, 0.95f, _invertedBlend);

        ApplySocketMotion(s, dt);
        if (s.pop < 0.6f)
        {
            // Al desbloquearse, la runa nace algo mayor y se asienta
            float k = s.pop / 0.6f;
            s.glyphRt.localScale = Vector3.one * Mathf.LerpUnclamped(1.35f, 1f, EaseOutBack(k));
        }
    }

    private static void SetKey(Socket s, float alpha)
    {
        Color c = UITheme.Ivory;
        c.a = alpha;
        s.keyText.color = c;
        foreach (Image img in s.keyPlate.GetComponentsInChildren<Image>())
        {
            Color ic = img.color;
            ic.a = img.name == "Sombra" ? 0.4f * alpha : (img.name == "Bisel" ? alpha : (img.name == "Piedra" ? 0.55f + 0.45f * alpha : ic.a));
            img.color = ic;
        }
    }

    // ------------------------------------------------------------------
    // COMUNES
    // ------------------------------------------------------------------

    /// <summary>Golpe de escala leve, onda fina y giro de la runa.</summary>
    private void ApplySocketMotion(Socket s, float dt)
    {
        s.punch = Mathf.MoveTowards(s.punch, 0f, dt * 5f);
        s.root.localScale = Vector3.one * (1f - 0.06f * s.punch * s.punch);

        s.pingTime += dt;
        float p = Mathf.Clamp01(s.pingTime / PingDuration);
        if (p < 1f)
        {
            s.pingRt.localScale = Vector3.one * Mathf.Lerp(1f, 1.5f, 1f - (1f - p) * (1f - p));
            s.ping.color = new Color(s.color.r, s.color.g, s.color.b, 0.5f * (1f - p));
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
        float target = 0.055f * _invertedBlend;
        _edgeAlpha = Mathf.Lerp(_edgeAlpha, target, 1f - Mathf.Exp(-5f * dt));

        _flipPulse = Mathf.MoveTowards(_flipPulse, 0f, dt * 2.2f);
        float alpha = _edgeAlpha + 0.13f * _flipPulse * _flipPulse;
        Color c = UITheme.GravityViolet;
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
