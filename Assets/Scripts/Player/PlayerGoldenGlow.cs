using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Resplandor dorado del jugador al reunir TODAS las monedas del nivel (también las opcionales):
/// una luz dorada que late, destellos que suben alrededor del cuerpo, un contorno dorado y un dash con imágenes residuales doradas.
/// Se añade sola al jugador al empezar la partida y se activa con GameManager.OnAllLevelCoinsCollected.
/// </summary>
public class PlayerGoldenGlow : MonoBehaviour
{
    [Header("Color")]
    public Color glowColor = new Color(1f, 0.8f, 0.25f, 1f);

    [Header("Luz")]
    public float lightRange = 6f;
    public float lightIntensity = 3.5f;
    [Tooltip("Latidos por segundo de la luz.")]
    public float pulseSpeed = 2.2f;
    [Tooltip("Cuánto varía la intensidad (0 = fija, 1 = se apaga del todo en cada latido).")]
    [Range(0f, 1f)] public float pulseDepth = 0.3f;
    [Tooltip("Segundos que tarda el resplandor en llegar a su máximo.")]
    public float fadeInTime = 1.5f;

    [Header("Contorno")]
    [Tooltip("Color del contorno que rodea al personaje.")]
    public Color outlineColor = new Color(1f, 0.85f, 0.3f, 1f);
    [Tooltip("Grosor del contorno en unidades de mundo. 0 = sin contorno.")]
    public float outlineWidth = 0.03f;

    [Header("Destellos")]
    public float sparklesPerSecond = 28f;
    public int celebrationBurst = 70;

    private Light _light;
    private ParticleSystem _sparkles;
    private SkinnedMeshRenderer _body;
    private SkinnedMeshRenderer _outline;
    private Material _outlineMaterial;
    private Mesh _outlineMesh;
    private PlayerCameraFade _fade;
    private float _age;
    private bool _active;

    private static bool _hooked;

