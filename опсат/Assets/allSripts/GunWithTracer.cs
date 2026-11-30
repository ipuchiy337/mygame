using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Пушка висит над игроком и смотрит туда, куда смотрит прицел (центр экрана).
// ЛКМ (или правый курок геймпада) — огонь, зажатие — очередь. Выстрел мгновенный (луч), виден трассер.
// Статы настраиваются в инспекторе: дальность, урон, скорострельность, разброс, шанс клина, прочность.
public class GunWithTracer : MonoBehaviour
{
    // Пушка, которая сейчас в руках (для HUD).
    public static GunWithTracer Active { get; private set; }

    [Header("Ссылки")]
    public Transform muzzlePoint;
    public ParticleSystem muzzleFlash;
    public Player player;
    public Transform gunPivot;
    [Tooltip("Скорость поворота пушки к прицелу")]
    public float rotateSpeed = 20f;

    [Header("Гильзы")]
    public GameObject shellPrefab;
    public Transform shellEjectPoint;
    public float shellForce = 3f;
    public float shellTorque = 5f;

    [Header("Статы")]
    [Tooltip("Дальность выстрела, м")]
    [FormerlySerializedAs("autoShootDistance")]
    public float shootRange = 15f;
    [Tooltip("Урон за попадание")]
    public float damage = 25f;
    [Tooltip("Скорострельность: секунд между выстрелами (меньше = быстрее)")]
    public float fireRate = 0.2f;
    [Tooltip("Разброс: максимальное отклонение пули от прицела, градусы")]
    public float spreadAngle = 5f;
    [Tooltip("На сколько градусов растёт разброс за каждый выстрел подряд")]
    public float spreadPerShot = 1f;
    [Tooltip("Максимум, на который разброс может вырасти от стрельбы, градусы")]
    public float maxSpreadBloom = 5f;
    [Tooltip("Как быстро разброс возвращается к базовому, градусов в секунду")]
    public float spreadRecovery = 8f;
    [Tooltip("Шанс клина на каждый выстрел, %")]
    [Range(0f, 100f)] public float jamChance = 2f;
    [Tooltip("Сколько секунд пушка не стреляет после клина")]
    public float jamDuration = 5f;
    [Tooltip("Максимальная прочность. На нуле пушка ломается и пропадает")]
    public float maxDurability = 300f;
    [Tooltip("Сколько прочности тратит один выстрел")]
    public float durabilityPerShot = 1f;
    [Tooltip("Текущая прочность (в игре)")]
    public float durability = -1f;
    public float bullets;
    public float Magaz;
    [Tooltip("Время перезарядки, сек")]
    public float reloadTime = 2f;

    [Header("Эффекты")]
    public Color tracerColor = new Color(1f, 0.8f, 0.45f);
    [Tooltip("Цвет металла для обломков при поломке")]
    public Color metalColor = new Color(0.35f, 0.35f, 0.38f);
    [Tooltip("Отдача: насколько пушка дёргается вверх, градусы")]
    public float recoilKick = 6f;

    [Header("Рикошет (пассивка)")]
    public LayerMask enemyMask;
    public int currentRicochets = 0;
    public float currentRicochetChance = 0f;
    public float ricochetSearchRadius = 15f;

    [Header("Шаг апгрейда за уровень")]
    public float addDamage;
    [Tooltip("На сколько секунд уменьшается пауза между выстрелами")]
    public float addFirerate;
    public float addMagaz;
    [Tooltip("На сколько градусов уменьшается разброс")]
    public float addTochnost = 1f;
    [Tooltip("На сколько метров растёт дальность")]
    public float addRange = 1f;
    [Tooltip("На сколько % уменьшается шанс клина")]
    public float addJam = 0.5f;
    [Tooltip("На сколько растёт максимальная прочность")]
    public float addDurability = 50f;
    public float add2x;

    [Header("Счётчики апгрейдов (для UI)")]
    public float maxFireRate;
    public float maxDamaged;
    public float maxMagaz;
    public float maxTochnost;
    public float maxRange;
    public float max2x;

