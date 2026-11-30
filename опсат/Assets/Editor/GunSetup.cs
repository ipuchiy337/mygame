using System.Collections.Generic;
using System.IO;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Разовая настройка сцен под новую стрельбу. Повторный запуск ничего не ломает.
//  - убирает перекат (компонент PlayerRoll) с игроков;
//  - поднимает точку, куда смотрит камера, чтобы прицел в центре экрана смотрел вперёд, а не под ноги;
//  - добавляет в меню апгрейдов кнопки «Клин» и «Прочность»;
//  - создаёт материалы эффектов в Resources/GunFx.
// batchmode: Unity.exe -batchmode -quit -projectPath <проект> -executeMethod GunSetup.Batch
public static class GunSetup
{
    static readonly string[] Scenes = { "Assets/Scenes/GeneratedMap.unity", "Assets/Scenes/SampleScene.unity" };
    const float AimLookHeight = 4.8f;   // было 2 — центр экрана упирался в землю в 3 м от игрока
    const float RowScale = 0.8f;        // 7 кнопок вместо 5 — ряд чуть меньше

    static readonly List<string> errors = new List<string>();

    [MenuItem("Tools/Оружие/Настроить стрельбу (обе сцены)")]
    public static void Run()
    {
        errors.Clear();
        MakeMaterials();
        foreach (var path in Scenes)
        {
            if (!File.Exists(path)) continue;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            SetupScene(path);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Check(path);
        }
        AssetDatabase.SaveAssets();
        Debug.Log(errors.Count == 0 ? "GUNSETUP PASS" : "GUNSETUP FAIL\n" + string.Join("\n", errors));
    }

