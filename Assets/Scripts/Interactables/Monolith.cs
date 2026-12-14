using UnityEngine;

/// <summary>
/// Monolito con runas grabadas. Flujo del juego:
///  1. Las runas empiezan apagadas.
///  2. Al recoger las monedas principales (GameManager.RunesActive) se encienden una a una.
///  3. Con las runas encendidas, el jugador se acerca, pulsa F y obtiene la gravedad invertida.
///  4. Con todas las monedas recogidas, vuelve, pulsa F de nuevo y completa el juego.
///
/// USO: añadir este componente al objeto "Monolith". Las runas se generan por código
/// (quads pegados a la superficie) usando la textura Resources/AltarRunes, así que no
/// hace falta configurar nada más. Si el Monolith no tiene collider, se le añade un
/// MeshCollider (también sirve para colocar las runas sobre su superficie).
/// </summary>
[ExecuteAlways] // permite ver y ajustar las runas en el editor sin dar Play
public class Monolith : MonoBehaviour
{
    [Header("Interacción")]
    [Tooltip("Distancia máxima (desde la superficie del monolito) para poder interactuar.")]
    public float interactionRange = 5f;

    [Header("Runas")]
    [Tooltip("Hoja de runas (4 columnas x 8 filas). Si está vacía se carga Resources/AltarRunes.")]
    public Texture2D runesTexture;
    [Tooltip("Columnas y filas de runas grabadas en la cara del monolito.")]
    public int columns = 2;
    public int rows = 3;
    [Tooltip("Altura de cada runa en unidades de mundo. 0 = automático (según la altura del monolito).")]
    public float runeSize = 0f;
    [Tooltip("Separación entre runas, como múltiplo del tamaño de la runa (horizontal y vertical).")]
    public Vector2 spacing = new Vector2(1.1f, 1.5f);
    [Tooltip("Una runa se descarta si la superficie donde caería está muy inclinada respecto a la cara del monolito (1 = solo superficies paralelas, 0 = cualquiera).")]
    [Range(0f, 1f)] public float minSurfaceAlignment = 0.55f;
    [Tooltip("Celdas de la hoja (0-31, de izquierda a derecha y de arriba abajo) usadas como runas.")]
    public int[] runeCells = { 0, 1, 7, 8, 16, 18 };
    [Tooltip("Separación entre la runa y la superficie, para evitar solaparse con la roca.")]
    public float surfaceOffset = 0.05f;
    [Tooltip("Hacia dónde mira la cara con runas. Vacío = hacia el jugador al empezar.")]
    public Transform faceToward;

    [Header("Colocación (se ve en el editor al cambiarlos)")]
    [Tooltip("Gira la cara elegida alrededor del monolito, en grados. Sirve para mover las runas a otro lado.")]
    [Range(-180f, 180f)] public float faceYawOffset = 0f;
    [Tooltip("Altura del centro del bloque de runas: 0 = base del monolito, 1 = punta.")]
    [Range(0f, 1f)] public float verticalPosition = 0.55f;
    [Tooltip("Desplazamiento lateral del bloque de runas (unidades de mundo, a lo largo de la cara).")]
    public float horizontalOffset = 0f;

    [Header("Colores")]
    public Color offColor = new Color(0.12f, 0.15f, 0.17f, 0.85f);
    public Color onColor = new Color(0.75f, 1f, 1f, 1f);
    public Color lightColor = new Color(0.4f, 0.9f, 1f, 1f);
    [Tooltip("Intensidad máxima de la luz que emiten las runas encendidas.")]
    public float lightIntensity = 3f;

    [Header("Pruebas")]
    [Tooltip("Solo para probar: muestra las runas encendidas sin recoger monedas. No cambia el estado del juego. Desmárcalo al terminar.")]
    public bool previewLit = false;

    [Header("Encendido")]
    [Tooltip("Segundos entre el encendido de una runa y la siguiente.")]
    public float igniteStagger = 0.25f;
    [Tooltip("Segundos que tarda cada runa en llegar al brillo máximo.")]
    public float igniteFade = 0.6f;
    [Tooltip("Velocidad del parpadeo suave de las runas encendidas.")]
    public float pulseSpeed = 2f;

