using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager : Singleton<InputManager>
{
    [SerializeField] private PlayerInput playerInput;

    // Nama Action Map sesuaikan dengan yang ada di Input Action Asset Anda
    private const string GameplayMap = "Player";
    private const string UIMap = "UI";

    protected override void Awake()
    {
        base.Awake();
        if (playerInput == null)
        {
            playerInput = FindObjectOfType<PlayerInput>();
        }
    }
    
    public void EnableUIInput()
    {
        PlayerInput playerInput = FindFirstObjectByType<PlayerInput>();
        if (playerInput != null)
        {
            if (playerInput.TryGetComponent<InputControll>(out var controll))
                controll.ResetInputs();

            playerInput.SwitchCurrentActionMap("UI");
        }
    }

    public void EnableGameplayInput()
    {
        PlayerInput playerInput = FindFirstObjectByType<PlayerInput>();
        if (playerInput != null)
        {
            playerInput.SwitchCurrentActionMap("Player");

            if (playerInput.TryGetComponent<InputControll>(out var controll))
                controll.ResetInputs();
        }
    }

}