using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UI_GameOver : MonoBehaviour
{
    public static UI_GameOver Instance { get; private set; }

    [Header("Panel & Buttons")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Scene Settings")]
    [Tooltip("Nama scene Main Menu sesuai di Build Settings")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private bool isGameOver = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (retryButton != null)
            retryButton.onClick.AddListener(OnRetryClicked);

        if (mainMenuButton != null)
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
    }

    private void OnEnable()
    {
        StartCoroutine(SubscribeWhenReady());
    }

    private IEnumerator SubscribeWhenReady()
    {
        yield return new WaitUntil(() => StatManager.Instance != null);
        StatManager.Instance.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (StatManager.Instance != null)
            StatManager.Instance.OnDeath -= HandleDeath;
    }

    private void Update()
    {
        if (!isGameOver) return;

        // Kembalikan fokus jika hilang saat pemain memakai D-Pad / Left Stick
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
        {
            if (HasGamepadNavigationInput())
                SetGamepadFocus(retryButton);
        }
    }

    private void HandleDeath(IStatOwner owner)
    {
        if (owner is PlayerController)
            ShowGameOver();
    }

    public void ShowGameOver()
    {
        if (isGameOver) return;
        isGameOver = true;

        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        SetGamepadFocus(retryButton);
    }

    public void OnRetryClicked()
    {
        Time.timeScale = 1f;
        isGameOver = false;

        Scene currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.name);
    }

    public void OnMainMenuClicked()
    {
        Time.timeScale = 1f;
        isGameOver = false;

        if (string.IsNullOrWhiteSpace(mainMenuSceneName))
        {
            Debug.LogError("[GameOverUI] Nama scene Main Menu belum diisi!");
            return;
        }

        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void SetGamepadFocus(Selectable target)
    {
        if (target == null) return;
        StartCoroutine(SelectNextFrame(target));
    }

    private IEnumerator SelectNextFrame(Selectable target)
    {
        // Gunakan WaitForSecondsRealtime karena Time.timeScale sedang 0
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
}