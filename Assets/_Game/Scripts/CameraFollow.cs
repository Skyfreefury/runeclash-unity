using UnityEngine;
using UnityEngine.InputSystem;

/// La cámara sigue al héroe y se adelanta hacia donde apunta el ratón, como en los shooters de vista cenital.
/// El adelanto sale de la posición del ratón en pantalla, así no se retroalimenta con el movimiento de la cámara.
public class CameraFollow : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] float maxLead = 2.5f;
    [SerializeField] float smoothing = 10f;
    [SerializeField] float shakeDecay = 0.6f;

    Vector2 position;
    float shake;

    public Transform Target => target;

    void Start()
    {
        if (target != null) position = target.position;
        HeroController.LocalChanged += SetTarget;
    }

    void OnDestroy() => HeroController.LocalChanged -= SetTarget;

    /// Sin héroe propio (menú y sala) la cámara se coloca en el centro del mapa activo.
    public void JumpTo(Vector2 point)
    {
        if (target != null) return;
        position = point;
        transform.position = new Vector3(point.x, point.y, -10f);
    }

    /// Sigue al héroe propio en cuanto aparece en la red.
    public void SetTarget(HeroController hero)
    {
        target = hero != null ? hero.transform : null;
        if (target != null) position = target.position;
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    void LateUpdate()
    {
        if (target == null) return;

        Vector2 lead = Vector2.zero;
        if (Mouse.current != null)
        {
            Vector2 mouse = Mouse.current.position.ReadValue();
            Vector2 offset = new Vector2(mouse.x / Screen.width - 0.5f, mouse.y / Screen.height - 0.5f) * 2f;
            lead = Vector2.ClampMagnitude(offset, 1f) * maxLead;
        }

        Vector2 desired = (Vector2)target.position + lead;
        position = Vector2.Lerp(position, desired, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

        Vector2 jitter = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;
        shake = Mathf.MoveTowards(shake, 0f, shakeDecay * Time.deltaTime);

        transform.position = new Vector3(position.x + jitter.x, position.y + jitter.y, -10f);
    }
}
