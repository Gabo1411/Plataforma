using UnityEngine;
using System.Collections;

/// <summary>
/// Plataforma que tiembla y cae cuando el jugador la pisa.
/// Después de un tiempo, vuelve a su posición original.
/// 
/// USO: Agregar este componente SOLO a las plataformas que quieres que se caigan.
/// Las plataformas sin este script se quedan estáticas normalmente.
/// 
/// DETECCIÓN: PlayerMovement llama a TriggerFall() cuando el CharacterController
/// pisa esta plataforma (vía OnControllerColliderHit).
/// </summary>
public class FallingPlatform : MonoBehaviour
{
    /// <summary>Hacia dónde cae la plataforma.</summary>
    public enum FallDirection
    {
        [Tooltip("Cae alejándose del lado donde está el jugador: hacia abajo con gravedad normal, hacia arriba con la gravedad invertida.")]
        Auto,
        Down,
        Up
    }

    [Header("Temblor")]
    [Tooltip("Duración del temblor antes de caer (segundos).")]
    public float shakeDelay = 1f;
    [Tooltip("Intensidad del temblor.")]
    public float shakeIntensity = 0.1f;
    [Tooltip("Velocidad del temblor.")]
    public float shakeSpeed = 50f;

    [Header("Caída")]
    [Tooltip("Velocidad a la que cae la plataforma.")]
    public float fallSpeed = 12f;
    [Tooltip("Segundos que tarda en desaparecer tras empezar a caer.")]
    public float fallDuration = 1.5f;
    [Tooltip("Auto: cae hacia abajo si pisas con gravedad normal y hacia arriba si estás en el techo con la gravedad invertida.")]
    public FallDirection fallDirection = FallDirection.Auto;

    [Header("Reaparición")]
    [Tooltip("Segundos hasta que la plataforma vuelve a aparecer.")]
    public float respawnTime = 4f;
    [Tooltip("Duración de la animación al reaparecer, en segundos. 0 = aparece de golpe.")]
    public float appearDuration = 0.6f;
    [Tooltip("Cuánto sube desde abajo la plataforma al reaparecer.")]
    public float appearRiseDistance = 2f;
    [Tooltip("Giro (grados, en Y) con el que reaparece y se asienta. 0 = sin giro.")]
    public float appearSpin = 90f;
    [Tooltip("Rebote al crecer: 0 = sin rebote, 1.7 = rebote normal, más = más exagerado.")]
    public float appearOvershoot = 1.7f;

    private Vector3 _originalPosition;
    private Vector3 _originalScale;
    private Vector3 _fallVector = Vector3.down; // dirección de caída de la secuencia en curso
    private Quaternion _originalRotation;
    private float _initialShakeIntensity;
    private bool _isTriggered;
    private Collider _collider;
    private Renderer[] _renderers;
    private FloatingEarth _earth;   // aspecto de tierra flotante (si la plataforma lo tiene)

    // La inicialización va en Awake (y no en Start) porque Start no se ejecuta si el componente
    // está desactivado, y entonces la plataforma "se teletransportaba" al origen al ser pisada.
    void Awake()
    {
        _initialShakeIntensity = shakeIntensity;
        _originalPosition = transform.position;
        _originalRotation = transform.rotation;
        _originalScale = transform.localScale;
        _collider = GetComponent<Collider>();
        _renderers = GetComponentsInChildren<Renderer>();
        _earth = GetComponent<FloatingEarth>();
    }

    /// <summary>
    /// Llamado por PlayerMovement cuando el jugador pisa esta plataforma.
    /// Inicia la secuencia de temblor → caída → reaparición.
    /// </summary>
    /// <param name="playerGravityInverted">True si el jugador pisa con la gravedad invertida (para la dirección Auto).</param>
    public void TriggerFall(bool playerGravityInverted = false)
    {
        // Con el componente desactivado la plataforma es una plataforma normal: no cae
        if (!isActiveAndEnabled) return;
        if (_isTriggered) return;

        switch (fallDirection)
        {
            case FallDirection.Down: _fallVector = Vector3.down; break;
            case FallDirection.Up: _fallVector = Vector3.up; break;
            default: _fallVector = playerGravityInverted ? Vector3.up : Vector3.down; break;
        }

        _isTriggered = true;
        StartCoroutine(FallSequence());
    }

