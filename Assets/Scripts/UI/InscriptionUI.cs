using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Aviso "grabado en piedra" para los momentos del monolito (despertar de las runas, poder concedido...).
/// Una tablilla con tres runas que se encienden una a una, el título, un separador que se abre desde el centro
/// y una línea de texto. Un único barrido de luz cruza la piedra y los bordes de la pantalla se iluminan
/// apenas, con el color del aviso. Se ordena con Show() y se retira solo.
/// </summary>
public class InscriptionBanner : MonoBehaviour
{
    private const float Width = 660f;
    private const float Height = 156f;
    private const float TopOffset = 118f;
    private const float EnterTime = 0.5f;
    private const float ExitTime = 0.8f;

    private CanvasGroup _group;
    private RectTransform _root, _plateRt, _dividerRt;
    private TMP_Text _title, _subtitle;
    private readonly List<Image> _runes = new List<Image>();
    private readonly List<Image> _halos = new List<Image>();
    private Image _sweep, _edge;
    private RectTransform _sweepRt;

    private Color _accent = UITheme.RuneCyan;
    private float _t = 999f;
    private float _duration;
    private bool _active;

    /// <summary>Crea el aviso dentro del canvas (oculto hasta que se llame a Show).</summary>
    public static InscriptionBanner Build(Transform canvas)
    {
        GameObject go = new GameObject("InscripcionMonolito", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        InscriptionBanner b = go.AddComponent<InscriptionBanner>();
        b.Init();
        return b;
    }

    private void Init()
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        Vector2 top = new Vector2(0.5f, 1f);

        _root = (RectTransform)transform;
        UIArt.Stretch(_root);
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        // Luz ambiente en los bordes de la pantalla (muy tenue)
        _edge = UIFactory.CreateImage("LuzBordes", _root, mid, Vector2.zero, Vector2.zero, UIFactory.VignetteSprite(), Color.clear);
        UIArt.Stretch(_edge.rectTransform);

        // Tablilla
        RectTransform plate = UIArt.Plate("Tablilla", _root, top, new Vector2(0f, -TopOffset), new Vector2(Width, Height),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.92f), UITheme.RuneCyan);
        _plateRt = plate;

        // Barrido de luz, recortado a la tablilla
        RectTransform clip = UIFactory.CreateRect("Recorte", plate, mid, Vector2.zero, new Vector2(Width - 10f, Height - 10f));
        clip.gameObject.AddComponent<RectMask2D>();
        _sweep = UIFactory.CreateImage("Barrido", clip, mid, Vector2.zero, new Vector2(150f, Height * 1.6f), UIFactory.GlowSprite(), Color.clear);
        _sweepRt = _sweep.rectTransform;

        // Tres runas arriba (sus posiciones y runas se fijan en Show)
        for (int i = 0; i < 3; i++)
        {
            Image halo = UIFactory.CreateImage("Halo_" + i, plate, mid, new Vector2((i - 1) * 40f, 44f), new Vector2(58f, 58f), UIFactory.GlowSprite(), Color.clear);
            Image rune = UIFactory.CreateImage("Runa_" + i, plate, mid, new Vector2((i - 1) * 40f, 44f), new Vector2(26f, 26f), null, Color.clear);
            rune.preserveAspect = true;
            _halos.Add(halo);
            _runes.Add(rune);
        }

        _title = UIFactory.CreateText("Titulo", plate, UITheme.Font, "", 38f, UITheme.Ivory, mid, new Vector2(0f, 6f), new Vector2(Width - 60f, 50f));
        UITheme.Style(_title, 38f, UITheme.Ivory, 2f, true);
        _title.alignment = TextAlignmentOptions.Center;
        _title.enableWordWrapping = false;

        _dividerRt = UIArt.Divider("Separador", plate, mid, new Vector2(0f, -24f), 300f, UITheme.StoneLine);

