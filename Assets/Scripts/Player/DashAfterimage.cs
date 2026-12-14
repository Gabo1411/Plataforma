using UnityEngine;

/// <summary>
/// Copia translúcida del jugador que se queda atrás durante el dash y se desvanece.
/// Se crea con DashAfterimage.Spawn; se destruye sola al terminar.
/// </summary>
public class DashAfterimage : MonoBehaviour
{
    private Material[] _materials;
    private Mesh[] _bakedMeshes;
    private Color _color;
    private float _lifetime;
    private float _age;
    private Vector3 _startScale;

    private static Shader _shader;

    /// <summary>
    /// Crea una imagen residual a partir de todas las mallas visibles del origen
    /// (MeshRenderer y SkinnedMeshRenderer: estas últimas se congelan en su pose actual).
    /// </summary>
    public static void Spawn(GameObject source, Color color, float lifetime)
    {
        if (_shader == null) _shader = Shader.Find("Sprites/Default");
        if (_shader == null) return;

        GameObject root = new GameObject("DashAfterimage");
        root.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        root.transform.localScale = source.transform.lossyScale;

        var mats = new System.Collections.Generic.List<Material>();
        var baked = new System.Collections.Generic.List<Mesh>();

        foreach (MeshFilter mf in source.GetComponentsInChildren<MeshFilter>())
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled || mf.sharedMesh == null) continue;

            GameObject part = new GameObject("Parte");
            part.transform.SetParent(root.transform, false);
            part.transform.position = mf.transform.position;
            part.transform.rotation = mf.transform.rotation;
            part.transform.localScale = mf.transform.lossyScale;
            // lossyScale ya incluye la escala del padre (root usa la del origen): compensar
            part.transform.localScale = new Vector3(
                SafeDiv(mf.transform.lossyScale.x, root.transform.localScale.x),
                SafeDiv(mf.transform.lossyScale.y, root.transform.localScale.y),
                SafeDiv(mf.transform.lossyScale.z, root.transform.localScale.z));

            part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            MeshRenderer pr = part.AddComponent<MeshRenderer>();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;

            Material m = new Material(_shader) { color = color };
            pr.sharedMaterial = m;
            mats.Add(m);
        }

        // Personajes con esqueleto: se "fotografía" la pose actual en una malla estática
        foreach (SkinnedMeshRenderer smr in source.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!smr.enabled || smr.sharedMesh == null) continue;
            if (smr.name == "GoldenOutline") continue; // el contorno dorado no se copia

            Mesh snapshot = new Mesh();
            smr.BakeMesh(snapshot, true);
            baked.Add(snapshot);

            GameObject part = new GameObject("Parte");
            part.transform.SetParent(root.transform, false);
            part.transform.position = smr.transform.position;
            part.transform.rotation = smr.transform.rotation;
            // La malla ya incluye la escala del transform: solo se compensa la escala del padre
            part.transform.localScale = new Vector3(
                SafeDiv(1f, root.transform.localScale.x),
                SafeDiv(1f, root.transform.localScale.y),
                SafeDiv(1f, root.transform.localScale.z));

            part.AddComponent<MeshFilter>().sharedMesh = snapshot;
            MeshRenderer pr = part.AddComponent<MeshRenderer>();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;

            Material m = new Material(_shader) { color = color };
            var all = new Material[Mathf.Max(1, snapshot.subMeshCount)];
            for (int i = 0; i < all.Length; i++) all[i] = m;
            pr.sharedMaterials = all;
            mats.Add(m);
        }

        if (mats.Count == 0)
        {
            Destroy(root);
            return;
        }

        DashAfterimage a = root.AddComponent<DashAfterimage>();
        a._materials = mats.ToArray();
        a._bakedMeshes = baked.ToArray();
        a._color = color;
        a._lifetime = Mathf.Max(0.05f, lifetime);
        a._startScale = root.transform.localScale;
    }

    private static float SafeDiv(float a, float b)
    {
        return Mathf.Abs(b) < 1e-5f ? a : a / b;
    }

    void Update()
    {
        _age += Time.deltaTime;
        float t = Mathf.Clamp01(_age / _lifetime);

        Color c = _color;
        c.a = _color.a * (1f - t);
        foreach (Material m in _materials)
            if (m != null) m.color = c;

        transform.localScale = _startScale * Mathf.Lerp(1f, 0.85f, t);

        if (t >= 1f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (_materials != null)
            foreach (Material m in _materials)
                if (m != null) Destroy(m);

        if (_bakedMeshes != null)
            foreach (Mesh mesh in _bakedMeshes)
                if (mesh != null) Destroy(mesh);
    }
}
