using UnityEngine;
using UnityEngine.InputSystem;

/// Oculta el cursor del sistema y dibuja una mira de pixel art en su lugar.
/// Corre después de la cámara para no ir un fotograma por detrás.
[DefaultExecutionOrder(100)]
public class Crosshair : MonoBehaviour
{
    Camera cam;
    SpriteRenderer sprite;

    void Awake()
    {
        cam = Camera.main;
        sprite = GetComponent<SpriteRenderer>();
    }

    void OnDisable() => Cursor.visible = true;

    void LateUpdate()
    {
        // En menús y sala se ve el cursor normal; en partida, la mira.
        bool playing = HeroController.Local != null && MatchManager.Instance != null && MatchManager.Instance.Playing;
        Cursor.visible = !playing;
        if (sprite != null) sprite.enabled = playing;
        if (!playing || cam == null || Mouse.current == null) return;
        Vector3 world = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        transform.position = new Vector3(world.x, world.y, 0f);
    }
}
