using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInputManager))]
public class PlayerMovement : MonoBehaviour
{
    /// <summary>
    /// Controla si el jugador puede moverse. Usado por PlayerHealth durante respawn/muerte.
    /// </summary>
    public bool CanMove { get; set; } = true;

    // Propiedades de solo lectura para otros sistemas (partículas, audio, etc.)
    public bool IsGrounded => _isGrounded;
    public bool IsDashing => _isDashing;
    /// <summary>Progreso de recarga del dash: 0 = recién usado, 1 = listo para usar.</summary>
    public float DashReadiness => dashCooldown <= 0f ? 1f : 1f - Mathf.Clamp01(_dashCooldownTimer / dashCooldown);
    /// <summary>Progreso de la espera entre cambios de gravedad: 0 = recién cambiada, 1 = lista para cambiar de nuevo.</summary>
    public float GravityReadiness => gravityFlipCooldown <= 0f ? 1f : 1f - Mathf.Clamp01(_flipCooldownTimer / gravityFlipCooldown);
    /// <summary>True mientras la gravedad está invertida (el jugador "camina" por el techo).</summary>
    public bool IsGravityInverted => _gravityInverted;
    /// <summary>Velocidad vertical respecto a "arriba" del personaje: positiva al alejarse del suelo (sea suelo o techo).</summary>
    public float UpwardSpeed => _velocity.y * GravitySign;
    public float HorizontalSpeed => _controller != null ?
        new Vector3(_controller.velocity.x, 0f, _controller.velocity.z).magnitude : 0f;

    [Header("Movement")]
    public float maxSpeed = 8f;
    public float acceleration = 15f;
    public float deceleration = 20f;
    public float rotationSpeed = 15f;

    [Header("Jumping")]
    public float maxJumpHeight = 3.5f;
    public float minJumpHeight = 1f;
    public float timeToJumpApex = 0.4f;
    
    [Header("Dash")]
    [Tooltip("Velocidad del dash.")]
    public float dashSpeed = 20f;
    [Tooltip("Duración del dash en segundos.")]
    public float dashDuration = 0.25f;
    [Tooltip("Tiempo de espera entre dashes en segundos.")]
    public float dashCooldown = 1f;

    [Header("Knockback")]
    [Tooltip("Duración del estado de knockback donde el jugador no puede moverse.")]
    public float knockbackDuration = 0.3f;

    [Header("Physics")]
    public float gravityMultiplier = 1.5f; // Para caer más rápido que al subir
    [Tooltip("Velocidad máxima de caída (hacia abajo, o hacia arriba con gravedad invertida). Más margen para reaccionar y recuperarse.")]
    public float maxFallSpeed = 40f;

    [Header("Poder: Gravedad Invertida")]
    [Tooltip("Tiempo mínimo entre cambios de gravedad (segundos).")]
    public float gravityFlipCooldown = 0.5f;
    [Tooltip("Velocidad con la que el personaje gira al invertir la gravedad.")]
    public float flipRotationSpeed = 10f;
    [Tooltip("Altura mínima sobre la posición inicial hasta la que se puede subir con gravedad invertida antes de perder una vida (cayendo al cielo).")]
    public float ceilingLimit = 30f;
    [Tooltip("Margen por encima de la plataforma MÁS ALTA del nivel antes de perder una vida cayendo hacia arriba. " +
             "El límite real es el mayor entre 'Ceiling Limit' y esto.")]
    public float ceilingMargin = 40f;

    private CharacterController _controller;
    private PlayerInputManager _input;
    private Transform _mainCamera;

    private Vector3 _velocity;
    private float _gravity;
    private float _maxJumpVelocity;
    private float _minJumpVelocity;
    
    // Dash state
    private bool _isDashing;
    private float _dashTimer;
    private float _dashCooldownTimer;
    private Vector3 _dashDirection;

    // Knockback state
    private bool _isKnockedBack;
    private float _knockbackTimer;

    // Estado de gravedad invertida
    private bool _gravityInverted;
    private bool _isGrounded;
    private float _flipCooldownTimer;
    private float _startY;
    private float _ceilingY;
    private PlayerHealth _health;

    // +1 gravedad normal (hacia abajo), -1 invertida (hacia arriba)
    private float GravitySign => _gravityInverted ? -1f : 1f;
    private Vector3 UpDirection => _gravityInverted ? Vector3.down : Vector3.up;

    void Start()
    {
        _controller = GetComponent<CharacterController>();
        _input = GetComponent<PlayerInputManager>();
        _health = GetComponent<PlayerHealth>();
        _startY = transform.position.y;
        _ceilingY = ComputeCeilingY();
        
        if (Camera.main != null)
            _mainCamera = Camera.main.transform;
        else
            Debug.LogWarning("PlayerMovement: No se encontró la cámara principal (tag 'MainCamera').");

        // Fórmulas físicas para saltos consistentes basadas en la altura deseada y tiempo al vértice
        _gravity = -(2 * maxJumpHeight) / Mathf.Pow(timeToJumpApex, 2);
        _maxJumpVelocity = Mathf.Abs(_gravity) * timeToJumpApex;
        _minJumpVelocity = Mathf.Sqrt(2 * Mathf.Abs(_gravity) * minJumpHeight);
    }