        _subtitle = UIFactory.CreateText("Texto", plate, UITheme.Font, "", 22f, UITheme.IvoryDim, mid, new Vector2(0f, -47f), new Vector2(Width - 60f, 30f));
        UITheme.Style(_subtitle, 22f, UITheme.IvoryDim, 1.5f);
        _subtitle.enableWordWrapping = false;
    }

    /// <summary>
    /// Muestra el aviso. runes: índices de runa para las tres posiciones superiores (-1 = runa decorativa).
    /// </summary>
    public void Show(string title, string subtitle, Color accent, float duration, int[] runes = null)
    {
        _accent = accent;
        _duration = Mathf.Max(2f, duration);
        _title.text = title;
        _subtitle.text = subtitle;
        UIArt.SetInlay(_plateRt, new Color(accent.r, accent.g, accent.b, 0.4f));

        for (int i = 0; i < _runes.Count; i++)
        {
            int index = runes != null && i < runes.Length ? runes[i] : -1;
            _runes[i].sprite = index >= 0 ? RuneAtlas.Get(index) : RuneAtlas.Decor(i * 7 + 2);
        }

        _t = 0f;
        _active = true;
        Apply();
    }

    void Update()
    {
        Tick(Time.unscaledDeltaTime);
    }

    /// <summary>Avanza la animación dt segundos (público para poder probarlo).</summary>
    public void Tick(float dt)
    {
        if (!_active) return;
        _t += dt;
        Apply();
        if (_t >= _duration + ExitTime)
        {
            _active = false;
            _group.alpha = 0f;
        }
    }

    private static float EaseOutCubic(float x)
    {
        float k = 1f - Mathf.Clamp01(x);
        return 1f - k * k * k;
    }

    private void Apply()
    {
        float enter = EaseOutCubic(_t / EnterTime);
        float exit = Mathf.Clamp01((_t - _duration) / ExitTime);
        float visible = enter * (1f - exit * exit);

        _group.alpha = visible;
        _plateRt.anchoredPosition = new Vector2(0f, -TopOffset + (1f - enter) * 12f + exit * 8f);

        // Las runas se encienden una a una; después quedan con una luz estable
        for (int i = 0; i < _runes.Count; i++)
        {
            float local = Mathf.Clamp01((_t - 0.35f - i * 0.22f) / 0.35f);
            float flash = Mathf.Sin(Mathf.PI * local);
            float rune = Mathf.Lerp(0.18f, 0.95f, local);
            Color c = Color.Lerp(_accent, Color.white, flash * 0.35f);
            _runes[i].color = new Color(c.r, c.g, c.b, rune);
            _halos[i].color = new Color(_accent.r, _accent.g, _accent.b, 0.1f * local + 0.12f * flash);
        }

        // Separador: se abre desde el centro
        float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_t - 0.55f) / 0.5f));
        _dividerRt.localScale = new Vector3(open, 1f, 1f);

        // Título y texto
        _title.alpha = Mathf.Clamp01((_t - 0.2f) / 0.4f);
        _subtitle.alpha = Mathf.Clamp01((_t - 0.65f) / 0.5f) * 0.85f;

        // Un único barrido de luz de izquierda a derecha
        float sweepT = Mathf.Clamp01((_t - 0.3f) / 1.1f);
        _sweepRt.anchoredPosition = new Vector2(Mathf.Lerp(-Width * 0.6f, Width * 0.6f, sweepT), 0f);
        _sweep.color = new Color(_accent.r, _accent.g, _accent.b, 0.11f * Mathf.Sin(Mathf.PI * sweepT));

        // Luz ambiente en los bordes: sube y baja una sola vez
        float ambient = Mathf.Sin(Mathf.PI * Mathf.Clamp01(_t / (_duration * 0.8f)));
        _edge.color = new Color(_accent.r, _accent.g, _accent.b, 0.07f * ambient);
    }
}

/// <summary>
/// Indicación de interacción cerca del monolito. Dos formas, según el texto que llega del monolito:
///  - "Pulsa F para tocar el monolito": una pieza con la tecla grabada y la acción.
///  - "Las runas están apagadas (7/10 monedas)": el estado y una fina barra de progreso.
/// Aparece y desaparece con un fundido suave.
/// </summary>
public class InteractionPrompt : MonoBehaviour
{
    private static readonly Regex ActionPattern = new Regex(@"^\s*Pulsa\s+(\S+)\s+para\s+(.+?)\s*$", RegexOptions.IgnoreCase);
    private static readonly Regex ProgressPattern = new Regex(@"\s*\((\d+)\s*/\s*(\d+)[^)]*\)");

    private const float Bottom = 168f;

    private CanvasGroup _group;
    private RectTransform _plateRt, _keyRt, _barRoot;
    private TMP_Text _label, _keyText;
    private Image _barFill, _keyGlow;
    private float _target;
    private float _shown;
    private float _time;
    private float _progress, _progressTarget;
    private bool _action;
    private Image[] _plateImages;

    /// <summary>Crea la indicación dentro del canvas (oculta hasta que llegue un texto).</summary>
    public static InteractionPrompt Build(Transform canvas)
    {
        GameObject go = new GameObject("IndicacionMonolito", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        InteractionPrompt p = go.AddComponent<InteractionPrompt>();
        p.Init();
        return p;
    }

    private void Init()
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        Vector2 bottom = new Vector2(0.5f, 0f);

        RectTransform rt = (RectTransform)transform;
        UIArt.Stretch(rt);
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        _plateRt = UIArt.Plate("Pieza", rt, bottom, new Vector2(0f, Bottom), new Vector2(360f, 58f),
            new Color(UITheme.Basalt.r, UITheme.Basalt.g, UITheme.Basalt.b, 0.9f),
            new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.32f));

