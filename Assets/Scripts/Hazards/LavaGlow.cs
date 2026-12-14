using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Hace que una fosa de lava brille como un volcán: reparte luces naranjas y cálidas sobre su superficie
/// (bañan de naranja las rocas y plataformas cercanas, y se apagan con la distancia) y hace respirar
/// despacio el brillo propio de la lava. Es solo presentación: no toca el comportamiento de la KillZone.
///
/// USO: añadir a un objeto con forma de losa (el cubo de la KillZone). La cara de arriba del objeto (+Y local)
/// es la superficie; en una losa girada 180° (la lava del techo) mira hacia el jugador, y las luces
/// salen hacia ahí. Las luces se muestran también en el editor (no se guardan en la escena).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class LavaGlow : MonoBehaviour
{
    [Header("Luces")]
    [Tooltip("Luces a lo largo de la losa (en su eje horizontal más largo).")]
    [Range(1, 6)] public int columns = 3;
    [Tooltip("Luces a lo ancho de la losa.")]
    [Range(1, 6)] public int rows = 2;
    [Tooltip("Cuánto se alejan las luces de los bordes de la losa (0 = en el borde, 0.5 = todas en el centro). " +
             "Alejarlas de las paredes evita manchas de luz muy fuertes en la roca.")]
    [Range(0f, 0.45f)] public float edgeInset = 0.12f;
    [Tooltip("Altura de las luces sobre la superficie de la lava.")]
    public float heightAboveSurface = 30f;
    [Tooltip("Color base de la luz: naranja cálido.")]
    public Color lightColor = new Color(1f, 0.4f, 0.1f, 1f);
    [Tooltip("Color hacia el que tiran los destellos más vivos (más amarillo).")]
    public Color hotColor = new Color(1f, 0.58f, 0.18f, 1f);
    [Tooltip("Intensidad de cada luz. Con la caída por distancia de URP hace falta un valor alto para luces tan alejadas.")]
    public float lightIntensity = 560f;
    [Tooltip("Alcance de cada luz.")]
    public float lightRange = 120f;

    [Header("Respiración")]
    [Tooltip("Cuánto varía la luz (0 = fija, 0.3 = ±30 %).")]
    [Range(0f, 0.5f)] public float flickerAmount = 0.16f;
    [Tooltip("Velocidad del cambio. Un valor bajo da un pulso lento, de volcán.")]
    public float flickerSpeed = 0.35f;

    [Header("Brillo de la lava")]
    [Tooltip("Color de emisión (HDR). Se multiplica por la textura de la lava, así las grietas brillan más que la costra.")]
    [ColorUsage(false, true)] public Color emissionColor = new Color(2f, 1.15f, 0.5f, 1f);
    [Tooltip("Cuánto respira el brillo de la lava.")]
    [Range(0f, 0.5f)] public float emissionPulse = 0.12f;

    private const string RootName = "LucesLava";

    private Transform _root;
    private Light[] _lights = new Light[0];
    private float[] _phases = new float[0];
    private Renderer _renderer;
    private MaterialPropertyBlock _block;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    void OnEnable()
    {
        _renderer = GetComponent<Renderer>();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            // En el editor no se pueden crear objetos mientras Unity activa la jerarquía (al abrir la escena, al
            // recargar scripts o al compilar el juego): se hace justo después, y nunca durante una compilación
            EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled && !Application.isPlaying && !BuildPipeline.isBuildingPlayer)
                    Build();
            };
            return;
        }