    void Update()
    {
        HandleGravityPower();
        HandleGravity();

        if (_isKnockedBack)
        {
            // Durante el knockback, no se acepta input pero la gravedad sigue actuando
            _knockbackTimer -= Time.deltaTime;
            if (_knockbackTimer <= 0f)
                _isKnockedBack = false;
        }
        else if (CanMove)
        {
            HandleDash();

            if (!_isDashing)
            {
                HandleMovement();
                HandleJumping();
            }
        }
        else
        {
            // Si no puede moverse, frenar la velocidad horizontal
            _velocity.x = 0f;
            _velocity.z = 0f;
        }
        
        // Mover el personaje utilizando la velocidad acumulada
        CollisionFlags flags = _controller.Move(_velocity * Time.deltaTime);

        // "Suelo" = contacto por abajo con gravedad normal, o por arriba con gravedad invertida
        _isGrounded = _gravityInverted
            ? (flags & CollisionFlags.Above) != 0
            : (flags & CollisionFlags.Below) != 0;

        AlignToGravity();
        CheckCeilingLimit();
    }

    // ============================================================
    // PODER: GRAVEDAD INVERTIDA
    // ============================================================

    private void HandleGravityPower()
    {
        if (_flipCooldownTimer > 0f)
            _flipCooldownTimer -= Time.deltaTime;

        if (!_input.GravityPowerInputDown) return;
        if (_flipCooldownTimer > 0f || !CanMove || _isKnockedBack) return;
        if (GameManager.Instance == null || !GameManager.Instance.PowerUnlocked) return;

        SetGravityInverted(!_gravityInverted);
    }

    private void SetGravityInverted(bool inverted)
    {
        _gravityInverted = inverted;
        _flipCooldownTimer = gravityFlipCooldown;
        _isGrounded = false;
        // Quitar la velocidad vertical previa para que el cambio sea limpio
        _velocity.y = 0f;
        _isDashing = false;
        GameAudio.Play(inverted ? GameAudio.Sfx.GravityFlipOn : GameAudio.Sfx.GravityFlipOff);
    }

    /// <summary>Gira el personaje (rolido) para que su "arriba" apunte contra la gravedad.</summary>
    private void AlignToGravity()
    {
        Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f) return;