    private IEnumerator FallSequence()
    {
        // === FASE 1: TEMBLOR ===
        float currentIntensity = _initialShakeIntensity;
        float shakeElapsed = 0f;

        while (shakeElapsed < shakeDelay)
        {
            // Temblor lateral usando seno para un movimiento natural
            float offsetX = Mathf.Sin(Time.time * shakeSpeed) * currentIntensity;
            float offsetZ = Mathf.Cos(Time.time * shakeSpeed * 0.8f) * currentIntensity * 0.5f;
            transform.position = _originalPosition + new Vector3(offsetX, 0f, offsetZ);

            shakeElapsed += Time.deltaTime;

            // Aumentar la intensidad progresivamente (más urgencia)
            currentIntensity = Mathf.Lerp(_initialShakeIntensity, _initialShakeIntensity * 3f, shakeElapsed / shakeDelay);

            yield return null;
        }

        // Volver a la posición exacta antes de caer
        transform.position = _originalPosition;

        // === FASE 2: CAÍDA ===
        // Desactivar el collider para que el jugador no se quede pegado
        if (_collider != null)
            _collider.enabled = false;

        float fallElapsed = 0f;
        Vector3 fallStartPos = _originalPosition;

        while (fallElapsed < fallDuration)
        {
            // Caer con aceleración (simular gravedad)
            float fallDistance = 0.5f * fallSpeed * fallElapsed * fallElapsed;
            transform.position = fallStartPos + _fallVector * fallDistance;

            // Rotar ligeramente mientras cae para efecto visual
            transform.Rotate(Vector3.forward, 30f * Time.deltaTime, Space.World);

            fallElapsed += Time.deltaTime;
            yield return null;
        }

        // === FASE 3: DESAPARECER ===
        SetVisible(false);

        // === FASE 4: ESPERAR Y REAPARECER ===
        yield return new WaitForSeconds(respawnTime);

        // Restaurar posición, rotación y estado
        if (appearDuration > 0f)
        {
            yield return AppearSequence();
        }
        else
        {
            transform.position = _originalPosition;
            transform.rotation = _originalRotation;
            transform.localScale = _originalScale;
            if (_collider != null)
                _collider.enabled = true;
            SetVisible(true);
        }

        _isTriggered = false;
    }

    /// <summary>
    /// Animación de aparición: la plataforma crece desde cero con rebote,
    /// sube desde abajo y gira hasta asentarse. El collider se activa a mitad
    /// de la animación para que no se pueda pisar mientras aún es diminuta.
    /// </summary>
    private IEnumerator AppearSequence()
    {
        transform.localScale = Vector3.zero;
        // Reaparece desde el lado hacia el que cayó
        Vector3 appearOffset = _fallVector * appearRiseDistance;
        transform.position = _originalPosition + appearOffset;
        transform.rotation = Quaternion.AngleAxis(-appearSpin, Vector3.up) * _originalRotation;
        SetVisible(true);

        bool colliderOn = false;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / appearDuration;
            float p = Mathf.Clamp01(t);

            float grow = EaseOutBack(p, appearOvershoot);
            float rise = 1f - Mathf.Pow(1f - p, 3f); // se frena al llegar

            transform.localScale = _originalScale * grow;
            transform.position = Vector3.LerpUnclamped(_originalPosition + appearOffset, _originalPosition, rise);
            transform.rotation = Quaternion.AngleAxis(-appearSpin * (1f - rise), Vector3.up) * _originalRotation;

            if (!colliderOn && p >= 0.5f)
            {
                colliderOn = true;
                if (_collider != null) _collider.enabled = true;
            }

            yield return null;
        }

        transform.position = _originalPosition;
        transform.rotation = _originalRotation;
        transform.localScale = _originalScale;
        if (_collider != null) _collider.enabled = true;
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        t -= 1f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in _renderers)
        {
            r.enabled = visible;
        }

        if (_earth != null) _earth.SetVisible(visible);
    }
}