    // Rectángulos (en píxeles, y desde arriba) de cada runa dentro de AltarRunes.png (512x768).
    // La hoja NO está dividida en celdas regulares: cada runa se recorta con su rectángulo real
    // para no incluir restos de las runas vecinas. Orden: fila por fila, de izquierda a derecha.
    private const float SheetWidth = 512f;
    private const float SheetHeight = 768f;
    private const float GlyphHeightPx = 70f;
    private static readonly int[] RuneRects =
    {
        // x0, x1, y0, y1
        29, 83, 51, 120,   148, 196, 54, 122,   269, 317, 46, 114,   385, 438, 44, 114,
        35, 81, 142, 212,  150, 189, 137, 207,  270, 324, 138, 208,  383, 430, 139, 211,
        36, 94, 230, 298,  156, 205, 234, 304,  268, 316, 230, 298,  385, 415, 260, 302,
        31, 80, 330, 399,  154, 203, 326, 394,  275, 305, 350, 392,  392, 431, 325, 393,
        29, 76, 420, 490,  156, 195, 412, 482,  267, 321, 420, 491,  387, 437, 417, 489,
        34, 76, 512, 581,  150, 197, 509, 563,  274, 323, 509, 578,  392, 441, 508, 578,
        34, 88, 603, 672,  147, 184, 596, 667,  271, 320, 604, 672,  395, 447, 603, 671,
        36, 78, 696, 766,  157, 213, 688, 761,  274, 304, 721, 763,  394, 447, 695, 763
    };
    private const int RuneCount = 32;

    private Renderer _renderer;
    private Collider _collider;
    private Transform _player;
    private PlayerInputManager _playerInput;

    private Material[] _runeMaterials = new Material[0];
    private Light _light;
    private bool _ignited;
    private float _igniteStartTime;
    private float _flash; // destello extra al interactuar

    private string _currentPrompt;
    private bool _promptInteractable;

    void Start()
    {
        if (!Application.isPlaying) return; // en el editor las runas se gestionan en OnEnable/OnValidate

        RebuildRunes();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnRunesActivated += IgniteRunes;
            if (GameManager.Instance.RunesActive) IgniteRunes();
        }
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnRunesActivated -= IgniteRunes;
            GameManager.Instance.SetInteractionPrompt(null);
        }
    }

    void Update()
    {
        if (!Application.isPlaying) return;

        UpdateRunes();
        UpdateInteraction();
    }

    // ============================================================
    // VISTA PREVIA EN EL EDITOR (sin Play)
    // ============================================================

    void OnEnable()
    {
        ScheduleEditorRebuild();
    }

    void OnDisable()
    {
        if (!Application.isPlaying) ClearRunes();
    }

    void OnValidate()
    {
        ScheduleEditorRebuild();
    }

    /// <summary>Reconstruye las runas de la vista previa tras cambiar un valor del Inspector.</summary>
    private void ScheduleEditorRebuild()
    {
#if UNITY_EDITOR
        if (Application.isPlaying || _rebuildQueued) return;
        _rebuildQueued = true;
        // delayCall: no se pueden crear objetos dentro de OnValidate/OnEnable
        UnityEditor.EditorApplication.delayCall += () =>
        {
            _rebuildQueued = false;
            if (this != null && isActiveAndEnabled && !Application.isPlaying)
                RebuildRunes();
        };
#endif
    }

#if UNITY_EDITOR
    private bool _rebuildQueued;
