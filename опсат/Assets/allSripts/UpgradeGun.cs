using UnityEngine;
using UnityEngine.UI;

// Панель апгрейда огнестрела: урон, скорострельность, магазин, разброс, дальность, клин, прочность.
public class UpgradeGun : MonoBehaviour
{
    [Header("GunUpgrade")]
    public Button damageBtn;
    public Button fireBtn;
    public Button magazBtn;
    public Button tochBtn;
    public Button rangeBtn;
    public Button jamBtn;
    public Button durabilityBtn;

    public Text damagePriceText;
    public Text firePriceText;
    public Text magazPriceText;
    public Text tochPriceText;
    public Text rangePriceText;
    public Text jamPriceText;
    public Text durabilityPriceText;

    public money moneyManager;
    public PauseManager pause;
    Weapon weapon;

    public GameObject pan;

    public Text text;

    public void Open()
    {
        weapon = WeaponShopManager.Instance.currentWeapon;
        text.text = " ";

        if (weapon == null) return;

        if (moneyManager == null)
        {
            Debug.LogError("moneyManager не назначен в Inspector!");
            gameObject.SetActive(false);
            return;
        }

        UpdateButtons();
    }

    void UpdateButtons()
    {
        UpdateButton(damageBtn, damagePriceText, weapon.CanAddDamage(), weapon.GetDamagePrice());
        UpdateButton(fireBtn, firePriceText, weapon.CanAddFireRate(), weapon.GetFireRatePrice());
        UpdateButton(magazBtn, magazPriceText, weapon.CanAddMagaz(), weapon.GetMagazPrice());
        UpdateButton(tochBtn, tochPriceText, weapon.CanAddToch(), weapon.GetTochPrice());
        UpdateButton(rangeBtn, rangePriceText, weapon.CanAddRange(), weapon.GetRangePrice());
        UpdateButton(jamBtn, jamPriceText, weapon.CanAddJam(), weapon.GetJamPrice());
        UpdateButton(durabilityBtn, durabilityPriceText, weapon.CanAddDurability(), weapon.GetDurabilityPrice());
    }

    void UpdateButton(Button btn, Text priceText, bool canUpgrade, int price)
    {
        if (btn == null) return;

        bool hasEnoughMoney = moneyManager._money >= price;
        btn.interactable = canUpgrade && hasEnoughMoney;

        if (priceText != null)
        {
            if (canUpgrade)
            {
                priceText.text = price + "$";
                priceText.color = hasEnoughMoney ? Color.green : Color.red;
            }
            else
            {
                priceText.text = "MAX";
                priceText.color = Color.red;
            }
        }
    }

    public void RefreshUI()
    {
        weapon = WeaponShopManager.Instance.currentWeapon;
        // Сломанная пушка тоже пропадает отсюда: в руках ничего нет — апгрейдить нечего.
        if (weapon == null || weapon.gun == null || !weapon.gun.gameObject.activeInHierarchy)
        {
            weapon = null;
            text.text = "Огнестрельное отсутствует";
            DisableAll();
            return;
        }
        text.text = " ";
        UpdateButtons();
    }

    void DisableAll()
    {
        foreach (var b in new[] { damageBtn, fireBtn, magazBtn, tochBtn, rangeBtn, jamBtn, durabilityBtn })
            if (b != null) b.interactable = false;
    }

    // Общая покупка: проверка денег и уровня, списание, применение.
    void Buy(System.Func<bool> can, System.Func<int> price, System.Action apply)
    {
        if (weapon == null) return;
        int p = price();
        if (!can() || moneyManager._money < p) return;
        moneyManager._money -= p;
        apply();
        UpdateButtons();
    }

    public void Damage() { if (weapon != null) Buy(weapon.CanAddDamage, weapon.GetDamagePrice, weapon.AddDamagePassive); }
    public void FireRate() { if (weapon != null) Buy(weapon.CanAddFireRate, weapon.GetFireRatePrice, weapon.AddFireRatePassive); }
    public void Magaz() { if (weapon != null) Buy(weapon.CanAddMagaz, weapon.GetMagazPrice, weapon.AddMagazPassive); }
    public void Toch() { if (weapon != null) Buy(weapon.CanAddToch, weapon.GetTochPrice, weapon.AddTochnostPassive); }
    public void Range() { if (weapon != null) Buy(weapon.CanAddRange, weapon.GetRangePrice, weapon.AddRangePassive); }
    public void Jam() { if (weapon != null) Buy(weapon.CanAddJam, weapon.GetJamPrice, weapon.AddJamPassive); }
    public void Durability() { if (weapon != null) Buy(weapon.CanAddDurability, weapon.GetDurabilityPrice, weapon.AddDurabilityPassive); }
}
