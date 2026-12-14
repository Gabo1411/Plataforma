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
    [Tooltip("Ancho de cada runa en unidades de mundo. 0 = automático (según la altura del monolito).")]
    public float runeSize = 0f;
    [Tooltip("Celdas de la hoja (0-31, de izquierda a derecha y de arriba abajo) usadas como runas.")]
    public int[] runeCells = { 0, 1, 7, 8, 16, 18 };
    [Tooltip("Separación entre la runa y la superficie, para evitar solaparse con la roca.")]
    public float surfaceOffset = 0.05f;
    [Tooltip("Hacia dónde mira la cara con runas. Vacío = hacia el jugador al empezar.")]
    public Transform faceToward;

    [Header("Colores")]
    public Color offColor = new Color(0.12f, 0.15f, 0.17f, 0.85f);
    public Color onColor = new Color(0.75f, 1f, 1f, 1f);
    public Color lightColor = new Color(0.4f, 0.9f, 1f, 1f);
    [Tooltip("Intensidad máxima de la luz que emiten las runas encendidas.")]
    public float lightIntensity = 3f;

    [Header("Encendido")]
    [Tooltip("Segundos entre el encendido de una runa y la siguiente.")]
    public float igniteStagger = 0.25f;
    [Tooltip("Segundos que tarda cada runa en llegar al brillo máximo.")]
    public float igniteFade = 0.6f;
    [Tooltip("Velocidad del parpadeo suave de las runas encendidas.")]
    public float pulseSpeed = 2f;

    private const int SheetColumns = 4;
    private const int SheetRows = 8;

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
        _renderer = GetComponent<Renderer>();
        if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();

        _collider = GetComponent<Collider>();
        if (_collider == null && GetComponent<MeshFilter>() != null)
            _collider = gameObject.AddComponent<MeshCollider>();

        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            _player = movement.transform;
            _playerInput = movement.GetComponent<PlayerInputManager>();
        }
        else
        {
            Debug.LogWarning("Monolith: no se encontró al jugador (PlayerMovement) en la escena.");
        }

        BuildRunes();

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
        UpdateRunes();
        UpdateInteraction();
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
            if (_ignited)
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
        if (_renderer == null || _collider == null)
        {
            Debug.LogWarning("Monolith: necesita un Renderer y un Collider para colocar las runas.");
            return;
        }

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
        Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;

        float width = runeSize > 0f ? runeSize : b.size.y * 0.12f;
        // Cada celda de la hoja mide 128x96 px (proporción 4:3)
        float height = width * 0.75f;
        float stepX = width * 1.25f;
        float stepY = height * 1.35f;
        float centerY = b.min.y + b.size.y * 0.55f;
        float rayLength = b.extents.magnitude * 2f + 2f;

        Transform parent = new GameObject("Runas").transform;
        parent.SetParent(transform, true);

        var materials = new System.Collections.Generic.List<Material>();
        int index = 0;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                float offsetX = (c - (columns - 1) * 0.5f) * stepX;
                float offsetY = ((rows - 1) * 0.5f - r) * stepY; // fila 0 arriba

                Vector3 origin = new Vector3(b.center.x, centerY + offsetY, b.center.z)
                                 + right * offsetX + facing * (b.extents.magnitude + 1f);
                Ray ray = new Ray(origin, -facing);

                if (!_collider.Raycast(ray, out RaycastHit hit, rayLength))
                    continue; // la roca no llega a ese punto: no se graba esta runa

                Vector3 normal = Vector3.Slerp(hit.normal, facing, 0.5f).normalized;
                int cell = runeCells != null && runeCells.Length > 0 ? runeCells[index % runeCells.Length] : index;
                index++;

                GameObject go = new GameObject("Runa_" + index);
                go.transform.SetParent(parent, true);
                go.transform.position = hit.point + normal * surfaceOffset;
                // Con -normal como "adelante", el texto se lee bien visto desde fuera
                go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);

                go.AddComponent<MeshFilter>().sharedMesh = CreateQuad(width, height, cell);

                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                Material mat = new Material(shader) { mainTexture = sheet, color = offColor };
                mr.sharedMaterial = mat;
                materials.Add(mat);
            }
        }

        _runeMaterials = materials.ToArray();

        if (_runeMaterials.Length == 0)
        {
            Debug.LogWarning("Monolith: no se pudo colocar ninguna runa sobre la superficie. Revisa el collider o 'faceToward'.");
            return;
        }

        // Luz suave frente al monolito que se enciende con las runas
        GameObject lightObj = new GameObject("LuzRunas");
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

    /// <summary>Quad centrado cuyo UV recorta la celda indicada de la hoja de runas.</summary>
    private static Mesh CreateQuad(float width, float height, int cell)
    {
        cell = Mathf.Clamp(cell, 0, SheetColumns * SheetRows - 1);
        int col = cell % SheetColumns;
        int row = cell / SheetColumns; // 0 = fila de arriba

        float u0 = col / (float)SheetColumns;
        float u1 = (col + 1) / (float)SheetColumns;
        float v1 = 1f - row / (float)SheetRows;
        float v0 = 1f - (row + 1) / (float)SheetRows;

        float hw = width * 0.5f, hh = height * 0.5f;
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
