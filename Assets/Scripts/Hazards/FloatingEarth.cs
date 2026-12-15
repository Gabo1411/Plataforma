using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Da a una plataforma (un cubo estirado) el aspecto de un pedazo de tierra flotante: bordes irregulares,
/// capas de césped, tierra y arcilla en los costados, y trozos de roca que cuelgan del borde.
///
/// Es solo presentación. El collider y la superficie por la que se camina no cambian: la cara de arriba y la de abajo
/// siguen siendo planas y a la misma altura que el cubo (también se camina por debajo con la gravedad invertida), y
/// el contorno solo sobresale hacia fuera, nunca se mete en la plataforma. Por eso los trozos que cuelgan salen
/// del borde hacia afuera, sin invadir el espacio de debajo.
///
/// USO: se añade a los prefabs de plataforma. La malla se genera sola a partir del tamaño del objeto y se ve también
/// en el editor (no se guarda en la escena). Necesita el material Resources/FloatingEarth.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class FloatingEarth : MonoBehaviour
{
    [Header("Forma")]
    [Tooltip("Cuánto puede sobresalir el borde de forma irregular (unidades de mundo). Nunca se mete hacia dentro.")]
    [Range(0f, 0.5f)] public float edgeRoughness = 0.3f;
    [Tooltip("Cuántos trozos de roca cuelgan del borde de abajo (0 = ninguno).")]
    [Range(0, 16)] public int hangingChunks = 12;
    [Tooltip("Largo máximo de los trozos que cuelgan del borde.")]
    public float hangingDepth = 1.7f;
    [Tooltip("Matas de hierba en el borde de arriba.")]
    public bool grassTufts = true;
    [Tooltip("Piedras pequeñas que flotan alrededor, fuera de la plataforma.")]
    [Range(0, 8)] public int floatingPebbles = 3;

    [Header("Base en punta (opcional)")]
    [Tooltip("Añade una punta de roca bajo la cara de abajo, como una isla flotante clásica. " +
             "Ocupa el espacio de debajo: no la actives en plataformas por las que se camina boca abajo.")]
    public bool deepTaper = false;
    [Tooltip("Largo de la punta.")]
    public float taperDepth = 3.5f;

    [Header("Estilo")]
    [Tooltip("Paleta de colores de la plataforma. Sirve para señalar rutas: por ejemplo, las plataformas que están una encima de otra " +
             "y dan acceso seguro a la parte de arriba.")]
    public Style style = Style.Tierra;

    /// <summary>Paletas disponibles, en el orden en que están en la textura Resources/FloatingEarth_Paleta (de abajo hacia arriba).</summary>
    public enum Style { Tierra, PiedraClara, Arena, PiedraOscura, Hielo }

    [Header("Variación")]
    [Tooltip("Semilla de la forma. 0 = según la posición de la plataforma (cada una sale distinta, siempre igual).")]
    public int seed = 0;

    private const string ChildName = "TierraFlotante";
    private const int PaletteColumns = 16;
    private const int PaletteRows = 8;     // filas de colores por estilo
    private const int PaletteStyles = 5;   // estilos apilados en la textura (40 filas en total)

    // Filas de la paleta (Resources/FloatingEarth): cada fila es un color con 16 variaciones de tono
    private const int RowMoss = 0, RowTopsoil = 1, RowSoil = 2, RowClay = 3, RowRock = 4, RowRockDark = 5, RowBottom = 6, RowLightMoss = 7;

    private Renderer _original;
    private GameObject _visual;
    private MeshRenderer _visualRenderer;
    private Mesh _mesh;

    void OnEnable()
    {
        _original = GetComponent<Renderer>();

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
        Remove(false);
        if (_original != null) _original.forceRenderingOff = false;
    }

    void OnValidate()
    {
#if UNITY_EDITOR
        EditorApplication.delayCall += () =>
        {
            if (this != null && isActiveAndEnabled && !Application.isPlaying && !BuildPipeline.isBuildingPlayer)
                Build();
        };
#endif
    }

    /// <summary>Genera (o regenera) el aspecto de tierra flotante.</summary>
    [ContextMenu("Reconstruir aspecto")]
    public void Build()
    {
        Remove(true);

        Material material = Resources.Load<Material>("FloatingEarth");
        if (material == null)
        {
            Debug.LogWarning("FloatingEarth: falta el material Resources/FloatingEarth; la plataforma se queda como está.", this);
            return;
        }

        Vector3 scale = transform.lossyScale;
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        if (scale.x < 0.01f || scale.y < 0.01f || scale.z < 0.01f) return;

        _mesh = BuildMesh(scale);
        if (!Application.isPlaying) _mesh.hideFlags = HideFlags.DontSave;

        _visual = new GameObject(ChildName);
        if (!Application.isPlaying) _visual.hideFlags = HideFlags.DontSave;
        _visual.transform.SetParent(transform, false);
        _visual.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _visualRenderer = _visual.AddComponent<MeshRenderer>();
        _visualRenderer.sharedMaterial = material;
        _visualRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        _visualRenderer.receiveShadows = true;

        // El cubo original deja de dibujarse (sin tocar su configuración guardada); el collider queda igual
        if (_original != null) _original.forceRenderingOff = true;

        // Si el cubo estaba oculto (plataforma que cayó), la copia también
        if (_original != null) _visualRenderer.enabled = _original.enabled;
    }

    /// <summary>Muestra u oculta la tierra (lo usa FallingPlatform junto con el cubo original).</summary>
    public void SetVisible(bool visible)
    {
        if (_visualRenderer != null) _visualRenderer.enabled = visible;
    }

    /// <summary>
    /// Quita la malla generada. immediate = true solo fuera de una activación o desactivación (al reconstruir);
    /// en otro caso, en el editor se hace después (Unity prohíbe destruir objetos mientras activa la jerarquía).
    /// </summary>
    private void Remove(bool immediate)
    {
        GameObject visual = _visual;
        Mesh mesh = _mesh;
        _visual = null;
        _visualRenderer = null;
        _mesh = null;

        if (visual == null && mesh == null) return;

        if (Application.isPlaying)
        {
            if (visual != null) Destroy(visual);
            if (mesh != null) Destroy(mesh);
        }
        else if (immediate)
        {
            if (visual != null) DestroyImmediate(visual);
            if (mesh != null) DestroyImmediate(mesh);
        }
        else
        {
#if UNITY_EDITOR
            EditorApplication.delayCall += () =>
            {
                if (visual != null) DestroyImmediate(visual);
                if (mesh != null) DestroyImmediate(mesh);
            };
#endif
        }
    }

    // ------------------------------------------------------------------
    // GENERACIÓN DE LA MALLA
    // ------------------------------------------------------------------

    private class MeshBuilder
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> triangles = new List<int>();

        /// <summary>Primera fila de la paleta del estilo elegido.</summary>
        public int styleOffset;

        /// <summary>Añade un triángulo plano (vértices propios) orientado hacia "outward".</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int row, float shade)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
            {
                Vector3 t = b; b = c; c = t;
            }

            Vector2 uv = new Vector2((Mathf.Clamp(Mathf.FloorToInt(shade * PaletteColumns), 0, PaletteColumns - 1) + 0.5f) / PaletteColumns,
                (styleOffset + row + 0.5f) / (PaletteRows * PaletteStyles));

            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int row, float shade)
        {
            Tri(a, b, c, outward, row, shade);
            Tri(a, c, d, outward, row, shade);
        }
    }

    private int SeedValue()
    {
        if (seed != 0) return seed;
        Vector3 p = transform.position;
        return Mathf.RoundToInt(p.x * 7.13f) * 73856093 ^ Mathf.RoundToInt(p.y * 5.31f) * 19349663 ^ Mathf.RoundToInt(p.z * 3.97f) * 83492791;
    }

    private Mesh BuildMesh(Vector3 s)
    {
        var rng = new System.Random(SeedValue());
        float hx = s.x * 0.5f, hz = s.z * 0.5f, ht = s.y * 0.5f;

        // --- Contorno: el perímetro del cubo con irregularidades que solo sobresalen hacia fuera ---
        var outline = new List<Vector2>();
        var normals = new List<Vector2>();
        AddEdge(outline, normals, new Vector2(-hx, -hz), new Vector2(hx, -hz), new Vector2(0f, -1f), rng);
        AddEdge(outline, normals, new Vector2(hx, -hz), new Vector2(hx, hz), new Vector2(1f, 0f), rng);
        AddEdge(outline, normals, new Vector2(hx, hz), new Vector2(-hx, hz), new Vector2(0f, 1f), rng);
        AddEdge(outline, normals, new Vector2(-hx, hz), new Vector2(-hx, -hz), new Vector2(-1f, 0f), rng);

        int n = outline.Count;
        var roughness = new float[n];
        for (int i = 0; i < n; i++)
            roughness[i] = edgeRoughness * Mathf.Pow((float)rng.NextDouble(), 1.4f);

        // Cuatro anillos de arriba abajo: labio de césped, tierra, arcilla y base
        float yTop = ht, yLip = ht - 0.18f * s.y, yMid = ht - 0.55f * s.y, yBottom = -ht;
        Vector3[] ringA = Ring(outline, normals, roughness, 0.07f, yTop);
        Vector3[] ringB = Ring(outline, normals, roughness, -0.02f, yLip);
        Vector3[] ringC = Ring(outline, normals, roughness, 0.14f, yMid);
        Vector3[] ringD = Ring(outline, normals, roughness, 0.02f, yBottom);

        var mb = new MeshBuilder { styleOffset = Mathf.Clamp((int)style, 0, PaletteStyles - 1) * PaletteRows };

        // Anillo interior de la cara de arriba (a la misma altura): rompe el abanico radial en parches de césped
        var inner = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float k = 0.5f + 0.18f * (float)rng.NextDouble();
            inner[i] = new Vector3(ringA[i].x * k, yTop, ringA[i].z * k);
        }

        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Vector3 outward = new Vector3((normals[i].x + normals[j].x) * 0.5f, 0f, (normals[i].y + normals[j].y) * 0.5f);

            mb.Quad(ringA[i], ringA[j], ringB[j], ringB[i], outward, RowMoss, 0.25f + 0.5f * (float)rng.NextDouble());
            mb.Quad(ringB[i], ringB[j], ringC[j], ringC[i], outward, RowTopsoil, 0.2f + 0.6f * (float)rng.NextDouble());
            mb.Quad(ringC[i], ringC[j], ringD[j], ringD[i], outward, rng.NextDouble() < 0.55 ? RowClay : RowSoil, 0.15f + 0.7f * (float)rng.NextDouble());

            // Cara de arriba: franja entre el borde y el anillo interior, y abanico central (parches de dos verdes)
            mb.Tri(ringA[i], ringA[j], inner[j], Vector3.up, rng.NextDouble() < 0.3 ? RowLightMoss : RowMoss, 0.3f + 0.4f * (float)rng.NextDouble());
            mb.Tri(ringA[i], inner[j], inner[i], Vector3.up, rng.NextDouble() < 0.3 ? RowLightMoss : RowMoss, 0.3f + 0.4f * (float)rng.NextDouble());
            mb.Tri(new Vector3(0f, yTop, 0f), inner[i], inner[j], Vector3.up, rng.NextDouble() < 0.3 ? RowLightMoss : RowMoss, 0.3f + 0.4f * (float)rng.NextDouble());
            mb.Tri(new Vector3(0f, yBottom, 0f), ringD[i], ringD[j], Vector3.down, RowBottom, 0.1f + 0.6f * (float)rng.NextDouble());
        }

        // --- Trozos de roca que cuelgan del borde, hacia fuera ---
        int chunks = Mathf.Min(hangingChunks, n);
        if (chunks > 0 && hangingDepth > 0.01f)
        {
            var used = new HashSet<int>();
            for (int c = 0; c < chunks; c++)
            {
                int i = rng.Next(n);
                if (!used.Add(i)) continue;
                int j = (i + 1) % n;

                Vector3 a = ringD[i], b = ringD[j];
                Vector3 mid = (a + b) * 0.5f;
                Vector3 outward = new Vector3((normals[i].x + normals[j].x) * 0.5f, 0f, (normals[i].y + normals[j].y) * 0.5f).normalized;
                float depth = hangingDepth * (0.35f + 0.65f * (float)rng.NextDouble());
                Vector3 apex = mid + outward * (0.15f + 0.5f * (float)rng.NextDouble()) + Vector3.down * depth;
                Vector3 back = mid - outward * 0.15f + Vector3.up * 0.1f;
                float shade = 0.2f + 0.6f * (float)rng.NextDouble();
                int row = rng.NextDouble() < 0.5 ? RowRock : RowRockDark;

                mb.Tri(a, b, apex, outward + Vector3.down * 0.5f, row, shade);
                mb.Tri(a, apex, back, (a - mid).normalized + outward * 0.3f, RowRockDark, 0.2f + 0.5f * (float)rng.NextDouble());
                mb.Tri(b, back, apex, (b - mid).normalized + outward * 0.3f, RowRockDark, 0.2f + 0.5f * (float)rng.NextDouble());
            }
        }

        // --- Matas de hierba en el borde de arriba ---
        if (grassTufts)
        {
            for (int i = 0; i < n; i++)
            {
                if (rng.NextDouble() < 0.35) continue;
                int j = (i + 1) % n;
                Vector3 p = Vector3.Lerp(ringA[i], ringA[j], 0.5f);
                Vector3 outward = new Vector3((normals[i].x + normals[j].x) * 0.5f, 0f, (normals[i].y + normals[j].y) * 0.5f).normalized;
                Vector3 along = (ringA[j] - ringA[i]).normalized;
                float width = 0.22f + 0.16f * (float)rng.NextDouble();
                float height = 0.2f + 0.2f * (float)rng.NextDouble();
                Vector3 baseCenter = p - outward * 0.12f;
                Vector3 tip = baseCenter + Vector3.up * height + outward * 0.05f;
                Vector3 l = baseCenter - along * width * 0.5f, r = baseCenter + along * width * 0.5f;
                mb.Tri(l, r, tip, outward + Vector3.up * 0.4f, RowLightMoss, 0.3f + 0.6f * (float)rng.NextDouble());
                mb.Tri(l, tip, baseCenter - outward * 0.12f, -outward + Vector3.up, RowMoss, 0.3f + 0.5f * (float)rng.NextDouble());
                mb.Tri(r, baseCenter - outward * 0.12f, tip, -outward + Vector3.up, RowMoss, 0.3f + 0.5f * (float)rng.NextDouble());
            }
        }

        // --- Piedras pequeñas flotando fuera de la plataforma ---
        for (int k = 0; k < floatingPebbles; k++)
        {
            int i = rng.Next(n);
            Vector3 outward = new Vector3(normals[i].x, 0f, normals[i].y);
            Vector3 center = ringD[i] + outward * (0.9f + 1.2f * (float)rng.NextDouble()) + Vector3.down * (0.2f + 1.8f * (float)rng.NextDouble());
            AddPebble(mb, center, 0.16f + 0.2f * (float)rng.NextDouble(), rng);
        }

        // --- Punta de roca (opcional) ---
        if (deepTaper && taperDepth > 0.1f)
            AddTaper(mb, ringD, normals, s, yBottom, rng);

        // Coordenadas locales: se divide por la escala para que la malla tenga el tamaño correcto en el mundo
        var vertices = new Vector3[mb.vertices.Count];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = mb.vertices[i];
            vertices[i] = new Vector3(v.x / s.x, v.y / s.y, v.z / s.z);
        }

        var mesh = new Mesh { name = "TierraFlotante" };
        mesh.indexFormat = vertices.Length > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, mb.uvs);
        mesh.SetTriangles(mb.triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Piedra pequeña: un octaedro irregular.</summary>
    private static void AddPebble(MeshBuilder mb, Vector3 c, float size, System.Random rng)
    {
        Vector3 Jit(Vector3 v) => c + new Vector3(v.x * (0.8f + 0.5f * (float)rng.NextDouble()), v.y * (0.8f + 0.5f * (float)rng.NextDouble()), v.z * (0.8f + 0.5f * (float)rng.NextDouble())) * size;
        Vector3 top = Jit(new Vector3(0f, 1f, 0f)), bottom = Jit(new Vector3(0f, -1f, 0f));
        Vector3 e0 = Jit(new Vector3(1f, 0f, 0f)), e1 = Jit(new Vector3(0f, 0f, 1f)), e2 = Jit(new Vector3(-1f, 0f, 0f)), e3 = Jit(new Vector3(0f, 0f, -1f));
        Vector3[] ring = { e0, e1, e2, e3 };
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % 4];
            int row = rng.NextDouble() < 0.5 ? RowRock : RowRockDark;
            mb.Tri(a, b, top, (a + b) * 0.5f - c + Vector3.up * 0.3f, row, 0.2f + 0.6f * (float)rng.NextDouble());
            mb.Tri(a, b, bottom, (a + b) * 0.5f - c + Vector3.down * 0.3f, RowRockDark, 0.2f + 0.5f * (float)rng.NextDouble());
        }
    }

    private static void AddEdge(List<Vector2> outline, List<Vector2> normals, Vector2 from, Vector2 to, Vector2 outward, System.Random rng)
    {
        float length = Vector2.Distance(from, to);
        int segments = Mathf.Max(2, Mathf.CeilToInt(length / 1.5f));
        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)segments;
            // Un pequeño desplazamiento a lo largo del borde (menos en las esquinas)
            float shift = i == 0 ? 0f : ((float)rng.NextDouble() - 0.5f) * 0.4f / segments;
            outline.Add(Vector2.Lerp(from, to, Mathf.Clamp01(t + shift)));
            normals.Add(outward);
        }
    }

    private static Vector3[] Ring(List<Vector2> outline, List<Vector2> normals, float[] roughness, float extra, float y)
    {
        var ring = new Vector3[outline.Count];
        for (int i = 0; i < ring.Length; i++)
        {
            // Siempre hacia fuera (>= 0) para no recortar la plataforma
            float offset = Mathf.Max(0f, roughness[i] + extra);
            Vector2 p = outline[i] + normals[i] * offset;
            // En las esquinas el desplazamiento también se aplica en el otro eje
            ring[i] = new Vector3(p.x, y, p.y);
        }
        return ring;
    }

    private void AddTaper(MeshBuilder mb, Vector3[] ringD, List<Vector2> normals, Vector3 s, float yBottom, System.Random rng)
    {
        int n = ringD.Length;
        float[] depths = { 0.38f, 0.72f, 1f };
        float[] shrink = { 0.7f, 0.4f, 0.0f };

        Vector3[] previous = ringD;
        for (int level = 0; level < depths.Length; level++)
        {
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = ringD[i];
                float jitter = 0.85f + 0.3f * (float)rng.NextDouble();
                ring[i] = new Vector3(p.x * shrink[level] * jitter, yBottom - taperDepth * depths[level] * (0.9f + 0.2f * (float)rng.NextDouble()), p.z * shrink[level] * jitter);
            }

            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 outward = new Vector3((normals[i].x + normals[j].x) * 0.5f, -0.3f, (normals[i].y + normals[j].y) * 0.5f);
                mb.Quad(previous[i], previous[j], ring[j], ring[i], outward, level == 2 ? RowRockDark : RowRock, 0.15f + 0.7f * (float)rng.NextDouble());
            }
            previous = ring;
        }
    }
}