    [Header("UI")]
    public Text Bullets;
    public Text _admg, _afir, _amag, _atohnost, _arange, _a2x;
    public GameObject UImag, UIfireRate, UIdmg, UItochnost, UIrange, UI2x;
    public GameObject amoInf;
    public GameObject activka2x;

    [Header("Info")]
    public int GunID;
    public string GunName;
    public Sprite Icon;
    public GameObject dropPrefab;

    public AudioSource shootSound;
    public AudioClip shootClip;

    public bool IsJammed => Time.time < jammedUntil;
    public float JamTimeLeft => Mathf.Max(0f, jammedUntil - Time.time);
    // Текущий разброс с учётом стрельбы — им стреляем и его показывает прицел.
    public float CurrentSpread => spreadAngle + spreadBloom;
    float spreadBloom;

    float nextFireTime;
    float jammedUntil;
    float nextJamSmoke;
    float lastShotTime = -100f;
    bool isReloading;
    Vector3 aimPoint;
    Stats baseStats;
    bool baseSaved;

    struct Stats { public float range, damage, fireRate, spread, jam, maxDur, magaz; }

    static readonly RaycastHit[] hitBuf = new RaycastHit[32];

    void Awake()
    {
        SaveBase();
        if (durability < 0f) durability = maxDurability;
        if (player == null) player = GetComponentInParent<Player>();
    }

    void OnEnable()
    {
        if (muzzlePoint != null) Active = this;
    }

    void OnDisable()
    {
        if (Active == this) Active = null;
        CancelInvoke(nameof(reload));
        isReloading = false;
    }

    void Update()
    {
        if (muzzlePoint == null) return;

        if (Bullets != null) Bullets.text = bullets.ToString();

        if (bullets <= 0 && !isReloading)
        {
            isReloading = true;
            Invoke(nameof(reload), reloadTime);
        }

        spreadBloom = Mathf.MoveTowards(spreadBloom, 0f, spreadRecovery * Time.deltaTime);
        UpdateAim();
        RotateGun();
        UpdateJam();
        if (WantsFire()) TryShoot();

        if (amoInf != null) amoInf.SetActive(Time.time - lastShotTime < 5f || isReloading);
        UpdateUI();
        GunHud.Draw(this);
    }

    // ---------------------------------------------------------------- прицел

    void UpdateAim()
    {
        Vector3 near = gunPivot != null ? gunPivot.position : transform.position;
        if (!AimCursor.TryGetAimRay(near, out Ray ray))
        {
            aimPoint = muzzlePoint.position + transform.forward * shootRange;
            return;
        }
        aimPoint = Cast(ray.origin, ray.direction, 500f, out RaycastHit hit) ? hit.point : ray.GetPoint(500f);
    }

    void RotateGun()
    {
        Transform pivot = gunPivot != null ? gunPivot : transform;
        Vector3 dir = aimPoint - pivot.position;
        if (dir.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(dir);
        pivot.rotation = Quaternion.Slerp(pivot.rotation, target, 1f - Mathf.Exp(-rotateSpeed * Time.deltaTime));

        if (IsJammed)   // пушку трясёт, пока заклинило
            pivot.rotation *= Quaternion.Euler(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), Random.Range(-3f, 3f));
    }

    static bool WantsFire()
    {
        if (!AimCursor.Aiming) return false;
        var mouse = Mouse.current;
        var pad = Gamepad.current;
        return (mouse != null && mouse.leftButton.isPressed) || (pad != null && pad.rightTrigger.isPressed);
    }

    // ---------------------------------------------------------------- стрельба

    void TryShoot()
    {
        if (Time.time < nextFireTime) return;
        if (IsJammed) return;
        if (bullets < 1) return;

        nextFireTime = Time.time + fireRate;

        if (Random.value * 100f < jamChance)
        {
            jammedUntil = Time.time + jamDuration;
            GunFx.Jam(muzzlePoint.position, muzzlePoint.forward);
            GunHud.Message("КЛИН!", new Color(1f, 0.45f, 0.2f), 1.2f);
            return;
        }

        Shoot();

        durability -= durabilityPerShot;
        if (durability <= 0f) BreakGun();
    }

