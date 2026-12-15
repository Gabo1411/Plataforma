using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

/// <summary>
/// Hace transparente al personaje cuando la cámara está muy cerca de su cuerpo,
/// para que no tape la vista. Con la cámara pegada, el cuerpo desaparece del todo
/// pero sigue proyectando sombra.
///
/// Funciona con materiales de URP (Lit / Simple Lit / Unlit): al empezar a desvanecerse
/// se cambia a una copia del material en modo transparente, y al volver a la normalidad
/// se restaura el material original (opaco). Se añade sola al jugador al empezar la partida.
/// </summary>
public class PlayerCameraFade : MonoBehaviour
{
    [Header("Distancias (desde la cámara hasta la superficie del cuerpo)")]
    [Tooltip("A esta distancia o más, el personaje es completamente opaco.")]
    public float fadeStartDistance = 2.5f;
    [Tooltip("A esta distancia o menos, el personaje es completamente transparente.")]
    public float fadeEndDistance = 1f;

    [Header("Ajustes")]
    [Tooltip("Opacidad mínima. 0 = invisible del todo (sigue dando sombra).")]
    [Range(0f, 1f)] public float minAlpha = 0f;
    [Tooltip("Rapidez con la que cambia la transparencia (mayor = más brusco).")]
    public float fadeSpeed = 10f;

    private class Part
    {
        public Renderer renderer;
        public Material[] original;
        public Material[] faded;
        public ShadowCastingMode originalShadows;
        public bool fadedActive;
    }

    /// <summary>Opacidad actual del personaje (1 = opaco, 0 = invisible por la cámara cercana).</summary>
    public float Alpha => _alpha;

    private Part[] _parts = new Part[0];
    private Transform _camera;
    private float _alpha = 1f;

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
        if (player != null && player.GetComponent<PlayerCameraFade>() == null)
            player.gameObject.AddComponent<PlayerCameraFade>();
    }

    void Start()
    {
        var parts = new System.Collections.Generic.List<Part>();

        // Solo mallas del propio personaje (no partículas ni estelas)
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            Material[] original = r.sharedMaterials;
            Material[] faded = new Material[original.Length];
            bool canFade = true;

            for (int i = 0; i < original.Length; i++)
            {
                if (original[i] == null || !original[i].HasProperty("_Surface") || !original[i].HasProperty("_BaseColor"))
                {
                    canFade = false;
                    break;
                }
                faded[i] = CreateTransparentCopy(original[i]);
            }

            if (!canFade)
            {
                // Material no compatible: se oculta el cuerpo (dejando la sombra) al acercarse mucho
                faded = null;
            }

            parts.Add(new Part
            {
                renderer = r,
                original = original,
                faded = faded,
                originalShadows = r.shadowCastingMode
            });
        }

        _parts = parts.ToArray();
    }

    void OnDestroy()
    {
        foreach (Part p in _parts)
        {
            if (p.faded == null) continue;
            foreach (Material m in p.faded)
                if (m != null) Destroy(m);
        }
    }

    void LateUpdate()
    {
        if (_parts.Length == 0) return;

        if (_camera == null)
        {
            if (Camera.main == null) return;
            _camera = Camera.main.transform;
        }

        // Distancia desde la cámara hasta la superficie del cuerpo
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;
        foreach (Part p in _parts)
        {
            if (p.renderer == null) continue;
            if (!hasBounds) { bounds = p.renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(p.renderer.bounds);
        }
        if (!hasBounds) return;

        float distance = Vector3.Distance(_camera.position, bounds.ClosestPoint(_camera.position));
        float target = Mathf.Lerp(minAlpha, 1f,
            Mathf.InverseLerp(fadeEndDistance, Mathf.Max(fadeEndDistance + 0.01f, fadeStartDistance), distance));

        _alpha = Mathf.Lerp(_alpha, target, 1f - Mathf.Exp(-fadeSpeed * Time.unscaledDeltaTime));
        if (Mathf.Abs(_alpha - target) < 0.005f) _alpha = target;

        Apply(_alpha);
    }

    private void Apply(float alpha)
    {
        bool opaque = alpha >= 0.995f;
        bool invisible = alpha <= 0.02f;

        foreach (Part p in _parts)
        {
            if (p.renderer == null) continue;

            if (p.faded == null)
            {
                // Sin soporte de transparencia: ocultar solo con la cámara muy pegada
                p.renderer.shadowCastingMode = alpha < 0.5f ? ShadowCastingMode.ShadowsOnly : p.originalShadows;
                continue;
            }

            if (opaque)
            {
                if (p.fadedActive)
                {
                    p.renderer.sharedMaterials = p.original;
                    p.renderer.shadowCastingMode = p.originalShadows;
                    p.fadedActive = false;
                }
                continue;
            }

            if (!p.fadedActive)
            {
                p.renderer.sharedMaterials = p.faded;
                p.fadedActive = true;
            }

            foreach (Material m in p.faded)
            {
                Color c = m.GetColor("_BaseColor");
                c.a = alpha;
                m.SetColor("_BaseColor", c);
            }

            // Con transparencia total, solo se dibuja la sombra
            p.renderer.shadowCastingMode = invisible ? ShadowCastingMode.ShadowsOnly : p.originalShadows;
        }
    }

    /// <summary>Copia el material y lo pasa a modo transparente (URP).</summary>
    private static Material CreateTransparentCopy(Material source)
    {
        Material m = new Material(source) { name = source.name + " (transparente)" };

        m.SetFloat("_Surface", 1f); // 1 = Transparent
        m.SetFloat("_Blend", 0f);   // Alpha
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }
}