    public static void Batch()
    {
        try { Run(); EditorApplication.Exit(errors.Count == 0 ? 0 : 1); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void SetupScene(string path)
    {
        // 1. Перекат
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            if (mb != null && mb.GetType().Name == "PlayerRoll")
            {
                Debug.Log($"[{path}] удалён PlayerRoll с {mb.name}");
                Object.DestroyImmediate(mb);
            }

        // 2. Камера
        foreach (var comp in Object.FindObjectsByType<CinemachineRotationComposer>(FindObjectsInactive.Include))
        {
            if (comp.GetComponent<CinemachineOrbitalFollow>() == null) continue;
            if (comp.TargetOffset.y >= AimLookHeight - 0.01f) continue;
            comp.TargetOffset = new Vector3(comp.TargetOffset.x, AimLookHeight, comp.TargetOffset.z);
            EditorUtility.SetDirty(comp);
            Debug.Log($"[{path}] камера {comp.name}: TargetOffset.y = {AimLookHeight}");
        }

        // 3. Пушки: старый поворот (5) был рассчитан на автонаведение — к прицелу пушка должна успевать
        foreach (var gun in Object.FindObjectsByType<GunWithTracer>(FindObjectsInactive.Include))
            if (gun.rotateSpeed < 15f) { gun.rotateSpeed = 20f; EditorUtility.SetDirty(gun); }

        // 4. Кнопки апгрейдов
        var ug = Object.FindAnyObjectByType<UpgradeGun>(FindObjectsInactive.Include);
        var um = Object.FindAnyObjectByType<UpgradeUIManager>(FindObjectsInactive.Include);
        if (ug == null || um == null || ug.rangeBtn == null) { errors.Add($"[{path}] нет UpgradeGun/UpgradeUIManager"); return; }

        if (ug.jamBtn == null)
        {
            var jam = CloneRow(ug, um, "jam", "jam-", ug.Jam);
            ug.jamBtn = jam.ugBtn; ug.jamPriceText = jam.price; um.gunJamBtn = jam.umBtn; um.gunJamBg = jam.bg;
        }
        if (ug.durabilityBtn == null)
        {
            var dur = CloneRow(ug, um, "durability", "durability+", ug.Durability);
            ug.durabilityBtn = dur.ugBtn; ug.durabilityPriceText = dur.price; um.gunDurabilityBtn = dur.umBtn; um.gunDurabilityBg = dur.bg;
        }
        EditorUtility.SetDirty(ug);
        EditorUtility.SetDirty(um);

        // Раскладка: 7 рядов с тем же началом и шагом, но в масштабе RowScale.
        var rows = new[] { ug.damageBtn, ug.fireBtn, ug.magazBtn, ug.tochBtn, ug.rangeBtn, ug.jamBtn, ug.durabilityBtn };
        var r0 = (RectTransform)rows[0].transform;
        float step = (((RectTransform)rows[4].transform).anchoredPosition.y - r0.anchoredPosition.y) / 4f;
        if (r0.localScale.x > RowScale + 0.01f)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                var rt = (RectTransform)rows[i].transform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, r0.anchoredPosition.y + step * RowScale * i);
                rt.localScale = Vector3.one * RowScale;
                EditorUtility.SetDirty(rt);
            }
        }
    }

    struct Row { public Button ugBtn, umBtn; public Text price; public GameObject bg; }

    static Row CloneRow(UpgradeGun ug, UpgradeUIManager um, string name, string label, UnityAction action)
    {
        Transform src = ug.rangeBtn.transform;
        var clone = Object.Instantiate(src.gameObject, src.parent);
        clone.name = name;
        Transform c = clone.transform;

        Transform Map(Component original) =>
            original == null ? null : c.Find(AnimationUtility.CalculateTransformPath(original.transform, src)) ?? c;

        var row = new Row
        {
            ugBtn = clone.GetComponent<Button>(),
            umBtn = Map(um.gunRangeBtn)?.GetComponent<Button>(),
            price = Map(ug.rangePriceText)?.GetComponent<Text>(),
            bg = um.gunRangeBg != null ? Map(um.gunRangeBg.transform).gameObject : null
        };

        // Подпись: все тексты ряда, кроме цены.
        foreach (var t in clone.GetComponentsInChildren<Text>(true))
            if (t != row.price) { t.text = label; EditorUtility.SetDirty(t); }

        // Клик: там, где у оригинала был вызов Range — теперь новый метод.
        bool wired = false;
        var srcButtons = src.GetComponentsInChildren<Button>(true);
        foreach (var sb in srcButtons)
        {
            if (sb.onClick.GetPersistentEventCount() == 0) continue;
            var cb = c.Find(AnimationUtility.CalculateTransformPath(sb.transform, src))?.GetComponent<Button>() ?? row.ugBtn;
            for (int i = cb.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(cb.onClick, i);
            UnityEventTools.AddPersistentListener(cb.onClick, action);
            EditorUtility.SetDirty(cb);
            wired = true;
        }
        if (!wired && row.ugBtn != null) { UnityEventTools.AddPersistentListener(row.ugBtn.onClick, action); EditorUtility.SetDirty(row.ugBtn); }

        if (row.bg != null) row.bg.SetActive(false);
        Debug.Log($"добавлена кнопка апгрейда {name}");
        return row;
    }

    static void MakeMaterials()
    {
        const string dir = "Assets/Resources/GunFx";
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Resources", "GunFx");
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) { errors.Add("нет шейдера URP Particles/Unlit"); return; }
        foreach (var (file, additive) in new[] { ("FxAdd", true), ("FxAlpha", false) })
        {
            string p = $"{dir}/{file}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(p) != null) continue;
            var m = new Material(shader);
            GunFx.SetupParticleMat(m, additive);
            AssetDatabase.CreateAsset(m, p);
        }
    }

    // Самопроверка после настройки.
    static void Check(string path)
    {
        void Need(bool ok, string what) { if (!ok) errors.Add($"[{path}] {what}"); }

        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            Need(mb == null || mb.GetType().Name != "PlayerRoll", "остался PlayerRoll");

        var ug = Object.FindAnyObjectByType<UpgradeGun>(FindObjectsInactive.Include);
        var um = Object.FindAnyObjectByType<UpgradeUIManager>(FindObjectsInactive.Include);
        Need(ug != null && ug.jamBtn != null && ug.durabilityBtn != null, "UpgradeGun: нет кнопок jam/durability");
        Need(ug != null && ug.jamPriceText != null && ug.durabilityPriceText != null, "UpgradeGun: нет цен jam/durability");
        Need(um != null && um.gunJamBtn != null && um.gunDurabilityBtn != null, "UpgradeUIManager: нет кнопок");
        Need(um != null && um.gunJamBg != null && um.gunDurabilityBg != null, "UpgradeUIManager: нет подсветок");
        if (ug != null && ug.jamBtn != null)
        {
            bool jamWired = false, durWired = false;
            foreach (var b in ug.jamBtn.GetComponentsInChildren<Button>(true))
                for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++) jamWired |= b.onClick.GetPersistentMethodName(i) == "Jam";
            foreach (var b in ug.durabilityBtn.GetComponentsInChildren<Button>(true))
                for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++) durWired |= b.onClick.GetPersistentMethodName(i) == "Durability";
            Need(jamWired && durWired, "клик кнопок jam/durability не подключён");
        }

        bool cam = false;
        foreach (var comp in Object.FindObjectsByType<CinemachineRotationComposer>(FindObjectsInactive.Include))
            if (comp.GetComponent<CinemachineOrbitalFollow>() != null) cam |= comp.TargetOffset.y >= AimLookHeight - 0.01f;
        Need(cam, "камера: TargetOffset не поднят");

        Need(Resources.Load<Material>("GunFx/FxAdd") != null && Resources.Load<Material>("GunFx/FxAlpha") != null, "нет материалов GunFx");

        // Разброс: ни одна пуля не выходит за конус.
        for (int i = 0; i < 2000; i++)
        {
            Vector3 d = Random.onUnitSphere;
            float a = Random.Range(0f, 20f);
            Need(Vector3.Angle(d, GunWithTracer.ApplySpread(d, a)) <= a + 0.01f, "ApplySpread вышел за конус");
            if (errors.Count > 20) return;
        }
    }
}