    void Shoot()
    {
        bullets--;
        lastShotTime = Time.time;

        Vector3 origin = muzzlePoint.position;
        Vector3 dir = ApplySpread((aimPoint - origin).normalized, CurrentSpread);
        spreadBloom = Mathf.Min(spreadBloom + spreadPerShot, maxSpreadBloom);

        if (muzzleFlash != null) muzzleFlash.Play();
        GunFx.MuzzleFlash(origin, dir, tracerColor);
        if (shootSound != null && shootClip != null) shootSound.PlayOneShot(shootClip);
        EjectShell();

        Transform pivot = gunPivot != null ? gunPivot : transform;
        pivot.rotation *= Quaternion.Euler(-recoilKick, Random.Range(-recoilKick, recoilKick) * 0.3f, 0f);
        GunHud.Kick(4f);

        Vector3 end = origin + dir * shootRange;
        if (Cast(origin, dir, shootRange, out RaycastHit hit))
        {
            end = hit.point;
            Health hp = hit.collider.CompareTag("Zombie") ? hit.collider.GetComponentInParent<Health>() : null;
            if (hp != null)
            {
                GunFx.ImpactFlesh(hit.point, dir);
                GunHud.Hit();
                Ricochet(hp, hit.point, damage);
                hp.TakeDamage(damage);
            }
            else
            {
                GunFx.ImpactWorld(hit.point, hit.normal);
            }
        }
        GunFx.Shot(origin, end, tracerColor);
    }