#endif
        Build();
    }

    void OnDisable()
    {
        Clear(false);
        if (_renderer != null) _renderer.SetPropertyBlock(null);
    }

    void OnValidate()
    {
#if UNITY_EDITOR
        // No se puede crear ni destruir objetos dentro de OnValidate: se hace justo después
        EditorApplication.delayCall += () =>
        {
            if (this != null && isActiveAndEnabled && !Application.isPlaying && !BuildPipeline.isBuildingPlayer) Build();
        };
#endif
    }

    /// <summary>Crea las luces sobre la superficie de la losa (se llama sola; público por si se quiere reconstruir).</summary>
    [ContextMenu("Reconstruir luces")]
    public void Build()
    {
        Clear(true);

        int cols = Mathf.Max(1, columns);
        int rws = Mathf.Max(1, rows);

        // Las luces cuelgan del padre de la losa (la losa está muy estirada) y no se guardan en la escena
        GameObject rootObj = new GameObject(RootName);
        if (!Application.isPlaying) rootObj.hideFlags = HideFlags.DontSave;
        _root = rootObj.transform;
        _root.SetParent(transform.parent, false);

        _lights = new Light[cols * rws];
        _phases = new float[cols * rws];

        int index = 0;
        for (int r = 0; r < rws; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                // Posición en la losa (cubo de lado 1 en espacio local): centro de cada celda
                float x = Mathf.Lerp(-0.5f + edgeInset, 0.5f - edgeInset, (c + 0.5f) / cols);
                float z = Mathf.Lerp(-0.5f + edgeInset, 0.5f - edgeInset, (r + 0.5f) / rws);
                Vector3 surface = transform.TransformPoint(new Vector3(x, 0.5f, z));
                Vector3 position = surface + transform.up * heightAboveSurface;

                GameObject go = new GameObject("Luz_" + (index + 1));
                if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(_root, false);
                go.transform.position = position;

                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = lightColor;
                light.intensity = lightIntensity;
                light.range = lightRange;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;

                _lights[index] = light;
                _phases[index] = index * 3.17f + Mathf.Abs(transform.position.y) * 0.013f;
                index++;
            }
        }

        Animate();
    }

    /// <summary>
    /// Quita las luces. immediate = true solo cuando se llama desde fuera de una activación o desactivación
    /// (al reconstruir); si no, Unity prohíbe destruir objetos de una jerarquía que se está activando o
    /// desactivando (da error al compilar el juego o al cerrar la escena), así que en el editor se hace después.
    /// </summary>
    private void Clear(bool immediate)
    {
        Transform root = _root;
        _root = null;
        _lights = new Light[0];
        _phases = new float[0];
        if (root == null) return;

        if (Application.isPlaying)
        {
            Destroy(root.gameObject);
        }
        else if (immediate)
        {
            DestroyImmediate(root.gameObject);
        }
        else
        {
#if UNITY_EDITOR
            EditorApplication.delayCall += () =>
            {
                if (root != null) DestroyImmediate(root.gameObject);
            };
#endif
        }
    }

    void Update()
    {
        Animate();
    }

    /// <summary>Cada luz respira con su propio ritmo y la lava pulsa con el conjunto.</summary>
    private void Animate()
    {
        float t = Time.time * flickerSpeed;
        float average = 0f;

        for (int i = 0; i < _lights.Length; i++)
        {
            Light light = _lights[i];
            if (light == null) continue;

            float n = Mathf.PerlinNoise(t + _phases[i], i * 3.7f);            // 0..1
            float swing = (n - 0.5f) * 2f;                                     // -1..1
            light.intensity = lightIntensity * (1f + flickerAmount * swing);
            light.color = Color.Lerp(lightColor, hotColor, Mathf.Clamp01(n * 0.7f));
            average += swing;
        }

        if (_lights.Length > 0) average /= _lights.Length;

        if (_renderer != null)
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_block);
            float breathing = 1f + emissionPulse * (0.6f * Mathf.Sin(Time.time * flickerSpeed * 2.2f) + 0.4f * average);
            _block.SetColor(EmissionId, emissionColor * breathing);
            _renderer.SetPropertyBlock(_block);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.15f, 0.8f);
        foreach (Light light in _lights)
            if (light != null) Gizmos.DrawWireSphere(light.transform.position, 1.5f);
    }
}
