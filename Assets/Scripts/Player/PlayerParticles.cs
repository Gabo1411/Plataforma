using UnityEngine;
using Cinemachine;

/// <summary>
/// Genera partículas de polvo al caminar/correr y una estela (trail)
/// tipo Blink de Tracer al hacer dash.
/// Se coloca en el mismo GameObject del jugador.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
public class PlayerParticles : MonoBehaviour
{
    [Header("Polvo al moverse")]
    [Tooltip("Color del polvo.")]
    public Color dustColor = new Color(0.7f, 0.6f, 0.5f, 0.6f);
    [Tooltip("Velocidad mínima del jugador para emitir polvo.")]
    public float minSpeedForDust = 2f;
    [Tooltip("Partículas por segundo al moverse a máxima velocidad.")]
    public float dustEmissionRate = 15f;

    [Header("Estela del Dash (estilo Tracer)")]
    [Tooltip("Color de la estela al inicio.")]
    public Color trailStartColor = new Color(0.4f, 0.7f, 1f, 0.9f);
    [Tooltip("Color de la estela al final.")]
    public Color trailEndColor = new Color(0.6f, 0.85f, 1f, 0f);
    [Tooltip("Ancho de la estela.")]
    public float trailWidth = 0.5f;
    [Tooltip("Tiempo en segundos que tarda la estela en desvanecerse.")]
    public float trailFadeTime = 0.3f;

    [Header("Dash - Efectos extra")]
    [Tooltip("Color del destello y las chispas al iniciar el dash.")]
    public Color dashFlashColor = new Color(0.7f, 0.95f, 1f, 1f);
    [Tooltip("Cantidad de chispas del destello inicial.")]
    public int dashBurstCount = 30;
    [Tooltip("Líneas de velocidad que se quedan atrás durante el dash.")]
    public bool dashSpeedLines = true;
    [Tooltip("Segundos entre cada imagen residual (silueta) durante el dash. 0 = desactivadas.")]
    public float afterimageInterval = 0.045f;
    [Tooltip("Segundos que tarda en desvanecerse cada imagen residual.")]
    public float afterimageLifetime = 0.35f;
    public Color afterimageColor = new Color(0.4f, 0.8f, 1f, 0.5f);
    [Tooltip("Grados extra de campo de visión de la cámara durante el dash. 0 = sin efecto.")]
    public float dashFovBoost = 14f;
    [Tooltip("Rapidez con la que la cámara se abre al empezar el dash.")]
    public float fovInSpeed = 18f;
    [Tooltip("Rapidez con la que la cámara vuelve a la normalidad.")]
    public float fovOutSpeed = 6f;

    private PlayerMovement _movement;
    private ParticleSystem _dustPS;
    private TrailRenderer _dashTrail;
    private bool _wasDashing;

    // Efectos extra del dash
    private ParticleSystem _burstPS;
    private ParticleSystem _linesPS;
    private float _afterimageTimer;
    private CinemachineFreeLook _freeLook;
    private CinemachineVirtualCamera _virtualCam;
    private float _baseFov;
    private bool _fovReady;

    void Start()
    {
        _movement = GetComponent<PlayerMovement>();
        CreateDustSystem();
        CreateDashTrail();
        CreateDashBurst();
        CreateSpeedLines();
        FindCameraRig();
    }

    void Update()
    {
        HandleDust();
        HandleDashTrail();
        HandleDashEffects();
    }

    void OnDisable()
    {
        // Devolver la cámara a su campo de visión original
        if (_fovReady) SetFov(_baseFov);
    }

    // ============================================================
    // POLVO AL CAMINAR
    // ============================================================

    private void HandleDust()
    {
        if (_dustPS == null) return;

        // Emitir polvo solo si está en el suelo y moviéndose
        bool shouldEmit = _movement.IsGrounded &&
                          _movement.HorizontalSpeed > minSpeedForDust &&
                          _movement.CanMove;

        // Ajustar emisión proporcionalmente a la velocidad
        if (shouldEmit)
        {
            float speedRatio = _movement.HorizontalSpeed / _movement.maxSpeed;
            var emission = _dustPS.emission;
            emission.rateOverTime = dustEmissionRate * speedRatio;

            if (!_dustPS.isPlaying)
                _dustPS.Play();
        }
        else
        {
            var emission = _dustPS.emission;
            emission.rateOverTime = 0f;
        }
    }

