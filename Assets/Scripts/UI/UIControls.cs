using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controles de interfaz con el estilo de piedra grabada del juego: botón, deslizador y pieza de tecla.
/// Los usan el menú principal y las pantallas finales.
/// </summary>
public static class UIControls
{
    private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);

    /// <summary>Botón de piedra con un filete del color de acento. Las anclas y el pivote los decide quien lo coloca.</summary>
    public static Button StoneButton(string text, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
        Color accent, float fontSize = 27f)
    {
        RectTransform rt = UIFactory.CreateRect("Boton_" + text, parent, anchor, position, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = UIArt.PlateFill();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1.5f;
        img.color = UITheme.BasaltRaised;

        Image bevel = UIFactory.CreateImage("Bisel", rt, Mid, Vector2.zero, Vector2.zero, UIArt.PlateBevel(), Color.white);
        bevel.type = Image.Type.Sliced;
        bevel.pixelsPerUnitMultiplier = 1.5f;
        UIArt.Stretch(bevel.rectTransform);

        Image inlay = UIFactory.CreateImage("Filete", rt, Mid, Vector2.zero, Vector2.zero, UIArt.PlateFrame(), accent);
        inlay.type = Image.Type.Sliced;
        inlay.pixelsPerUnitMultiplier = 1.5f;
        UIArt.Stretch(inlay.rectTransform);

        TMP_Text label = UIFactory.CreateText("Texto", rt, UITheme.Font, text, fontSize, UITheme.Ivory, Mid, Vector2.zero, size);
        UITheme.Style(label, fontSize, UITheme.Ivory, 1.5f);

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

    /// <summary>
    /// Deslizador de 0 a 1: ranura de piedra, relleno cian y un disco como asa. onChanged se llama al mover el valor;
    /// onRelease, al soltar el ratón (sirve para guardar o para dar una muestra del sonido).
    /// </summary>
    public static Slider StoneSlider(string name, Transform parent, Vector2 position, float width, float value,
        UnityAction<float> onChanged, System.Action onRelease)
    {
        const float trackHeight = 14f;
        const float handleSize = 30f;
        const float inset = handleSize * 0.5f;

        RectTransform root = UIFactory.CreateRect(name, parent, Mid, position, new Vector2(width, 44f));
        Image hit = root.gameObject.AddComponent<Image>();   // área de clic invisible, más alta que la ranura
        hit.color = Color.clear;
        hit.raycastTarget = true;

        Image track = UIFactory.CreateImage("Ranura", root, Mid, Vector2.zero, new Vector2(width, trackHeight), UIArt.PlateFill(), UITheme.Basalt);
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 2.6f;
        Image bevel = UIFactory.CreateImage("Bisel", root, Mid, Vector2.zero, new Vector2(width, trackHeight), UIArt.PlateBevel(), Color.white);
        bevel.type = Image.Type.Sliced;
        bevel.pixelsPerUnitMultiplier = 2.6f;

        // El relleno llega hasta el centro del asa
        RectTransform fillArea = UIFactory.CreateRect("AreaRelleno", root, Mid, Vector2.zero, new Vector2(width - inset * 2f, 6f));
        Image fill = UIFactory.CreateImage("Relleno", fillArea, Mid, Vector2.zero, Vector2.zero, null,
            new Color(UITheme.RuneCyan.r * 0.8f, UITheme.RuneCyan.g * 0.8f, UITheme.RuneCyan.b * 0.8f, 0.95f));
        fill.rectTransform.anchorMin = new Vector2(0f, 0f);
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.sizeDelta = new Vector2(10f, 0f);

        RectTransform handleArea = UIFactory.CreateRect("AreaAsa", root, Mid, Vector2.zero, new Vector2(width - inset * 2f, handleSize));
        Image handle = UIFactory.CreateImage("Asa", handleArea, Mid, Vector2.zero, new Vector2(handleSize, handleSize), UIArt.Disc(), UITheme.Ivory);
        // El Slider reajusta las anclas del asa en vertical (0 a 1): la altura la da el área, y el ancho, sizeDelta.x
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(handleSize, 0f);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.SetValueWithoutNotify(Mathf.Clamp01(value));
        if (onChanged != null) slider.onValueChanged.AddListener(onChanged);

        SliderRelease release = root.gameObject.AddComponent<SliderRelease>();
        release.onRelease = onRelease;
        return slider;
    }

    /// <summary>Pieza de tecla: una pequeña placa de piedra con el nombre de la tecla. Devuelve su ancho.</summary>
    public static float KeyChip(Transform parent, string key, float left, float y, float height = 36f, float fontSize = 22f)
    {
        float width = Mathf.Max(height, 24f + key.Length * 12.5f);
        RectTransform plate = UIArt.Plate("Tecla_" + key, parent, Mid, new Vector2(left + width * 0.5f, y), new Vector2(width, height),
            UITheme.BasaltRaised,
            new Color(UITheme.RuneCyan.r, UITheme.RuneCyan.g, UITheme.RuneCyan.b, 0.5f), false, 0f, 1.5f);
        TMP_Text label = UIFactory.CreateText("Texto", plate, UITheme.Font, key, fontSize, UITheme.Ivory, Mid, Vector2.zero, new Vector2(width, height));
        UITheme.Style(label, fontSize, UITheme.Ivory, 0.8f);
        label.enableWordWrapping = false;
        return width;
    }

    /// <summary>Avisa al soltar el puntero sobre un deslizador.</summary>
    private class SliderRelease : MonoBehaviour, IPointerUpHandler
    {
        public System.Action onRelease;
        public void OnPointerUp(PointerEventData eventData) { onRelease?.Invoke(); }
    }
}

/// <summary>Salir del juego (en el editor, detiene el modo Play).</summary>
public static class AppExit
{
    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
