using UnityEngine;

/// <summary>
/// Sonidos del jugador que dependen de su estado: pisadas al caminar y golpe al aterrizar.
/// (El salto, el dash y el cambio de gravedad suenan directamente desde PlayerMovement.)
/// GameAudio lo añade solo al jugador en cada escena.
/// </summary>
public class PlayerAudio : MonoBehaviour
{
    [Header("Pisadas")]
    [Tooltip("Metros que recorre el jugador entre una pisada y la siguiente.")]
    public float strideLength = 2.2f;
    [Tooltip("Velocidad horizontal mínima para que suenen pisadas.")]
    public float minStepSpeed = 1.5f;

    [Header("Aterrizaje")]
    [Tooltip("Tiempo mínimo en el aire para que suene el aterrizaje (evita sonidos al bajar escalones).")]
    public float minAirTime = 0.15f;
    [Tooltip("Velocidad de caída que da el volumen máximo del aterrizaje.")]
    public float hardLandingSpeed = 24f;

    private PlayerMovement _movement;
    private bool _wasGrounded;
    private float _airTime;
    private float _fallSpeed;
    private float _stride;

    void Awake()
    {
        _movement = GetComponent<PlayerMovement>();
        _stride = strideLength * 0.5f;
    }

    void Update()
    {
        if (_movement == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return; // juego en pausa

        if (!_movement.IsGrounded)
        {
            _airTime += dt;
            // UpwardSpeed es negativa al caer hacia el suelo (o hacia el techo con la gravedad invertida)
            _fallSpeed = Mathf.Max(_fallSpeed, -_movement.UpwardSpeed);
            _wasGrounded = false;
            return;
        }

        if (!_wasGrounded)
        {
            if (_airTime >= minAirTime && _fallSpeed > 2f)
            {
                float impact = Mathf.Clamp01((_fallSpeed - 2f) / Mathf.Max(1f, hardLandingSpeed - 2f));
                GameAudio.Play(GameAudio.Sfx.Land, 0.35f + 0.65f * impact);
            }
            _stride = strideLength * 0.5f;
        }
        _wasGrounded = true;
        _airTime = 0f;
        _fallSpeed = 0f;

        bool walking = _movement.CanMove && !_movement.IsDashing && _movement.HorizontalSpeed > minStepSpeed;
        if (!walking)
        {
            _stride = strideLength * 0.5f;
            return;
        }

        _stride += _movement.HorizontalSpeed * dt;
        if (_stride >= strideLength)
        {
            _stride -= strideLength;
            GameAudio.Play(GameAudio.Sfx.Footstep, Random.Range(0.8f, 1f), Random.Range(0.92f, 1.08f));
        }
    }
}
