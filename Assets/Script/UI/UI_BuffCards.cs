using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UI_BuffCards : MonoBehaviour, IUIController
{
    [System.Serializable]
    public struct CardSlot
    {
        public TMP_Text nameText;
        public TMP_Text descriptionText;
        public Image iconImage;
        public Button cardButton;
    }

    /// <summary>Dipanggil setelah player memilih buff dan UI sudah ditutup.</summary>
    public static event System.Action OnBuffSelected;

    [SerializeField] private CardSlot[] cardSlots;
    [SerializeField] private List<BuffData> allAvailableBuffs;

    private Button firstSelectableButton;

    public void Show()
    {
        gameObject.SetActive(true);
        GameManager.Instance.PauseGame(true);
        InputManager.Instance.EnableUIInput();

        GenerateRandomBuffs();
        StartCoroutine(SelectFirstCardNextFrame());
    }

    public void Hide()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        gameObject.SetActive(false);
        GameManager.Instance.PauseGame(false);
        InputManager.Instance.EnableGameplayInput();
    }

    private void Update()
    {
        // Jika fokus hilang karena mouse lalu pemain menekan D-Pad / Left Stick, kembalikan fokus ke kartu
        if (EventSystem.current == null || firstSelectableButton == null) return;

        if (EventSystem.current.currentSelectedGameObject == null && HasGamepadNavigationInput())
        {
            EventSystem.current.SetSelectedGameObject(firstSelectableButton.gameObject);
        }
    }

    private bool HasGamepadNavigationInput()
    {
        if (Gamepad.current == null) return false;

        return Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.1f ||
               Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.2f;
    }

    private IEnumerator SelectFirstCardNextFrame()
    {
        // Tunggu 1 frame (unscaled) agar layout & state aktif tombol selesai diinisialisasi
        yield return null;

        if (EventSystem.current != null && firstSelectableButton != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(firstSelectableButton.gameObject);
        }
    }

    private void GenerateRandomBuffs()
    {
        List<BuffData> pool = new List<BuffData>(allAvailableBuffs);
        firstSelectableButton = null;

        for (int i = 0; i < cardSlots.Length; i++)
        {
            if (pool.Count == 0)
            {
                if (cardSlots[i].cardButton != null)
                    cardSlots[i].cardButton.gameObject.SetActive(false);
                continue;
            }

            if (cardSlots[i].cardButton != null)
                cardSlots[i].cardButton.gameObject.SetActive(true);

            int randomIndex = Random.Range(0, pool.Count);
            BuffData selectedBuff = pool[randomIndex];
            pool.RemoveAt(randomIndex);

            if (cardSlots[i].nameText)
                cardSlots[i].nameText.text = selectedBuff.buffName;

            if (cardSlots[i].descriptionText)
                cardSlots[i].descriptionText.text = selectedBuff.description;

            if (cardSlots[i].iconImage && selectedBuff.icon)
                cardSlots[i].iconImage.sprite = selectedBuff.icon;

            cardSlots[i].cardButton.onClick.RemoveAllListeners();
            cardSlots[i].cardButton.onClick.AddListener(() => OnSelectBuff(selectedBuff));

            if (firstSelectableButton == null && cardSlots[i].cardButton.interactable)
                firstSelectableButton = cardSlots[i].cardButton;
        }
    }

    public void OnSelectBuff(BuffData selectedBuff)
    {
        ApplyBuffToPlayer(selectedBuff);
        UIManager.Instance.Close(UIType.BuffCards);

        OnBuffSelected?.Invoke();
    }

    private void ApplyBuffToPlayer(BuffData buff)
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;

        switch (buff.buffType)
        {
            case BuffType.StatBuff:
                ApplyStatBuff(player, buff);
                break;

            case BuffType.SpecialBuff:
                // Logika untuk buff khusus
                break;

            case BuffType.DrawBackBuff:
                // Logika buff efek samping
                break;
        }
    }

    private void ApplyStatBuff(PlayerController player, BuffData buff)
    {
        switch (buff.statType)
        {
            case StatType.MaxHP:
                player.Stats.MaxHP += buff.statValue;
                StatManager.Instance.Heal(player, buff.statValue);
                break;

            case StatType.Heal:
                StatManager.Instance.Heal(player, buff.statValue);
                break;

            case StatType.AttackDamage:
                player.Stats.Attack += buff.statValue;
                break;

            case StatType.Defense:
                player.Stats.Defense += buff.statValue;
                break;

            case StatType.MoveSpeed:
                float speedToAdd = buff.floatValue > 0 ? buff.floatValue : buff.statValue;
                player.moveSpeed += speedToAdd;
                break;
        }
    }
}