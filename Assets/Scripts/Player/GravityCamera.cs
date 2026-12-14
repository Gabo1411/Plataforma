using UnityEngine;
using Cinemachine;

/// <summary>
/// Adapta la cámara FreeLook de Cinemachine para poder mirar hacia arriba y para
/// el poder de gravedad invertida:
///  - Con gravedad normal, el anillo más bajo de la órbita queda POR DEBAJO del jugador,
///    así se pueden ver las plataformas del techo.
///  - Con gravedad invertida, las órbitas se reflejan (la cámara pasa a estar debajo del
///    jugador, que camina por el techo) con una transición suave.
///  - Añade colisión de cámara para que no atraviese suelos, techos ni paredes.
///
/// Se añade sola al FreeLook al empezar la partida. Para ajustarla en el editor, añade
/// este componente al objeto "FreeLook Camera" y cambia los valores.
/// </summary>
public class GravityCamera : MonoBehaviour
{
    [Header("Cámara con gravedad normal")]
    [Tooltip("Altura del anillo más bajo respecto al jugador. Negativo = la cámara baja por debajo del jugador y mira hacia arriba.")]
    public float lowOrbitHeight = -2.5f;
    [Tooltip("Radio del anillo más bajo.")]
    public float lowOrbitRadius = 4f;
    [Tooltip("Posición vertical inicial de la cámara (0 = anillo bajo, 1 = anillo alto).")]
    [Range(0f, 1f)] public float startYAxis = 0.35f;

    [Header("Gravedad invertida")]
    [Tooltip("Segundos que tarda la cámara en pasar de un modo al otro.")]
    public float transitionTime = 0.6f;

    [Header("Colisión de cámara")]
    public bool avoidObstacles = true;
    [Tooltip("Radio de la esfera con la que la cámara detecta obstáculos.")]
    public float cameraRadius = 0.4f;
    [Tooltip("Distancia mínima a la que la cámara puede acercarse al jugador al esquivar un obstáculo.")]
    public float minDistanceFromTarget = 1.2f;

    private CinemachineFreeLook _freeLook;
    private PlayerMovement _player;
    private CinemachineFreeLook.Orbit[] _normal;
    private CinemachineFreeLook.Orbit[] _inverted;
    private float _blend; // 0 = normal, 1 = invertida

    /// <summary>Crea el componente automáticamente si la escena tiene un FreeLook.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<GravityCamera>() != null) return;

        CinemachineFreeLook freeLook = FindFirstObjectByType<CinemachineFreeLook>();
        if (freeLook != null)
            freeLook.gameObject.AddComponent<GravityCamera>();
    }

    void Start()
    {
        _freeLook = GetComponent<CinemachineFreeLook>();
        _player = FindFirstObjectByType<PlayerMovement>();
        if (_freeLook == null)
        {
            enabled = false;
            return;
        }

        // Órbitas de Cinemachine: [0] = anillo ALTO, [1] = medio, [2] = BAJO.
        // Eje Y de la cámara: valor 0 = anillo bajo (cámara más baja), valor 1 = anillo alto.
        CinemachineFreeLook.Orbit[] original = _freeLook.m_Orbits;
        _normal = new CinemachineFreeLook.Orbit[3];
        _inverted = new CinemachineFreeLook.Orbit[3];

        for (int i = 0; i < 3; i++) _normal[i] = original[i];

        // Con gravedad normal, el anillo bajo pasa a estar por debajo del jugador
        _normal[2].m_Height = lowOrbitHeight;
        _normal[2].m_Radius = lowOrbitRadius;

        // Con gravedad invertida, se refleja el conjunto: las alturas cambian de signo y se
        // invierte el orden, de modo que sigue valiendo "ratón hacia arriba = mirar hacia
        // arriba" y la cámara más baja queda muy por debajo del jugador (que está en el techo).
        for (int i = 0; i < 3; i++)
            _inverted[i] = new CinemachineFreeLook.Orbit(-_normal[2 - i].m_Height, _normal[2 - i].m_Radius);

        _freeLook.m_YAxis.Value = startYAxis;
        ApplyOrbits(0f);
        SetupCollision();
    }

    void Update()
    {
        if (_freeLook == null || _normal == null) return;

        float target = _player != null && _player.IsGravityInverted ? 1f : 0f;
        _blend = Mathf.MoveTowards(_blend, target, Time.unscaledDeltaTime / Mathf.Max(0.05f, transitionTime));

        ApplyOrbits(Mathf.SmoothStep(0f, 1f, _blend));
    }

    private void ApplyOrbits(float t)
    {
        for (int i = 0; i < 3; i++)
        {
            _freeLook.m_Orbits[i].m_Height = Mathf.Lerp(_normal[i].m_Height, _inverted[i].m_Height, t);
            _freeLook.m_Orbits[i].m_Radius = Mathf.Lerp(_normal[i].m_Radius, _inverted[i].m_Radius, t);
        }
    }

    private void SetupCollision()
    {
        CinemachineCollider col = GetComponent<CinemachineCollider>();
        if (col == null && avoidObstacles)
            col = gameObject.AddComponent<CinemachineCollider>();
        if (col == null) return;

        col.enabled = avoidObstacles;
        col.m_AvoidObstacles = avoidObstacles;
        col.m_CollideAgainst = ~0;
        col.m_IgnoreTag = "Player"; // no chocar con la cápsula del propio jugador
        col.m_Strategy = CinemachineCollider.ResolutionStrategy.PullCameraForward;
        col.m_CameraRadius = cameraRadius;
        col.m_MinimumDistanceFromTarget = minDistanceFromTarget;
        col.m_Damping = 0.2f;
        col.m_DampingWhenOccluded = 0f;
    }
}
