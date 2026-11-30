using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Курсор и прицел. В игре курсор спрятан и захвачен, камера крутится мышью, прицел в центре экрана.
// Ctrl (держать) — временно показать курсор. Сам курсор освобождается на паузе, в магазине, в меню апгрейдов,
// при открытом колесе оружия (Tab) и после смерти игрока.
// Создаётся сам на любой сцене, где есть Player.
public class AimCursor : MonoBehaviour
{
    public static AimCursor Instance { get; private set; }

    // true — игрок целится (курсор захвачен), можно стрелять.
    public static bool Aiming => Instance != null && Instance.locked;

    Player player;
    CinemachineInputAxisController[] cameraInputs;
    bool locked;
    bool initialized;
    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!hooked) { SceneManager.sceneLoaded += (s, m) => Spawn(); hooked = true; }
        Spawn();
    }

    static void Spawn()
    {
        if (Instance != null && Instance.player != null) return;   // старый из выгруженной сцены не считается
        var p = FindAnyObjectByType<Player>();
        if (p == null) return;
        var a = new GameObject("AimCursor").AddComponent<AimCursor>();
        a.player = p;
    }

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        if (cameraInputs == null || cameraInputs.Length == 0)
            cameraInputs = FindObjectsByType<CinemachineInputAxisController>(FindObjectsInactive.Include);

        var kb = Keyboard.current;
        bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
        bool tab = kb != null && kb.tabKey.isPressed;

        bool free = player == null
            || ctrl
            || tab
            || Time.timeScale == 0f
            || (ShopCameraManager.Instance != null && ShopCameraManager.Instance.isOpen)
            || (UpgradeUIManager.Instance != null && UpgradeUIManager.Instance.IsOpen);

        // В редакторе Esc сам отпускает курсор — поэтому ставим состояние каждый кадр, а не только при смене.
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;

        if (initialized && locked == !free) return;
        initialized = true;
        locked = !free;
        foreach (var c in cameraInputs)
            if (c != null) c.enabled = locked;   // с курсором камера стоит на месте
    }

    // Луч из центра экрана. Начинается на уровне игрока, чтобы не цепляться за то, что между камерой и игроком.
    public static bool TryGetAimRay(Vector3 nearPoint, out Ray ray)
    {
        var cam = Camera.main;
        if (cam == null) { ray = default; return false; }
        ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float skip = Mathf.Max(0f, Vector3.Dot(nearPoint - ray.origin, ray.direction));
        ray.origin += ray.direction * skip;
        return true;
    }
}