        _keyGlow = UIFactory.CreateImage("LuzTecla", _plateRt, mid, Vector2.zero, new Vector2(70f, 70f), UIFactory.GlowSprite(), Color.clear);
        _keyRt = UIArt.Plate("Tecla", _plateRt, mid, Vector2.zero, new Vector2(34f, 34f), UITheme.BasaltRaised,
            new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.7f), true, 0f, 1.6f);
        _keyText = UIFactory.CreateText("Texto", _keyRt, UITheme.Font, "F", 20f, UITheme.Ivory, mid, Vector2.zero, new Vector2(34f, 34f));
        UITheme.Style(_keyText, 20f, UITheme.Ivory, 0f);

        _label = UIFactory.CreateText("Texto", _plateRt, UITheme.Font, "", 26f, UITheme.Ivory, mid, Vector2.zero, new Vector2(320f, 36f));
        UITheme.Style(_label, 26f, UITheme.Ivory, 1f);
        _label.alignment = TextAlignmentOptions.Left;
        _label.enableWordWrapping = false;

        // Barra de progreso fina (solo en el modo "estado")
        _barRoot = UIFactory.CreateRect("Progreso", _plateRt, mid, new Vector2(0f, -22f), new Vector2(240f, 3f));
        UIFactory.CreateImage("Pista", _barRoot, mid, Vector2.zero, new Vector2(240f, 3f), null,
            new Color(UITheme.StoneLine.r, UITheme.StoneLine.g, UITheme.StoneLine.b, 0.8f));
        _barFill = UIFactory.CreateImage("Relleno", _barRoot, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(240f, 3f), null, UITheme.RuneCyan);
        _barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
        _barFill.rectTransform.anchoredPosition = Vector2.zero;

        _plateImages = _plateRt.GetComponentsInChildren<Image>(true);
    }

    /// <summary>Recibe el texto del monolito (null o vacío = ocultar).</summary>
    public void SetText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            _target = 0f;
            return;
        }

        _target = 1f;
        Match action = ActionPattern.Match(text);
        if (action.Success)
        {
            _action = true;
            _keyText.text = action.Groups[1].Value.ToUpperInvariant();
            _label.text = Capitalize(action.Groups[2].Value);
            _barRoot.gameObject.SetActive(false);
        }
        else
        {
            _action = false;
            Match progress = ProgressPattern.Match(text);
            string label = text;
            if (progress.Success)
            {
                float current = float.Parse(progress.Groups[1].Value);
                float total = Mathf.Max(1f, float.Parse(progress.Groups[2].Value));
                _progressTarget = Mathf.Clamp01(current / total);
                label = ProgressPattern.Replace(text, "").Trim();
            }
            else
            {
                _progressTarget = 0f;
            }
            _label.text = label;
            _barRoot.gameObject.SetActive(progress.Success);
        }

        Layout(action.Success);
    }

    private static string Capitalize(string s)
    {
        return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }

    /// <summary>Ajusta el ancho de la pieza al texto y coloca la tecla o la barra.</summary>
    private void Layout(bool action)
    {
        _label.ForceMeshUpdate();
        float textWidth = _label.preferredWidth;
        _keyRt.gameObject.SetActive(action);
        _keyGlow.gameObject.SetActive(action);

        if (action)
        {
            float width = 34f + 18f + textWidth + 36f;
            _plateRt.sizeDelta = new Vector2(width, 58f);
            _keyRt.anchoredPosition = new Vector2(-width * 0.5f + 17f + 20f, 0f);
            _keyGlow.rectTransform.anchoredPosition = _keyRt.anchoredPosition;
            _label.rectTransform.anchoredPosition = new Vector2(-width * 0.5f + 20f + 34f + 14f + textWidth * 0.5f, 0f);
            _label.rectTransform.sizeDelta = new Vector2(textWidth + 4f, 36f);
            _label.alignment = TextAlignmentOptions.Left;
            _label.color = UITheme.Ivory;
        }
        else
        {
            float width = Mathf.Max(260f, textWidth + 64f);
            _plateRt.sizeDelta = new Vector2(width, 66f);
            _label.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            _label.rectTransform.sizeDelta = new Vector2(textWidth + 4f, 32f);
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = UITheme.IvoryDim;
            float barWidth = Mathf.Min(width - 64f, 280f);
            _barRoot.sizeDelta = new Vector2(barWidth, 3f);
            foreach (RectTransform r in _barRoot)
                r.sizeDelta = new Vector2(barWidth, 3f);
            _barFill.rectTransform.anchoredPosition = Vector2.zero;
            _barRoot.anchoredPosition = new Vector2(0f, -21f);
        }
    }

    void Update()
    {
        Tick(Time.unscaledDeltaTime);
    }

    /// <summary>Avanza la animación dt segundos (público para poder probarlo).</summary>
    public void Tick(float dt)
    {
        _time += dt;
        _shown = Mathf.MoveTowards(_shown, _target, dt * 5f);
        float eased = _shown * _shown * (3f - 2f * _shown);
        _group.alpha = eased;
        _plateRt.anchoredPosition = new Vector2(0f, Bottom - (1f - eased) * 10f);

        if (!_action)
        {
            _progress = Mathf.Lerp(_progress, _progressTarget, 1f - Mathf.Exp(-8f * dt));
            float barWidth = _barRoot.sizeDelta.x;
            _barFill.rectTransform.sizeDelta = new Vector2(barWidth * _progress, 3f);
        }

        // La tecla respira muy despacio para invitar a pulsarla
        if (_action)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 2.2f);
            _keyGlow.color = new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.05f + 0.07f * pulse);
        }
    }
}