    // Пассивка рикошета: пуля перескакивает на ближайшего зомби с половиной урона.
    void Ricochet(Health first, Vector3 from, float dmg)
    {
        Health last = first;
        for (int i = 0; i < currentRicochets; i++)
        {
            if (Random.value > Mathf.Clamp01(currentRicochetChance)) return;
            dmg *= 0.5f;
            Health next = null;
            float best = float.MaxValue;
            foreach (var c in Physics.OverlapSphere(from, ricochetSearchRadius, enemyMask))
            {
                if (!c.CompareTag("Zombie")) continue;
                var h = c.GetComponentInParent<Health>();
                if (h == null || h == last || h == first || h.hp <= 0) continue;
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < best) { best = d; next = h; }
            }
            if (next == null) return;
            Vector3 to = next.transform.position + Vector3.up;
            GunFx.Shot(from, to, tracerColor);
            GunFx.ImpactFlesh(to, (to - from).normalized);
            next.TakeDamage(dmg);
            from = to;
            last = next;
        }
    }

    // Ближайшее попадание, кроме самого игрока и триггеров.
    bool Cast(Vector3 origin, Vector3 dir, float dist, out RaycastHit best)
    {
        best = default;
        int n = Physics.RaycastNonAlloc(origin, dir, hitBuf, dist, ~0, QueryTriggerInteraction.Ignore);
        float bestD = float.MaxValue;
        Transform self = player != null ? player.transform : transform.root;
        for (int i = 0; i < n; i++)
        {
            if (hitBuf[i].transform.IsChildOf(self)) continue;
            if (hitBuf[i].distance < bestD) { bestD = hitBuf[i].distance; best = hitBuf[i]; }
        }
        return bestD < float.MaxValue;
    }

    // Равномерно по кругу внутри конуса spread градусов.
    public static Vector3 ApplySpread(Vector3 direction, float angle)
    {
        if (angle <= 0f) return direction;
        Vector2 r = Random.insideUnitCircle * Mathf.Tan(angle * Mathf.Deg2Rad);
        Vector3 right = Vector3.Cross(Vector3.up, direction);
        if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
        right.Normalize();
        Vector3 up = Vector3.Cross(direction, right);
        return (direction + right * r.x + up * r.y).normalized;
    }

    void EjectShell()
    {
        if (shellPrefab == null || shellEjectPoint == null) return;
        GameObject shell = Instantiate(shellPrefab, shellEjectPoint.position, shellEjectPoint.rotation);
        Rigidbody rb = shell.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = (shellEjectPoint.right + shellEjectPoint.up * 0.5f) * shellForce;
            rb.angularVelocity = Random.insideUnitSphere * shellTorque;
        }
        Destroy(shell, 5f);
    }

    // ---------------------------------------------------------------- клин и поломка

    void UpdateJam()
    {
        if (!IsJammed || Time.time < nextJamSmoke) return;
        nextJamSmoke = Time.time + 0.12f;
        GunFx.JamSmoke(muzzlePoint.position);
    }

    void BreakGun()
    {
        Vector3 pos = gunPivot != null ? gunPivot.position : transform.position;
        GunFx.Break(pos, metalColor);
        GunHud.Message("ОРУЖИЕ СЛОМАНО", new Color(1f, 0.3f, 0.2f), 2.5f);

        ResetToBase();   // если купят снова — будет новая пушка без апгрейдов
        var wm = FindAnyObjectByType<WeaponManager>();
        if (wm != null) wm.BreakWeapon(this);
        else gameObject.SetActive(false);
    }

    void SaveBase()
    {
        if (baseSaved) return;
        baseSaved = true;
        baseStats = new Stats { range = shootRange, damage = damage, fireRate = fireRate, spread = spreadAngle, jam = jamChance, maxDur = maxDurability, magaz = Magaz };
    }

    public void ResetToBase()
    {
        shootRange = baseStats.range; damage = baseStats.damage; fireRate = baseStats.fireRate;
        spreadAngle = baseStats.spread; jamChance = baseStats.jam; maxDurability = baseStats.maxDur;
        Magaz = baseStats.magaz;
        durability = maxDurability;
        bullets = Magaz;
        jammedUntil = 0f;
        spreadBloom = 0f;
        maxDamaged = maxFireRate = maxMagaz = maxTochnost = maxRange = max2x = 0f;
        if (activka2x) activka2x.SetActive(false);

        if (WeaponShopManager.Instance != null)
        {
            var w = WeaponShopManager.Instance.allWeapons.Find(x => x != null && x.gun == this);
            if (w != null) w.ResetLevels();
        }
    }

    public void reload()
    {
        bullets = Magaz;
        isReloading = false;
    }

    // ---------------------------------------------------------------- UI и апгрейды

    void UpdateUI()
    {
        if (_admg) _admg.text = maxDamaged > 1 ? maxDamaged.ToString() : "";
        if (_afir) _afir.text = maxFireRate > 1 ? maxFireRate.ToString() : "";
        if (_amag) _amag.text = maxMagaz > 1 ? maxMagaz.ToString() : "";
        if (_atohnost) _atohnost.text = maxTochnost > 1 ? maxTochnost.ToString() : "";
        if (_arange) _arange.text = maxRange > 1 ? maxRange.ToString() : "";
        if (_a2x) _a2x.text = max2x > 1 ? max2x.ToString() : "";

        if (UI2x) UI2x.SetActive(max2x > 0);
        if (UIdmg) UIdmg.SetActive(maxDamaged >= 1);
        if (UIfireRate) UIfireRate.SetActive(maxFireRate >= 1);
        if (UImag) UImag.SetActive(maxMagaz >= 1);
        if (UIrange) UIrange.SetActive(maxRange >= 1);
        if (UItochnost) UItochnost.SetActive(maxTochnost >= 1);
    }

    public void AddDamagePassive() { damage += addDamage; maxDamaged++; }
    public void AddFireRatePassive() { fireRate = Mathf.Max(0.03f, fireRate - addFirerate); maxFireRate++; }
    public void AddMagazPassive() { Magaz += addMagaz; bullets = Magaz; maxMagaz++; }
    public void AddTochnostPassive() { spreadAngle = Mathf.Max(0f, spreadAngle - addTochnost); maxTochnost++; }
    public void AddRangePassive() { shootRange += addRange; maxRange++; }
    public void AddJamPassive() { jamChance = Mathf.Max(0f, jamChance - addJam); }
    public void AddDurabilityPassive() { maxDurability += addDurability; durability += addDurability; }
    public void Add2xPassive() { max2x++; if (activka2x) activka2x.SetActive(true); }
}
