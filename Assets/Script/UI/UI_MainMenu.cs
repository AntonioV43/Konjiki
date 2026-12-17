using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UI_MainMenu : MonoBehaviour
{
    [Header("Scene Settings")]
    [Tooltip("Nama scene gameplay utama (harus sama persis dengan yang ada di Build Settings)")]
    [SerializeField] private string gameplaySceneName = "Main";

    [Header("Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Main Menu Buttons")]
    [SerializeField] private Button startGameButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitGameButton;

    [Header("Settings Panel Controls")]
    [Tooltip("Tombol atau slider pertama yang disorot saat Settings dibuka (misal: Close / Back Button)")]
    [SerializeField] private Selectable firstSettingsSelected;
    [SerializeField] private Button closeSettingsButton;

    private void Start()
    {
        // Pastikan waktu berjalan normal (antisipasi jika kembali dari Pause Menu)
        Time.timeScale = 1f;

        // Pastikan kursor mouse terlihat dan bebas digerakkan
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // Daftarkan event klik tombol
        if (startGameButton != null)
            startGameButton.onClick.AddListener(OnStartGameClicked);

        if (settingsButton != null)
            settingsButton.onClick.AddListener(OnOpenSettingsClicked);

        if (quitGameButton != null)
            quitGameButton.onClick.AddListener(OnQuitGameClicked);

        if (closeSettingsButton != null)
            closeSettingsButton.onClick.AddListener(OnCloseSettingsClicked);

        // Set kondisi awal panel
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        SetGamepadFocus(startGameButton);
    }

    private void Update()
    {
        // Kembalikan fokus jika hilang akibat gerakan mouse lalu pemain menekan D-Pad / Left Stick
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
        {
            if (HasGamepadNavigationInput())
            {
                Selectable fallback = (settingsPanel != null && settingsPanel.activeSelf)
                    ? firstSettingsSelected
                    : startGameButton;

                SetGamepadFocus(fallback);
            }
        }

        // Tekan tombol Cancel (B / Circle / Esc) untuk menutup panel Settings
        if (settingsPanel != null && settingsPanel.activeSelf && IsCancelPressed())
        {
            OnCloseSettingsClicked();
        }
    }

    public void OnStartGameClicked()
    {
        if (string.IsNullOrWhiteSpace(gameplaySceneName))
        {
            Debug.LogError("[MainMenuUI] Nama scene gameplay belum diisi!");
            return;
        }

        SceneManager.LoadScene("BOOTSTRAP");
    }

    public void OnOpenSettingsClicked()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);

        SetGamepadFocus(firstSettingsSelected != null ? firstSettingsSelected : closeSettingsButton);
    }

    public void OnCloseSettingsClicked()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);

        SetGamepadFocus(settingsButton != null ? settingsButton : startGameButton);
    }

    public void OnQuitGameClicked()
    {
        Debug.Log("[MainMenuUI] Keluar dari game...");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetGamepadFocus(Selectable target)
    {
        if (target == null) return;
        StartCoroutine(SelectNextFrame(target));
    }

    private IEnumerator SelectNextFrame(Selectable target)
    {
        yield return null;

        if (EventSystem.current != null && target != null && target.gameObject.activeInHierarchy)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target.gameObject);
        }
    }

    private bool HasGamepadNavigationInput()
    {
        if (Gamepad.current == null) return false;

        return Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.1f ||
               Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.2f;
    }

    private bool IsCancelPressed()
    {
        bool gamepadCancel = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
        bool keyboardCancel = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        return gamepadCancel || keyboardCancel;
    }
}