    // ============================================================
    // ESTELA DEL DASH (TRAIL RENDERER)
    // ============================================================

    private void HandleDashTrail()
    {
        if (_dashTrail == null) return;

        if (_movement.IsDashing)
        {
            // Activar la estela mientras dura el dash
            _dashTrail.emitting = true;
        }
        else if (_wasDashing && !_movement.IsDashing)
        {
            // Al terminar el dash, dejar de emitir (la estela existente se desvanece sola)
            _dashTrail.emitting = false;
        }

        _wasDashing = _movement.IsDashing;
    }

    // ============================================================
    // CREACIÓN POR CÓDIGO
    // ============================================================

    private void CreateDustSystem()
    {
        GameObject dustObj = new GameObject("DustParticles");
        dustObj.transform.SetParent(transform);
        // Posicionar en los pies del jugador
        dustObj.transform.localPosition = new Vector3(0f, 0f, 0f);
        dustObj.transform.localRotation = Quaternion.identity;

        _dustPS = dustObj.AddComponent<ParticleSystem>();
        _dustPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // Main
        var main = _dustPS.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
        main.startColor = dustColor;
        main.gravityModifier = -0.2f; // Sube ligeramente
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 30;

        // Emission
        var emission = _dustPS.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f; // Controlado dinámicamente

        // Shape: semicírculo en el suelo
        var shape = _dustPS.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.3f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        // Color over lifetime: desvanecerse
        var colorOverLifetime = _dustPS.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient dustGradient = new Gradient();
        dustGradient.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(dustColor, 0f),
                new GradientColorKey(dustColor, 0.5f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(dustColor.a, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLifetime.color = dustGradient;

        // Size over lifetime: se agrandan un poco y desaparecen
        var sizeOverLifetime = _dustPS.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.3f, 1f),
                new Keyframe(1f, 0.3f)
            )
        );

