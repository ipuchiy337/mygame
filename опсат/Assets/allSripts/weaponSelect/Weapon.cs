using UnityEngine;
using UnityEngine.UI;

public enum WeaponRarity
{
    Common,
    Rare,
    Epic,
    Legendary
}

// Оружие в магазине: цена, иконки и уровни апгрейдов. Сами статы и шаг апгрейда — на GunWithTracer (поле gun).
public class Weapon : MonoBehaviour
{
    public int weaponID;
    public WeaponRarity rarity;
    public int price;
    public Sprite icon;
    public Sprite rare;
    public float _firerate;
    public float _magaz;
    public float _damage;
    public float _toch;
    public float _range;

    public GunWithTracer gun;

    [Header("Апгрейды")]
    [Tooltip("Максимальный уровень каждого апгрейда")]
    public int maxLevel = 5;

    [Header("Базовая цена апгрейда (уровень 1)")]
    public int baseDamagePrice = 100;
    public int baseFireRatePrice = 150;
    public int baseMagazPrice = 120;
    public int baseTochPrice = 80;
    public int baseRangePrice = 100;
    public int baseJamPrice = 100;
    public int baseDurabilityPrice = 120;
    public int base2xPrice = 500;

    [Tooltip("Во сколько раз дорожает каждый следующий уровень")]
    public float priceMultiplier = 1.5f;

    int dmgLvl, fireLvl, magLvl, tochLvl, rangeLvl, jamLvl, durLvl, x2Lvl;

    int Price(int basePrice, int lvl) => Mathf.RoundToInt(basePrice * Mathf.Pow(priceMultiplier, lvl));

    public int GetDamagePrice() => Price(baseDamagePrice, dmgLvl);
    public int GetFireRatePrice() => Price(baseFireRatePrice, fireLvl);
    public int GetMagazPrice() => Price(baseMagazPrice, magLvl);
    public int GetTochPrice() => Price(baseTochPrice, tochLvl);
    public int GetRangePrice() => Price(baseRangePrice, rangeLvl);
    public int GetJamPrice() => Price(baseJamPrice, jamLvl);
    public int GetDurabilityPrice() => Price(baseDurabilityPrice, durLvl);
    public int Get2xPrice() => Price(base2xPrice, x2Lvl);

    public int GetDamageLvl() => dmgLvl;
    public int GetFireRateLvl() => fireLvl;
    public int GetMagazLvl() => magLvl;
    public int GetTochLvl() => tochLvl;
    public int GetRangeLvl() => rangeLvl;
    public int GetJamLvl() => jamLvl;
    public int GetDurabilityLvl() => durLvl;
    public int Get2xLvl() => x2Lvl;

    public bool CanAddDamage() => dmgLvl < maxLevel;
    public bool CanAddFireRate() => fireLvl < maxLevel;
    public bool CanAddMagaz() => magLvl < maxLevel;
    public bool CanAddToch() => tochLvl < maxLevel && gun.spreadAngle > 0f;
    public bool CanAddRange() => rangeLvl < maxLevel;
    public bool CanAddJam() => jamLvl < maxLevel && gun.jamChance > 0f;
    public bool CanAddDurability() => durLvl < maxLevel;
    public bool CanAdd2x() => x2Lvl < 1;

    public void AddDamagePassive() { if (CanAddDamage()) { gun.AddDamagePassive(); dmgLvl++; } }
    public void AddFireRatePassive() { if (CanAddFireRate()) { gun.AddFireRatePassive(); fireLvl++; } }
    public void AddMagazPassive() { if (CanAddMagaz()) { gun.AddMagazPassive(); magLvl++; } }
    public void AddTochnostPassive() { if (CanAddToch()) { gun.AddTochnostPassive(); tochLvl++; } }
    public void AddRangePassive() { if (CanAddRange()) { gun.AddRangePassive(); rangeLvl++; } }
    public void AddJamPassive() { if (CanAddJam()) { gun.AddJamPassive(); jamLvl++; } }
    public void AddDurabilityPassive() { if (CanAddDurability()) { gun.AddDurabilityPassive(); durLvl++; } }
    public void Add2xPassive() { if (CanAdd2x()) { gun.Add2xPassive(); x2Lvl++; } }

    // Пушка сломалась — апгрейды пропадают вместе с ней.
    public void ResetLevels() => dmgLvl = fireLvl = magLvl = tochLvl = rangeLvl = jamLvl = durLvl = x2Lvl = 0;
}
