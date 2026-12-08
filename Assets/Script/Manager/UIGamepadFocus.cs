using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UIGamepadFocus : MonoBehaviour
{
    [Tooltip("Tombol pertama yang otomatis disorot saat panel UI ini aktif.")]
    [SerializeField] private Selectable firstSelected;

    private void OnEnable()
    {
        StartCoroutine(FocusFirstNextFrame());
    }

    private void Update()
    {
        if (EventSystem.current == null || firstSelected == null) return;

        if (EventSystem.current.currentSelectedGameObject == null && Gamepad.current != null)
        {
            bool moved = Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.1f ||
                         Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.2f;
            if (moved)
                EventSystem.current.SetSelectedGameObject(firstSelected.gameObject);
        }
    }

    private IEnumerator FocusFirstNextFrame()
    {
        yield return null;

        if (EventSystem.current != null && firstSelected != null && firstSelected.gameObject.activeInHierarchy)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(firstSelected.gameObject);
        }
    }
}