        // Renderer
        var renderer = dustObj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        Material mat = new Material(Shader.Find("Sprites/Default"));
        mat.color = dustColor;
        renderer.material = mat;
    }

    private void CreateDashTrail()
    {
        // Crear hijo para el TrailRenderer (posicionado en el centro del jugador)
        GameObject trailObj = new GameObject("DashTrail");
        trailObj.transform.SetParent(transform);
        trailObj.transform.localPosition = new Vector3(0f, 0.5f, 0f);

        _dashTrail = trailObj.AddComponent<TrailRenderer>();

        // Duración: cuánto tarda en desaparecer la estela
        _dashTrail.time = trailFadeTime;

        // Ancho: empieza ancho y se adelgaza (como el blink de Tracer)
        _dashTrail.widthMultiplier = trailWidth;
        AnimationCurve widthCurve = new AnimationCurve();
        widthCurve.AddKey(0f, 1f);
        widthCurve.AddKey(0.5f, 0.6f);
        widthCurve.AddKey(1f, 0f);
        _dashTrail.widthCurve = widthCurve;

        // Color: gradiente de color intenso → transparente
        Gradient trailGradient = new Gradient();
        trailGradient.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(trailStartColor, 0f),
                new GradientColorKey(trailEndColor, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(trailStartColor.a, 0f),
                new GradientAlphaKey(0.5f, 0.3f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        _dashTrail.colorGradient = trailGradient;

        // Material
        Material trailMat = new Material(Shader.Find("Sprites/Default"));
        trailMat.color = Color.white; // El color viene del gradient
        _dashTrail.material = trailMat;

        // Suavizado
        _dashTrail.minVertexDistance = 0.05f;
        _dashTrail.numCornerVertices = 4;
        _dashTrail.numCapVertices = 4;

        // Empieza desactivado
        _dashTrail.emitting = false;
    }

    // ============================================================
    // DASH: EFECTOS EXTRA (destello, líneas, imágenes residuales, FOV)
    // ============================================================

    private void HandleDashEffects()
    {
        bool dashing = _movement.IsDashing;
        bool started = dashing && !_wasDashingEffects;
        bool ended = !dashing && _wasDashingEffects;
        _wasDashingEffects = dashing;

        if (started) OnDashStart();
        if (ended) OnDashEnd();

        if (dashing)
        {
            // Imágenes residuales a intervalos regulares
            if (afterimageInterval > 0f)
            {
                _afterimageTimer -= Time.deltaTime;
                if (_afterimageTimer <= 0f)
                {
                    _afterimageTimer = afterimageInterval;
                    DashAfterimage.Spawn(gameObject, afterimageColor, afterimageLifetime);
                }
            }

            // Las líneas siguen al jugador y apuntan hacia atrás
            if (_linesPS != null)
            {
                _linesPS.transform.position = transform.position + Vector3.up * 0.3f;
                _linesPS.transform.rotation = Quaternion.LookRotation(-transform.forward, Vector3.up);
            }
        }

        UpdateFov(dashing);
    }

    private bool _wasDashingEffects;

    private void OnDashStart()
    {
        _afterimageTimer = 0f;

        if (_burstPS != null)
        {
            _burstPS.transform.position = transform.position + Vector3.up * 0.4f;
            _burstPS.Emit(dashBurstCount);
        }

        if (dashSpeedLines && _linesPS != null)
        {
            _linesPS.transform.position = transform.position + Vector3.up * 0.3f;
            _linesPS.transform.rotation = Quaternion.LookRotation(-transform.forward, Vector3.up);
            var emission = _linesPS.emission;
            emission.rateOverTime = 70f;
            if (!_linesPS.isPlaying) _linesPS.Play();
        }
    }

    private void OnDashEnd()
    {
        if (_linesPS != null)
        {
            var emission = _linesPS.emission;
            emission.rateOverTime = 0f;
        }
    }

    private void CreateDashBurst()
    {
        GameObject obj = new GameObject("DashBurst");
        obj.transform.SetParent(transform);
        obj.transform.localPosition = Vector3.zero;

        _burstPS = obj.AddComponent<ParticleSystem>();
        _burstPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _burstPS.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = dashFlashColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        var emission = _burstPS.emission;
        emission.enabled = false; // solo se emiten con Emit()

        var shape = _burstPS.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;

        var colorOverLifetime = _burstPS.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(dashFlashColor, 0.4f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = g;

        var sizeOverLifetime = _burstPS.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var renderer = obj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.material = new Material(Shader.Find("Sprites/Default"));
    }

    private void CreateSpeedLines()
    {
        GameObject obj = new GameObject("DashSpeedLines");
        obj.transform.SetParent(transform);
        obj.transform.localPosition = Vector3.zero;

        _linesPS = obj.AddComponent<ParticleSystem>();
        _linesPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _linesPS.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        main.startColor = new Color(dashFlashColor.r, dashFlashColor.g, dashFlashColor.b, 0.8f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 150;

        var emission = _linesPS.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        // Cono hacia atrás (la rotación del objeto se orienta en HandleDashEffects)
        var shape = _linesPS.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.45f;

        var colorOverLifetime = _linesPS.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(dashFlashColor, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = g;

        var renderer = obj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 5f;
        renderer.velocityScale = 0.05f;
        renderer.material = new Material(Shader.Find("Sprites/Default"));
    }

    // ---------- Campo de visión (Cinemachine) ----------

    private void FindCameraRig()
    {
        _freeLook = FindFirstObjectByType<CinemachineFreeLook>();
        if (_freeLook != null)
        {
            _baseFov = _freeLook.m_Lens.FieldOfView;
            _fovReady = true;
            return;
        }

        _virtualCam = FindFirstObjectByType<CinemachineVirtualCamera>();
        if (_virtualCam != null)
        {
            _baseFov = _virtualCam.m_Lens.FieldOfView;
            _fovReady = true;
        }
    }

    private void UpdateFov(bool dashing)
    {
        if (!_fovReady || dashFovBoost <= 0f) return;

        float target = _baseFov + (dashing ? dashFovBoost : 0f);
        float current = GetFov();
        float speed = dashing ? fovInSpeed : fovOutSpeed;
        SetFov(Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * Time.deltaTime)));
    }

    private float GetFov()
    {
        if (_freeLook != null) return _freeLook.m_Lens.FieldOfView;
        if (_virtualCam != null) return _virtualCam.m_Lens.FieldOfView;
        return _baseFov;
    }

    private void SetFov(float fov)
    {
        if (_freeLook != null)
        {
            _freeLook.m_Lens.FieldOfView = fov;
            if (!_freeLook.m_CommonLens)
            {
                for (int i = 0; i < 3; i++)
                {
                    CinemachineVirtualCamera rig = _freeLook.GetRig(i);
                    if (rig != null) rig.m_Lens.FieldOfView = fov;
                }
            }
        }
        else if (_virtualCam != null)
        {
            _virtualCam.m_Lens.FieldOfView = fov;
        }
    }
}
