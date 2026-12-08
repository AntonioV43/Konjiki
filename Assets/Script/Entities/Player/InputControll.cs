using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput))]
public class InputControll : MonoBehaviour
{
    [Header("Input Values")]
    public Vector2 move;
    public Vector2 look;
    public bool isUsingGamepad;
    public bool attackHeld;
    public bool attackBuffered;
    public bool dashPressed;

    private PlayerInput playerInput;
    private InputAction attackAction;
    private InputAction lookAction;

    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();
    }

    private void Start()
    {
        CacheActions();
    }

    private void CacheActions()
    {
        if (playerInput == null || playerInput.actions == null) return;

        if (attackAction == null)
            attackAction = playerInput.actions.FindAction("Attack");

        if (lookAction == null)
            lookAction = playerInput.actions.FindAction("Look");
    }

    private void Update()
    {
        CacheActions();

        // Sinkronisasi status tombol attack setiap frame
        attackHeld = attackAction != null && attackAction.IsPressed();

        // Baca nilai Look (Right Stick / Pointer Delta / Hatswitch)
        if (lookAction != null)
            look = lookAction.ReadValue<Vector2>();

        UpdateActiveDevice();
    }

    private void UpdateActiveDevice()
    {
        // Beralih ke mode Gamepad jika analog kiri/kanan controller digerakkan
        if (Gamepad.current != null)
        {
            bool stickMoved = Gamepad.current.rightStick.ReadValue().sqrMagnitude > 0.04f ||
                              Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.04f;
            if (stickMoved)
            {
                isUsingGamepad = true;
                return;
            }
        }

        // Beralih kembali ke mode Mouse jika mouse digerakkan
        if (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 0.5f)
        {
            isUsingGamepad = false;
        }
    }

    private void OnDisable()
    {
        move = Vector2.zero;
        look = Vector2.zero;
        attackHeld = false;
        attackBuffered = false;
        dashPressed = false;
    }

    private void OnMove(InputValue value)
    {
        move = value.Get<Vector2>();
    }

    private void OnLook(InputValue value)
    {
        look = value.Get<Vector2>();
    }

    private void OnAttack(InputValue value)
    {
        if (value.isPressed)
            attackBuffered = true;
    }

    private void OnDash(InputValue value)
    {
        if (value.isPressed)
            dashPressed = true;
    }

    public void ResetInputs()
    {
        move = Vector2.zero;
        look = Vector2.zero;
        attackHeld = false;
        attackBuffered = false;
        dashPressed = false;
    }

}