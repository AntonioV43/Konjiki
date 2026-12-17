using System.Collections.Generic;
using UnityEngine;

public class WeaponInventory : MonoBehaviour
{
    [SerializeField] private WeaponController weaponController;
    [SerializeField] private List<WeaponSO> weapons = new List<WeaponSO>();
    private int currentIndex;

    private void Start()
    {
        if (weaponController != null && weapons.Count > 0)
            weaponController.EquipWeapon(weapons[0]);
    }

    private void Update()
    {
        if (weapons.Count <= 1 || weaponController == null) return;

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll > 0f) SwitchWeapon(currentIndex + 1);
        else if (scroll < 0f) SwitchWeapon(currentIndex - 1);

        if (Input.GetKeyDown(KeyCode.Alpha1) && weapons.Count >= 1) SwitchWeapon(0);
        if (Input.GetKeyDown(KeyCode.Alpha2) && weapons.Count >= 2) SwitchWeapon(1);
        if (Input.GetKeyDown(KeyCode.Alpha3) && weapons.Count >= 3) SwitchWeapon(2);
    }

    public void AddWeapon(WeaponSO newWeapon, bool equipImmediately = true)
    {
        if (newWeapon == null) return;
        weapons.Add(newWeapon);

        if (equipImmediately && weaponController != null)
        {
            currentIndex = weapons.Count - 1;
            weaponController.EquipWeapon(newWeapon);
        }
    }

    private void SwitchWeapon(int index)
    {
        currentIndex = (index + weapons.Count) % weapons.Count;
        weaponController.EquipWeapon(weapons[currentIndex]);
    }
}