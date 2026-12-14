using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Indicadores de habilidades en la parte baja de la pantalla:
///  - Dash: se rellena mientras se recarga y brilla cuando está listo.
///  - Gravedad invertida: bloqueada hasta tocar el monolito; después muestra
///    si está lista o activa.
/// Se construye por código (ver UIManager) y se actualiza solo.
/// </summary>
public class AbilityHud : MonoBehaviour
{
    private class Slot
    {
        public Image background;
        public Image fill;
        public TMP_Text keyText;
        public TMP_Text caption;
    }

    private static readonly Color DashColor = new Color(0.35f, 0.85f, 1f, 1f);
    private static readonly Color GravityColor = new Color(0.75f, 0.5f, 1f, 1f);
    private static readonly Color LockedColor = new Color(0.45f, 0.47f, 0.5f, 1f);

    private Slot _dash;
    private Slot _gravity;
    private PlayerMovement _player;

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
        hud._dash = hud.CreateSlot(root.transform, font, "Dash", new Vector2(-52f, 78f), "Ctrl", ">>");
        hud._gravity = hud.CreateSlot(root.transform, font, "Gravedad", new Vector2(52f, 78f), "E", "?");
        return hud;
    }

    private Slot CreateSlot(Transform parent, TMP_FontAsset font, string caption, Vector2 position, string key, string glyph)
    {
        Vector2 anchor = new Vector2(0.5f, 0f);
        var slot = new Slot();

        slot.background = UIFactory.CreateImage(caption + "_Fondo", parent, anchor, position, new Vector2(74f, 74f),
            UIFactory.CircleSprite(), new Color(0f, 0f, 0f, 0.55f));

        slot.fill = UIFactory.CreateImage(caption + "_Relleno", parent, anchor, position, new Vector2(66f, 66f),
            UIFactory.CircleSprite(), Color.white);
        slot.fill.type = Image.Type.Filled;
        slot.fill.fillMethod = Image.FillMethod.Radial360;
        slot.fill.fillOrigin = (int)Image.Origin360.Top;
        slot.fill.fillClockwise = true;

        slot.keyText = UIFactory.CreateText(caption + "_Glifo", parent, font, glyph, 38f, Color.white,
            anchor, position + new Vector2(0f, 3f), new Vector2(70f, 50f), FontStyles.Bold);
        UIFactory.AddShadow(slot.keyText, 0.6f, 1.5f);

        slot.caption = UIFactory.CreateText(caption + "_Texto", parent, font, caption + "  [" + key + "]", 17f,
            new Color(1f, 1f, 1f, 0.85f), anchor, position + new Vector2(0f, -52f), new Vector2(170f, 26f));
        UIFactory.AddShadow(slot.caption, 0.7f, 1.5f);

        return slot;
    }

    void Update()
    {
        if (_player == null) return;

        UpdateDash();
        UpdateGravity();
    }

    private void UpdateDash()
    {
        float ready = _player.DashReadiness;
        bool isReady = ready >= 0.999f;

        float pulse = isReady ? 0.9f + 0.1f * Mathf.Sin(Time.unscaledTime * 6f) : 0.55f;
        Color c = DashColor * pulse;
        c.a = isReady ? 1f : 0.85f;

        _dash.fill.fillAmount = ready;
        _dash.fill.color = c;
        _dash.keyText.alpha = isReady ? 1f : 0.55f;
        _dash.caption.alpha = isReady ? 0.95f : 0.6f;
    }

    private void UpdateGravity()
    {
        GameManager gm = GameManager.Instance;
        bool unlocked = gm != null && gm.PowerUnlocked;

        if (!unlocked)
        {
            _gravity.fill.fillAmount = 1f;
            _gravity.fill.color = new Color(LockedColor.r, LockedColor.g, LockedColor.b, 0.5f);
            _gravity.keyText.text = "?";
            _gravity.keyText.alpha = 0.55f;
            _gravity.caption.alpha = 0.45f;
            return;
        }

        bool active = _player.IsGravityInverted;
        float pulse = active ? 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 7f) : 0.9f;

        _gravity.fill.fillAmount = 1f;
        _gravity.fill.color = GravityColor * pulse;
        _gravity.keyText.text = "E";
        _gravity.keyText.alpha = 1f;
        _gravity.caption.alpha = 0.95f;
    }
}