#endif

    /// <summary>Borra y vuelve a crear las runas. También disponible en el menú ⋮ del componente.</summary>
    [ContextMenu("Reconstruir runas")]
    public void RebuildRunes()
    {
        ClearRunes();
        BuildRunes();
        UpdateRunes();
    }

    private void ClearRunes()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name != "Runas" && child.name != "LuzRunas") continue;

            // Los quads tienen su propio Mesh: hay que destruirlo para no dejarlo huérfano
            foreach (MeshFilter mf in child.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) SafeDestroy(mf.sharedMesh);

            SafeDestroy(child.gameObject);
        }

        foreach (Material m in _runeMaterials)
            if (m != null) SafeDestroy(m);

        _runeMaterials = new Material[0];
        _light = null;
    }

    private static void SafeDestroy(Object obj)
    {
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    private void ResolveReferences()
    {
        _renderer = GetComponent<Renderer>();
        if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            _player = movement.transform;
            _playerInput = movement.GetComponent<PlayerInputManager>();
        }
        else if (Application.isPlaying)
        {
            Debug.LogWarning("Monolith: no se encontró al jugador (PlayerMovement) en la escena.");
        }
    }

    // ============================================================
    // INTERACCIÓN
    // ============================================================

    private void UpdateInteraction()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || _player == null || _renderer == null) return;

        bool near = false;
        if (gm.CurrentState == GameManager.GameState.Playing)
        {
            Vector3 closest = _renderer.bounds.ClosestPoint(_player.position);
            near = Vector3.Distance(closest, _player.position) <= interactionRange;
        }

        string prompt = null;
        bool interactable = false;
        if (near) prompt = GetPrompt(gm, out interactable);

        if (prompt != _currentPrompt)
        {
            _currentPrompt = prompt;
            gm.SetInteractionPrompt(prompt);
        }
        _promptInteractable = interactable;

        if (_promptInteractable && _playerInput != null && _playerInput.InteractInputDown)
            Interact(gm);
    }

    /// <summary>Texto a mostrar cerca del monolito según el progreso. interactable = se puede pulsar F.</summary>
    private string GetPrompt(GameManager gm, out bool interactable)
    {
        interactable = false;

        if (gm.AllCoinsCollected)
        {
            interactable = true;
            return "Pulsa F para completar el ritual y salvar la isla";
        }
        if (gm.RunesActive && !gm.PowerUnlocked)
        {
            interactable = true;
            return "Pulsa F para tocar el monolito";
        }
        if (!gm.RunesActive)
            return $"Las runas están apagadas ({gm.CoinsCollected}/{gm.coinsToUnlockPower} monedas)";

        // Poder ya conseguido, faltan monedas
        return $"Reúne todas las monedas ({gm.CoinsCollected}/{gm.coinsToWin}) y vuelve aquí";
    }

    private void Interact(GameManager gm)
    {
        _flash = 1f;

        if (gm.AllCoinsCollected)
        {
            gm.CompleteGame();
        }
        else if (gm.RunesActive && !gm.PowerUnlocked)
        {
            gm.UnlockPower();
        }
    }

    // ============================================================
    // RUNAS
    // ============================================================

    private void IgniteRunes()
    {
        if (_ignited) return;
        _ignited = true;
        _igniteStartTime = Time.time;
    }

    private void UpdateRunes()
    {
        if (_runeMaterials.Length == 0) return;

        _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * 2f);
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * pulseSpeed);
        float lightLevel = 0f;

        for (int i = 0; i < _runeMaterials.Length; i++)
        {
            float lit = 0f;
            if (previewLit)
                lit = 1f;
            else if (_ignited)
                lit = Mathf.Clamp01((Time.time - _igniteStartTime - i * igniteStagger) / Mathf.Max(0.01f, igniteFade));

            Color c = Color.Lerp(offColor, onColor * (pulse + _flash * 0.5f), lit);
            c.a = Mathf.Lerp(offColor.a, onColor.a, lit);
            _runeMaterials[i].color = c;

            lightLevel += lit;
        }

        if (_light != null)
        {
            lightLevel /= _runeMaterials.Length;
            _light.intensity = lightLevel * lightIntensity * (pulse + _flash);
            _light.enabled = lightLevel > 0.001f;
        }
    }

    private void BuildRunes()
    {
        ResolveReferences();

        // En Play el monolito debe ser sólido: si no tiene collider se le añade un MeshCollider.
        // En el editor no se añade nada (la superficie se calcula directamente sobre la malla).
        _collider = GetComponent<Collider>();
        if (_collider == null && Application.isPlaying && GetComponent<MeshFilter>() != null)
            _collider = gameObject.AddComponent<MeshCollider>();

        PlaceRunes();
    }

    private void PlaceRunes()
    {
        if (_renderer == null)
        {
            Debug.LogWarning("Monolith: necesita un Renderer para colocar las runas.");
            return;
        }

        // Superficie sobre la que se graban las runas: la propia malla si se puede leer
        // (siempre en el editor); si no, el collider.
        MeshFilter meshFilter = GetComponent<MeshFilter>();
        Mesh surfaceMesh = meshFilter != null ? meshFilter.sharedMesh : null;
        Vector3[] worldVerts = null;
        int[] tris = null;
        if (surfaceMesh != null && surfaceMesh.isReadable)
        {
            Vector3[] local = surfaceMesh.vertices;
            worldVerts = new Vector3[local.Length];
            Matrix4x4 m = transform.localToWorldMatrix;
            for (int v = 0; v < local.Length; v++) worldVerts[v] = m.MultiplyPoint3x4(local[v]);
            tris = surfaceMesh.triangles;
        }
        else if (_collider == null)
        {
            Debug.LogWarning("Monolith: la malla no es legible y no hay Collider; no se pueden colocar las runas. " +
                             "Activa 'Read/Write' en el modelo (seleccionar el .fbx > Model > Read/Write) o añade un MeshCollider al Monolith.", this);
            return;
        }

        // En el editor los objetos de vista previa no se guardan en la escena
        HideFlags flags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;

        Texture2D sheet = runesTexture != null ? runesTexture : Resources.Load<Texture2D>("AltarRunes");
        if (sheet == null)
        {
            Debug.LogWarning("Monolith: no se encontró la textura de runas (Resources/AltarRunes).");
            return;
        }

        Shader shader = Shader.Find("Sprites/Default"); // siempre incluido en el build
        Bounds b = _renderer.bounds;

        // Cara del monolito: hacia el objetivo (jugador por defecto), solo en horizontal
        Vector3 target = faceToward != null ? faceToward.position : (_player != null ? _player.position : b.center - transform.forward);
        Vector3 facing = target - b.center;
        facing.y = 0f;
        facing = facing.sqrMagnitude < 0.0001f ? transform.forward : facing.normalized;
        facing = Quaternion.Euler(0f, faceYawOffset, 0f) * facing;
        Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;

        float runeHeight = runeSize > 0f ? runeSize : b.size.y * 0.07f;
        float worldPerPixel = runeHeight / GlyphHeightPx;
        float stepX = runeHeight * spacing.x;
        float stepY = runeHeight * spacing.y;
        float centerY = b.min.y + b.size.y * verticalPosition;
        float rayLength = b.extents.magnitude * 2f + 2f;

        GameObject parentObj = new GameObject("Runas") { hideFlags = flags };
        Transform parent = parentObj.transform;
        parent.SetParent(transform, true);

        var materials = new System.Collections.Generic.List<Material>();
        int index = 0;
        int missed = 0, tilted = 0;
        float bestAlignment = -1f;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                float offsetX = (c - (columns - 1) * 0.5f) * stepX + horizontalOffset;
                float offsetY = ((rows - 1) * 0.5f - r) * stepY; // fila 0 arriba

                Vector3 origin = new Vector3(b.center.x, centerY + offsetY, b.center.z)
                                 + right * offsetX + facing * (b.extents.magnitude + 1f);
                Ray ray = new Ray(origin, -facing);

                Vector3 hitPoint, hitNormal;
                bool found;
                if (worldVerts != null)
                {
                    found = RaycastTriangles(ray, worldVerts, tris, out hitPoint, out hitNormal);
                }
                else
                {
                    found = _collider.Raycast(ray, out RaycastHit hit, rayLength);
                    hitPoint = hit.point;
                    hitNormal = hit.normal;
                }

                if (!found)
                {
                    missed++;
                    continue; // la roca no llega a ese punto: no se graba esta runa
                }

                // Superficie muy inclinada (borde o cara lateral): la runa quedaría torcida o escondida
                float alignment = Vector3.Dot(hitNormal, facing);
                bestAlignment = Mathf.Max(bestAlignment, alignment);
                if (alignment < minSurfaceAlignment)
                {
                    tilted++;
                    continue;
                }

                Vector3 normal = Vector3.Slerp(hitNormal, facing, 0.5f).normalized;
                int cell = runeCells != null && runeCells.Length > 0 ? runeCells[index % runeCells.Length] : index;
                index++;

                GameObject go = new GameObject("Runa_" + index) { hideFlags = flags };
                go.transform.SetParent(parent, true);
                go.transform.position = hitPoint + normal * surfaceOffset;
                // Con -normal como "adelante", el texto se lee bien visto desde fuera
                go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);

                Mesh quad = CreateQuad(worldPerPixel, cell);
                quad.hideFlags = flags;
                go.AddComponent<MeshFilter>().sharedMesh = quad;

                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                Material mat = new Material(shader) { mainTexture = sheet, color = offColor, hideFlags = flags };
                // Dibujar después del monolito (que es translúcido) para que no tape las runas
                mat.renderQueue = 3100;
                mr.sharedMaterial = mat;
                materials.Add(mat);
            }
        }

        _runeMaterials = materials.ToArray();

        if (_runeMaterials.Length == 0)
        {
            Debug.LogWarning($"Monolith: no se pudo colocar ninguna runa. Rayos que no tocan la roca: {missed}; " +
                             $"descartadas por inclinación: {tilted} (mejor alineación {bestAlignment:F2}, mínimo {minSurfaceAlignment:F2}). " +
                             "Prueba con 'Face Yaw Offset', 'Min Surface Alignment' o 'Vertical Position'.");
            return;
        }

        // Luz suave frente al monolito que se enciende con las runas
        GameObject lightObj = new GameObject("LuzRunas") { hideFlags = flags };
        lightObj.transform.SetParent(transform, true);
        lightObj.transform.position = new Vector3(b.center.x, centerY, b.center.z) + facing * (b.extents.magnitude * 0.6f);
        _light = lightObj.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = lightColor;
        _light.range = Mathf.Max(6f, b.size.magnitude * 0.9f);
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;
        _light.enabled = false;
    }

    /// <summary>
    /// Rayo contra los triángulos de la malla (Möller-Trumbore). Devuelve el impacto más cercano
    /// con la normal orientada hacia el origen del rayo.
    /// </summary>
    private static bool RaycastTriangles(Ray ray, Vector3[] verts, int[] tris, out Vector3 point, out Vector3 normal)
    {
        float best = float.MaxValue;
        point = Vector3.zero;
        normal = Vector3.up;
        bool found = false;

        for (int t = 0; t + 2 < tris.Length; t += 3)
        {
            Vector3 v0 = verts[tris[t]];
            Vector3 e1 = verts[tris[t + 1]] - v0;
            Vector3 e2 = verts[tris[t + 2]] - v0;

            Vector3 p = Vector3.Cross(ray.direction, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-8f) continue;

            float inv = 1f / det;
            Vector3 tv = ray.origin - v0;
            float u = Vector3.Dot(tv, p) * inv;
            if (u < 0f || u > 1f) continue;

            Vector3 q = Vector3.Cross(tv, e1);
            float w = Vector3.Dot(ray.direction, q) * inv;
            if (w < 0f || u + w > 1f) continue;

            float dist = Vector3.Dot(e2, q) * inv;
            if (dist <= 0f || dist >= best) continue;

            best = dist;
            found = true;
            normal = Vector3.Cross(e1, e2).normalized;
        }

        if (found)
        {
            point = ray.origin + ray.direction * best;
            if (Vector3.Dot(normal, ray.direction) > 0f) normal = -normal;
        }
        return found;
    }

    /// <summary>Quad centrado que muestra exactamente el rectángulo de una runa de la hoja.</summary>
    private static Mesh CreateQuad(float worldPerPixel, int cell)
    {
        cell = Mathf.Clamp(cell, 0, RuneCount - 1);
        int x0 = RuneRects[cell * 4], x1 = RuneRects[cell * 4 + 1];
        int y0 = RuneRects[cell * 4 + 2], y1 = RuneRects[cell * 4 + 3];

        float u0 = x0 / SheetWidth, u1 = x1 / SheetWidth;
        float v1 = 1f - y0 / SheetHeight, v0 = 1f - y1 / SheetHeight;

        float hw = (x1 - x0) * worldPerPixel * 0.5f;
        float hh = (y1 - y0) * worldPerPixel * 0.5f;

        Mesh mesh = new Mesh { name = "RuneQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f),
            new Vector3(hw, hh, 0f), new Vector3(-hw, hh, 0f)
        };
        mesh.uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