    /// <summary>
    /// Se añade solo al jugador si la escena lo tiene. Se repite en cada carga de escena: al reiniciar el nivel
    /// se carga una escena nueva y el componente añadido por código se perdería.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Attach();
        if (_hooked) return;
        _hooked = true;
        SceneManager.sceneLoaded += (scene, mode) => Attach();
    }

    private static void Attach()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null && player.GetComponent<PlayerGoldenGlow>() == null)
            player.gameObject.AddComponent<PlayerGoldenGlow>();
    }

    void Start()
    {
        if (GameManager.Instance == null) return;

        GameManager.Instance.OnAllLevelCoinsCollected += Activate;
        if (GameManager.Instance.AllLevelCoinsCollected) Activate();
    }

    /// <summary>Enciende el resplandor dorado.</summary>
    public void Activate()
    {
        if (_active) return;
        _active = true;
        _age = 0f;

        // Luz dorada que ilumina al personaje y lo que tiene alrededor
        GameObject lightObj = new GameObject("GoldenGlowLight");
        lightObj.transform.SetParent(transform, false);
        _light = lightObj.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = glowColor;
        _light.range = lightRange;
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;

        BuildSparkles();
        _sparkles.Emit(celebrationBurst);
        BuildOutline();

        // Dash con imágenes residuales doradas
        PlayerParticles particles = GetComponent<PlayerParticles>();
        if (particles != null)
            particles.afterimageColor = new Color(glowColor.r, glowColor.g, glowColor.b, 0.55f);
    }

    void Update()
    {
        if (!_active || _light == null) return;

        _age += Time.unscaledDeltaTime;
        float fade = Mathf.Clamp01(_age / Mathf.Max(0.01f, fadeInTime));
        float pulse = 1f - pulseDepth * 0.5f * (1f + Mathf.Sin(_age * pulseSpeed * Mathf.PI * 2f));
        _light.intensity = lightIntensity * fade * pulse;

        // El contorno crece suavemente al activarse
        if (_outlineMaterial != null)
            _outlineMaterial.SetFloat("_OutlineWidth", outlineWidth * fade);
    }

    void LateUpdate()
    {
        if (_outline == null) return;

        // El contorno sigue al cuerpo: se oculta cuando el cuerpo parpadea (invencibilidad)
        // o se vuelve transparente porque la cámara está pegada
        bool bodyVisible = _body != null && _body.enabled;
        bool opaque = _fade == null || _fade.Alpha > 0.9f;
        _outline.enabled = bodyVisible && opaque;
    }

    void OnDisable()
    {
        if (_outline != null) _outline.enabled = false;
    }

    /// <summary>
    /// Contorno dorado: una copia del cuerpo (mismo esqueleto) con un shader que la infla
    /// y solo dibuja sus caras traseras, así queda una línea dorada alrededor de la silueta.
    /// </summary>
    private void BuildOutline()
    {
        if (outlineWidth <= 0f) return;

        _body = GetComponentInChildren<SkinnedMeshRenderer>();
        if (_body == null || _body.sharedMesh == null) return;

        Shader shader = Resources.Load<Shader>("GoldenOutline");
        if (shader == null)
        {
            Debug.LogWarning("PlayerGoldenGlow: no se encontró el shader 'GoldenOutline' (Assets/Resources).");
            return;
        }

        _outlineMesh = BuildSmoothedMesh(_body.sharedMesh);
        if (_outlineMesh == null) return;

        _outlineMaterial = new Material(shader);
        _outlineMaterial.SetColor("_OutlineColor", outlineColor);
        _outlineMaterial.SetFloat("_OutlineWidth", 0f);

        GameObject obj = new GameObject("GoldenOutline");
        obj.transform.SetParent(_body.transform.parent, false);
        obj.transform.localPosition = _body.transform.localPosition;
        obj.transform.localRotation = _body.transform.localRotation;
        obj.transform.localScale = _body.transform.localScale;

        _outline = obj.AddComponent<SkinnedMeshRenderer>();
        _outline.sharedMesh = _outlineMesh;
        _outline.bones = _body.bones;
        _outline.rootBone = _body.rootBone;
        _outline.localBounds = _body.localBounds;
        _outline.updateWhenOffscreen = _body.updateWhenOffscreen;
        _outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _outline.receiveShadows = false;

        var materials = new Material[Mathf.Max(1, _outlineMesh.subMeshCount)];
        for (int i = 0; i < materials.Length; i++) materials[i] = _outlineMaterial;
        _outline.sharedMaterials = materials;

        _fade = GetComponent<PlayerCameraFade>();
    }

    /// <summary>
    /// Copia de la malla con las normales promediadas entre vértices que comparten posición.
    /// Sin esto, en un modelo "low poly" con aristas duras el contorno se rompería en grietas.
    /// </summary>
    private static Mesh BuildSmoothedMesh(Mesh source)
    {
        if (!source.isReadable)
        {
            Debug.LogWarning($"PlayerGoldenGlow: la malla '{source.name}' no es legible (activa Read/Write en el modelo): sin contorno.");
            return null;
        }

        Vector3[] vertices = source.vertices;
        Vector3[] normals = source.normals;
        if (normals.Length != vertices.Length) return null;

        float cell = Mathf.Max(1e-6f, source.bounds.size.magnitude * 1e-4f);
        var sums = new Dictionary<Vector3Int, Vector3>();
        var keys = new Vector3Int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            keys[i] = new Vector3Int(
                Mathf.RoundToInt(vertices[i].x / cell),
                Mathf.RoundToInt(vertices[i].y / cell),
                Mathf.RoundToInt(vertices[i].z / cell));
            sums.TryGetValue(keys[i], out Vector3 sum);
            sums[keys[i]] = sum + normals[i];
        }

        var smooth = new Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            smooth[i] = sums[keys[i]].normalized;

        Mesh hull = Instantiate(source);
        hull.name = source.name + " (contorno)";
        hull.normals = smooth;
        return hull;
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnAllLevelCoinsCollected -= Activate;
        if (_outlineMaterial != null) Destroy(_outlineMaterial);
        if (_outlineMesh != null) Destroy(_outlineMesh);
    }

    /// <summary>Destellos que suben alrededor del cuerpo (siguen al jugador, también cabeza abajo).</summary>
    private void BuildSparkles()
    {
        GameObject obj = new GameObject("GoldenSparkles");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, -1f, 0f); // a la altura de los pies

        _sparkles = obj.AddComponent<ParticleSystem>();
        _sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _sparkles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            glowColor, new Color(1f, 0.95f, 0.6f, 1f));
        main.gravityModifier = 0f;
        main.maxParticles = 200;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        var emission = _sparkles.emission;
        emission.enabled = true;
        emission.rateOverTime = sparklesPerSecond;

        // Anillo horizontal alrededor del personaje
        var shape = _sparkles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.6f;
        shape.radiusThickness = 0.4f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        // Suben hacia el "arriba" del personaje
        var velocity = _sparkles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f); // las tres curvas deben usar el mismo modo
        velocity.y = new ParticleSystem.MinMaxCurve(1.2f, 2.0f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var color = _sparkles.colorOverLifetime;
        color.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(glowColor, 0.5f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        color.color = g;

        var size = _sparkles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var renderer = obj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.material = new Material(Shader.Find("Sprites/Default"));

        _sparkles.Play();
    }
}