        Quaternion target = Quaternion.LookRotation(flatForward.normalized, UpDirection);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * flipRotationSpeed);
    }

    /// <summary>
    /// Altura a partir de la cual, con gravedad invertida, se considera que el jugador cayó al cielo:
    /// el mayor entre (inicio + ceilingLimit) y (plataforma más alta del nivel + ceilingMargin).
    /// </summary>
    private float ComputeCeilingY()
    {
        float highest = float.MinValue;
        foreach (Collider c in FindObjectsOfType<Collider>())
        {
            if (c.isTrigger || c.transform.IsChildOf(transform)) continue;
            highest = Mathf.Max(highest, c.bounds.max.y);
        }

        float byLevel = highest == float.MinValue ? float.MinValue : highest + ceilingMargin;
        return Mathf.Max(_startY + ceilingLimit, byLevel);
    }

    /// <summary>Con gravedad invertida, evita caer al cielo infinitamente.</summary>
    private void CheckCeilingLimit()
    {
        if (!_gravityInverted) return;
        if (transform.position.y <= _ceilingY) return;

        _gravityInverted = false;
        _velocity.y = 0f;
        if (_health != null)
            _health.TakeLavaHit();
    }

    private void HandleMovement()
    {
        Vector2 input = _input.MovementInput;

        // Calcular dirección relativa a la cámara
        Vector3 targetDirection = Vector3.zero;
        if (_mainCamera != null)
        {
            Vector3 camForward = _mainCamera.forward;
            Vector3 camRight = _mainCamera.right;
            camForward.y = 0;
            camRight.y = 0;
            camForward.Normalize();
            camRight.Normalize();

            targetDirection = camForward * input.y + camRight * input.x;
        }

        if (_isGrounded)
        {
            if (targetDirection.magnitude > 0.1f)
            {
                // Acelerar
                Vector3 currentHorizontalVel = new Vector3(_velocity.x, 0, _velocity.z);
                Vector3 newHorizontalVel = Vector3.Lerp(currentHorizontalVel, targetDirection * maxSpeed, Time.deltaTime * acceleration);
                _velocity.x = newHorizontalVel.x;
                _velocity.z = newHorizontalVel.z;

                // Rotar hacia la dirección de movimiento
                Quaternion targetRotation = Quaternion.LookRotation(targetDirection, UpDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * rotationSpeed);
            }
            else
            {
                // Desacelerar (fricción)
                Vector3 currentHorizontalVel = new Vector3(_velocity.x, 0, _velocity.z);
                Vector3 newHorizontalVel = Vector3.Lerp(currentHorizontalVel, Vector3.zero, Time.deltaTime * deceleration);
                _velocity.x = newHorizontalVel.x;
                _velocity.z = newHorizontalVel.z;
            }
        }
        else
        {
            // Movimiento en el aire (Air Control)
            if (targetDirection.magnitude > 0.1f)
            {
                Vector3 currentHorizontalVel = new Vector3(_velocity.x, 0, _velocity.z);
                // Control en el aire reducido (30% de aceleración normal)
                Vector3 newHorizontalVel = Vector3.Lerp(currentHorizontalVel, targetDirection * maxSpeed, Time.deltaTime * (acceleration * 0.3f));
                _velocity.x = newHorizontalVel.x;
                _velocity.z = newHorizontalVel.z;

                Quaternion targetRotation = Quaternion.LookRotation(targetDirection, UpDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * (rotationSpeed * 0.5f));
            }
        }
    }

    private void HandleDash()
    {
        // Cooldown del dash
        if (_dashCooldownTimer > 0f)
        {
            _dashCooldownTimer -= Time.deltaTime;
        }

        // Iniciar dash con el botón de agacharse (Control/C)
        if (_input.CrouchInput && !_isDashing && _dashCooldownTimer <= 0f)
        {
            _isDashing = true;
            _dashTimer = dashDuration;
            _dashCooldownTimer = dashCooldown;

            // Dirección del dash: hacia donde mira el jugador
            _dashDirection = transform.forward;

            GameAudio.Play(GameAudio.Sfx.Dash);
            Debug.Log("¡Dash!");
        }

        // Ejecutar dash
        if (_isDashing)
        {
            _velocity.x = _dashDirection.x * dashSpeed;
            _velocity.z = _dashDirection.z * dashSpeed;
            // Mantener la Y sin cambios para que la gravedad siga actuando

            _dashTimer -= Time.deltaTime;
            if (_dashTimer <= 0f)
            {
                _isDashing = false;
            }
        }
    }

    private void HandleJumping()
    {
        // Con gravedad invertida, "arriba" (para el jugador) es hacia abajo en el mundo
        float sign = GravitySign;

        if (_isGrounded)
        {
            if (_input.JumpInputDown)
            {
                // Salto Normal
                _velocity.y = _maxJumpVelocity * sign;
                GameAudio.Play(GameAudio.Sfx.Jump);
            }
        }
        else
        {
            // Variable jump height: Si soltamos el botón antes de llegar al punto más alto
            if (_input.JumpInputUp && _velocity.y * sign > _minJumpVelocity)
            {
                _velocity.y = _minJumpVelocity * sign;
            }
        }
    }

    private void HandleGravity()
    {
        // sign = +1 normal, -1 invertida. _velocity.y * sign < 0 significa "cayendo".
        float sign = GravitySign;

        if (_isGrounded && _velocity.y * sign < 0)
        {
            _velocity.y = -2f * sign; // Pequeña fuerza constante para pegarse al suelo (o al techo)
        }

        // Multiplicador de gravedad al caer para un game feel menos "flotante"
        float gravityMultiplierThisFrame = (_velocity.y * sign < 0) ? gravityMultiplier : 1f;
        _velocity.y += _gravity * sign * gravityMultiplierThisFrame * Time.deltaTime;

        // Velocidad terminal: da más tiempo para reaccionar al caer (también hacia arriba)
        if (maxFallSpeed > 0f && _velocity.y * sign < -maxFallSpeed)
            _velocity.y = -maxFallSpeed * sign;
    }

    // ============================================================
    // KNOCKBACK - Llamado por PlayerHealth
    // ============================================================

    /// <summary>
    /// Aplica un impulso de knockback. El jugador pierde control temporalmente.
    /// </summary>
    public void ApplyKnockback(Vector3 direction, float force, float upForce)
    {
        _velocity = direction * force;
        _velocity.y = upForce * GravitySign;
        _isKnockedBack = true;
        _knockbackTimer = knockbackDuration;
        _isDashing = false; // Cancelar dash si estaba en uno
    }

    /// <summary>
    /// Resetea toda la velocidad a cero. Usado al teletransportar al jugador.
    /// </summary>
    public void ResetVelocity()
    {
        _velocity = Vector3.zero;
        _isKnockedBack = false;
        _knockbackTimer = 0f;
        _isDashing = false;

        // Al reaparecer, la gravedad vuelve a la normalidad
        _gravityInverted = false;
        _isGrounded = false;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
    }

    // ============================================================
    // DETECCIÓN DE PLATAFORMAS - CharacterController no genera
    // OnCollisionEnter en otros objetos, así que se detecta desde aquí.
    // ============================================================

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // Si "pisamos" una plataforma que cae: estamos encima con gravedad normal, o
        // debajo (colgando del techo) con la gravedad invertida. No cuenta chocar de lado.
        float groundNormal = _gravityInverted ? -hit.normal.y : hit.normal.y;
        if (groundNormal > 0.5f)
        {
            FallingPlatform platform = hit.collider.GetComponent<FallingPlatform>();
            if (platform != null && platform.enabled)
            {
                platform.TriggerFall(_gravityInverted);
            }
        }
    }
}
