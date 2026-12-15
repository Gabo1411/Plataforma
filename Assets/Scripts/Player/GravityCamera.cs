using UnityEngine;
using UnityEngine.SceneManagement;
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
    [Tooltip("Si está activo, la cámara se da la vuelta (gira 180°) al invertir la gravedad, y el mundo se ve boca abajo " +
             "para que el personaje siga viéndose con los pies abajo. Si no, la cámara solo cambia de posición sin girar.")]
    public bool flipCamera = true;
    [Tooltip("Cuántos grados gira la cámara al invertir la gravedad (180 = completamente dada vuelta).")]
    public float flipAngle = 180f;

    [Header("Colisión de cámara")]
    public bool avoidObstacles = true;
    [Tooltip("Radio de la esfera con la que la cámara detecta obstáculos.")]
    public float cameraRadius = 0.4f;
    [Tooltip("Distancia mínima a la que la cámara puede acercarse al jugador al esquivar un obstáculo.")]
    public float minDistanceFromTarget = 1.2f;

    /// <summary>Clave donde se guarda la preferencia del jugador (menú de pausa).</summary>
    public const string PreferenceKey = "CamaraGiraConGravedad";

    /// <summary>La cámara activa de la escena (null si no hay).</summary>
    public static GravityCamera Current { get; private set; }

    /// <summary>
    /// Si la cámara se da la vuelta junto al personaje al invertir la gravedad. Se puede cambiar en cualquier momento
    /// (el menú de pausa lo hace) y la elección se recuerda entre partidas.
    /// </summary>
    public bool FlipWithGravity
    {
        get => flipCamera;
        set
        {
            if (flipCamera == value) return;
            flipCamera = value;
            PlayerPrefs.SetInt(PreferenceKey, value ? 1 : 0);
            PlayerPrefs.Save();
            if (_normal != null) BuildInverted();
        }
    }

    private CinemachineFreeLook _freeLook;
    private PlayerMovement _player;
    private CinemachineFreeLook.Orbit[] _original;   // órbitas tal como están guardadas en la escena
    private CinemachineFreeLook.Orbit[] _normal;
    private CinemachineFreeLook.Orbit[] _inverted;
    private float _blend; // 0 = normal, 1 = invertida
    private bool _xInvertedBase;

    private static bool _hooked;

    /// <summary>
    /// Crea el componente automáticamente si la escena tiene un FreeLook. Se repite en cada carga de escena:
    /// al reiniciar el nivel se carga una escena nueva y el componente añadido por código se perdería
    /// (la cámara dejaba de girar y de colisionar).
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
        if (FindFirstObjectByType<GravityCamera>() != null) return;

        CinemachineFreeLook freeLook = FindFirstObjectByType<CinemachineFreeLook>();
        if (freeLook != null)
            freeLook.gameObject.AddComponent<GravityCamera>();
    }

    void Start()
    {
        _freeLook = GetComponent<CinemachineFreeLook>();
        _player = FindFirstObjectByType<PlayerMovement>();
        Current = this;

        // La preferencia del jugador (menú de pausa) manda sobre el valor del Inspector
        if (PlayerPrefs.HasKey(PreferenceKey))
            flipCamera = PlayerPrefs.GetInt(PreferenceKey) == 1;
        if (_freeLook == null)
        {
            enabled = false;
            return;
        }

        // Órbitas de Cinemachine: [0] = anillo ALTO, [1] = medio, [2] = BAJO.
        // Eje Y de la cámara: valor 0 = anillo bajo (cámara más baja), valor 1 = anillo alto.
        CinemachineFreeLook.Orbit[] original = _freeLook.m_Orbits;
        _original = new CinemachineFreeLook.Orbit[3];
        for (int i = 0; i < 3; i++) _original[i] = original[i];
        _normal = new CinemachineFreeLook.Orbit[3];
        _inverted = new CinemachineFreeLook.Orbit[3];

        for (int i = 0; i < 3; i++) _normal[i] = original[i];

        // Con gravedad normal, el anillo bajo pasa a estar por debajo del jugador
        _normal[2].m_Height = lowOrbitHeight;
        _normal[2].m_Radius = lowOrbitRadius;

        BuildInverted();

        _xInvertedBase = _freeLook.m_XAxis.m_InvertInput;

        _freeLook.m_YAxis.Value = startYAxis;
        ApplyOrbits(0f);
        SetupCollision();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    /// <summary>Calcula las órbitas de la gravedad invertida según si la cámara gira o no.</summary>
    private void BuildInverted()
    {
        if (flipCamera)
        {
            // Cámara dada vuelta: se reflejan las alturas (cambian de signo) y se mantiene el orden.
            // Con la imagen girada 180°, todo se comporta igual que con gravedad normal pero boca abajo.
            for (int i = 0; i < 3; i++)
                _inverted[i] = new CinemachineFreeLook.Orbit(-_normal[i].m_Height, _normal[i].m_Radius);
        }
        else
        {
            // Cámara sin girar: se reflejan las alturas y se invierte el orden, de modo que sigue
            // valiendo "ratón hacia arriba = mirar hacia arriba" y la cámara más baja queda muy por
            // debajo del jugador (que está en el techo).
            for (int i = 0; i < 3; i++)
                _inverted[i] = new CinemachineFreeLook.Orbit(-_normal[2 - i].m_Height, _normal[2 - i].m_Radius);
        }
    }

    void Update()
    {
        if (_freeLook == null || _normal == null) return;

        float target = _player != null && _player.IsGravityInverted ? 1f : 0f;
        _blend = Mathf.MoveTowards(_blend, target, Time.unscaledDeltaTime / Mathf.Max(0.05f, transitionTime));

        float smooth = Mathf.SmoothStep(0f, 1f, _blend);
        ApplyOrbits(smooth);
        ApplyRoll(smooth);
    }

    /// <summary>Gira la cámara sobre su eje de visión y ajusta el ratón horizontal para que no se sienta al revés.</summary>
    private void ApplyRoll(float t)
    {
        // Sin giro la cámara se queda derecha (y si se acaba de desactivar con la gravedad invertida, vuelve a su sitio)
        float dutch = flipCamera ? Mathf.Lerp(0f, flipAngle, t) : 0f;
        _freeLook.m_Lens.Dutch = dutch;
        if (!_freeLook.m_CommonLens)
        {
            for (int i = 0; i < 3; i++)
            {
                CinemachineVirtualCamera rig = _freeLook.GetRig(i);
                if (rig != null) rig.m_Lens.Dutch = dutch;
            }
        }

        // Con la imagen boca abajo, mover el ratón a la derecha giraría la vista al revés: se invierte el eje
        bool flipped = flipCamera && dutch > flipAngle * 0.5f;
        _freeLook.m_XAxis.m_InvertInput = flipped ? !_xInvertedBase : _xInvertedBase;
    }

    /// <summary>
    /// Deja la cámara con los valores guardados en la escena (órbitas, desplazamiento de los rigs y giro).
    /// Lo llama GravityCameraSaveGuard al salir del modo Play: la opción "Save During Play" de Cinemachine copia
    /// al editor los valores que tiene la cámara en ese momento, y sin esto las órbitas modificadas durante la partida
    /// (anillo bajo, espejo con gravedad invertida) se quedaban guardadas en la escena y descolocaban el gizmo.
    /// </summary>
    public void RestoreSceneValues()
    {
        if (_freeLook == null || _original == null) return;

        for (int i = 0; i < 3; i++)
        {
            _freeLook.m_Orbits[i] = _original[i];

            // Cinemachine copia las órbitas al desplazamiento de cada rig; se devuelve también
            CinemachineVirtualCamera rig = _freeLook.GetRig(i);
            CinemachineTransposer transposer = rig != null ? rig.GetCinemachineComponent<CinemachineTransposer>() : null;
            if (transposer != null)
                transposer.m_FollowOffset = new Vector3(0f, _original[i].m_Height, -_original[i].m_Radius);
        }

        _freeLook.m_Lens.Dutch = 0f;
        if (!_freeLook.m_CommonLens)
        {
            for (int i = 0; i < 3; i++)
            {
                CinemachineVirtualCamera rig = _freeLook.GetRig(i);
                if (rig != null) rig.m_Lens.Dutch = 0f;
            }
        }
        _freeLook.m_XAxis.m_InvertInput = _xInvertedBase;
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
