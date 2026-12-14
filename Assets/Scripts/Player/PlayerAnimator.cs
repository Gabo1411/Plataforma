using UnityEngine;

/// <summary>
/// Conecta el movimiento del jugador con el Animator del modelo (hijo del jugador).
/// Parámetros del Animator: Speed, MoveAnimSpeed, Grounded, AirTime, Dashing, Dead, Victory y el trigger Hit.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
public class PlayerAnimator : MonoBehaviour
{
    [Header("Carrera")]
    [Tooltip("Velocidad horizontal a la que la animación de correr va a velocidad normal.")]
    public float runAnimBaseSpeed = 8f;
    [Tooltip("Máxima aceleración de la animación al correr más rápido que la velocidad base.")]
    public float maxRunAnimSpeed = 1.6f;
    [Tooltip("Suavizado del cambio entre quieto, caminar y correr.")]
    public float speedDamping = 0.08f;

    [Header("Aire")]
    [Tooltip("Segundos en el aire antes de pasar a la pose de salto (evita parpadeos al bajar rampas).")]
    public float coyoteTime = 0.08f;
    [Tooltip("Punto (0-1) de la animación de salto al despegar.")]
    [Range(0f, 1f)] public float airTakeoffPose = 0.14f;
    [Tooltip("Punto (0-1) de la animación de salto en lo más alto.")]
    [Range(0f, 1f)] public float airApexPose = 0.38f;
    [Tooltip("Punto (0-1) de la animación de salto al caer rápido.")]
    [Range(0f, 1f)] public float airFallPose = 0.56f;
    [Tooltip("Velocidad de subida que equivale a la pose de despegue.")]
    public float risingSpeedReference = 15f;
    [Tooltip("Velocidad de caída que equivale a la pose de caída completa.")]
    public float fallingSpeedReference = 20f;
    [Tooltip("Rapidez con la que la pose del aire sigue a la velocidad vertical.")]
    public float airPoseResponse = 4f;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MoveAnimSpeedId = Animator.StringToHash("MoveAnimSpeed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int AirTimeId = Animator.StringToHash("AirTime");
    private static readonly int DashingId = Animator.StringToHash("Dashing");
    private static readonly int DeadId = Animator.StringToHash("Dead");
    private static readonly int VictoryId = Animator.StringToHash("Victory");
    private static readonly int HitId = Animator.StringToHash("Hit");

    private Animator _animator;
    private PlayerMovement _movement;
    private float _airTimer;
    private float _airPose;
    private bool _finished; // muerto o victoria: ya no se actualiza el resto

    void Awake()
    {
        _movement = GetComponent<PlayerMovement>();
        _animator = GetComponentInChildren<Animator>();
        _airPose = airApexPose;
    }

    void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameLost += HandleLost;
            GameManager.Instance.OnGameWon += HandleWon;
        }
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameLost -= HandleLost;
            GameManager.Instance.OnGameWon -= HandleWon;
        }
    }

    void Update()
    {
        if (_animator == null || _finished) return;

        float dt = Time.deltaTime;

        // Suelo con un pequeño margen de gracia
        if (_movement.IsGrounded) _airTimer = 0f;
        else _airTimer += dt;
        bool grounded = _airTimer <= coyoteTime;

        float speed = _movement.HorizontalSpeed;
        _animator.SetFloat(SpeedId, speed, speedDamping, dt);
        _animator.SetFloat(MoveAnimSpeedId, Mathf.Clamp(speed / Mathf.Max(0.1f, runAnimBaseSpeed), 1f, maxRunAnimSpeed));
        _animator.SetBool(GroundedId, grounded);
        _animator.SetBool(DashingId, _movement.IsDashing);

        // Pose en el aire según la velocidad vertical (subiendo → despegue → cima → cayendo)
        float up = _movement.UpwardSpeed;
        float targetPose = up >= 0f
            ? Mathf.Lerp(airApexPose, airTakeoffPose, Mathf.Clamp01(up / Mathf.Max(0.1f, risingSpeedReference)))
            : Mathf.Lerp(airApexPose, airFallPose, Mathf.Clamp01(-up / Mathf.Max(0.1f, fallingSpeedReference)));
        _airPose = Mathf.MoveTowards(_airPose, targetPose, airPoseResponse * dt);
        _animator.SetFloat(AirTimeId, _airPose);
    }

    /// <summary>Reproduce la animación de recibir un golpe (pinchos).</summary>
    public void PlayHit()
    {
        if (_animator != null && !_finished)
            _animator.SetTrigger(HitId);
    }

    private void HandleLost()
    {
        _finished = true;
        if (_animator != null) _animator.SetBool(DeadId, true);
    }

    private void HandleWon()
    {
        _finished = true;
        if (_animator != null) _animator.SetBool(VictoryId, true);
    }
}
