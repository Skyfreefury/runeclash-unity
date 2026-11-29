using UnityEngine;
using UnityEngine.InputSystem;

/// Entrada de teclado y ratón (ERS RF-10 a RF-13).
public class PlayerHeroInput : HeroInput
{
    const int ChoiceKeys = 3;

    InputActionMap map;
    InputAction move, attack, skill, quick, extra, forge, dodge;
    readonly InputAction[] choiceKeys = new InputAction[ChoiceKeys];
    Camera cam;

    void Awake()
    {
        cam = Camera.main;
        map = new InputActionMap("Hero");
        move = map.AddAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        attack = map.AddAction("Attack", InputActionType.Button, "<Mouse>/leftButton");
        skill = map.AddAction("Skill", InputActionType.Button, "<Mouse>/rightButton");
        quick = map.AddAction("Quick", InputActionType.Button, "<Keyboard>/q");
        extra = map.AddAction("Extra", InputActionType.Button, "<Keyboard>/e");
        forge = map.AddAction("Forge", InputActionType.Button, "<Keyboard>/b");
        dodge = map.AddAction("Dodge", InputActionType.Button, "<Keyboard>/space");
        dodge.AddBinding("<Keyboard>/leftShift");
        // 1, 2 y 3 eligen mejora al subir de nivel. La clase solo se elige en la sala de espera.
        for (int i = 0; i < ChoiceKeys; i++)
            choiceKeys[i] = map.AddAction($"Choice{i + 1}", InputActionType.Button, $"<Keyboard>/{i + 1}");
    }

    void OnEnable() => map.Enable();
    void OnDisable() => map.Disable();
    void OnDestroy() => map.Dispose();

    public override void Tick(HeroController hero)
    {
        Vector2 m = move.ReadValue<Vector2>();
        Move = m.sqrMagnitude > 1f ? m.normalized : m;
        if (cam != null && Mouse.current != null)
            AimWorld = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        AttackHeld = attack.IsPressed();
        SkillPressed = skill.WasPressedThisFrame();
        QuickPressed = quick.WasPressedThisFrame();
        ExtraPressed = extra.WasPressedThisFrame();
        ForgePressed = forge.WasPressedThisFrame();
        DodgePressed = dodge.WasPressedThisFrame();
        ClassPressed = -1;
        ChoicePressed = -1;
        if (hero.HasChoice)
            for (int i = 0; i < ChoiceKeys; i++)
                if (choiceKeys[i].WasPressedThisFrame()) ChoicePressed = i;
    }
}
