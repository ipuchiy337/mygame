using UnityEngine;
using UnityEngine.UI;

// Прицел в центре экрана + прочность + надписи о клине/поломке. Строится кодом, ничего настраивать на сцене не нужно.
public class GunHud : MonoBehaviour
{
    static GunHud inst;
    static GunHud I
    {
        get
        {
            if (inst == null) inst = new GameObject("GunHud").AddComponent<GunHud>();
            return inst;
        }
    }

    RectTransform cross;
    Image[] bars = new Image[4];
    Image dot;
    Image[] hitMarks = new Image[4];
    Image durBack, durFill;
    Text status, bigMessage;
    float hitTime, bloom, messageTime, gap;
    const float SpreadScale = 0.5f;

    static readonly Color White = new Color(1f, 1f, 1f, 0.9f);
    static readonly Color Red = new Color(1f, 0.25f, 0.2f, 0.95f);

    // Вызывается активной пушкой каждый кадр.
    public static void Draw(GunWithTracer gun) => I.DrawGun(gun);
    public static void Hit() { I.hitTime = 0.12f; }
    public static void Kick(float amount) { I.bloom = Mathf.Min(I.bloom + amount, 14f); }
    public static void Message(string text, Color color, float seconds)
    {
        var h = I;
        h.bigMessage.text = text;
        h.bigMessage.color = color;
        h.messageTime = seconds;
    }

    int drawnFrame = -1;

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        cross = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
        cross.SetParent(transform, false);
        for (int i = 0; i < 4; i++)
        {
            bars[i] = MakeImage(cross, i % 2 == 0 ? new Vector2(2, 9) : new Vector2(9, 2), White);
            hitMarks[i] = MakeImage(cross, new Vector2(2, 9), White);
            hitMarks[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45 + 90 * i);
        }
        dot = MakeImage(cross, new Vector2(2, 2), White);

        durBack = MakeImage(cross, new Vector2(48, 4), new Color(0f, 0f, 0f, 0.55f));
        durBack.rectTransform.anchoredPosition = new Vector2(0, -40);
        durFill = MakeImage(durBack.rectTransform, new Vector2(46, 2), Color.green);
        durFill.rectTransform.anchorMin = durFill.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        durFill.rectTransform.pivot = new Vector2(0f, 0.5f);
        durFill.rectTransform.anchoredPosition = new Vector2(1, 0);

        status = MakeText(cross, 20, new Vector2(0, -62));
        bigMessage = MakeText(transform, 44, new Vector2(0, -160));
    }

    void OnDestroy() { if (inst == this) inst = null; }

    void DrawGun(GunWithTracer gun)
    {
        drawnFrame = Time.frameCount;
        bool show = AimCursor.Aiming;
        cross.gameObject.SetActive(show);
        if (!show) return;

        // Зазор прицела = текущий разброс пушки (растёт при стрельбе) + короткий толчок на выстрел.
        // shortcut: масштаб SpreadScale < 1 — прицел компактнее реального конуса; для честного размера поставить 1.
        float fov = Camera.main != null ? Camera.main.fieldOfView : 60f;
        float px = Mathf.Tan(gun.CurrentSpread * Mathf.Deg2Rad) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 540f * SpreadScale;
        float target = Mathf.Clamp(px, 3f, 70f) + bloom;
        gap = gap <= 0f ? target : Mathf.Lerp(gap, target, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime));
        Color col = gun.IsJammed ? Red : White;
        bars[0].rectTransform.anchoredPosition = new Vector2(0, gap + 4.5f);
        bars[1].rectTransform.anchoredPosition = new Vector2(gap + 4.5f, 0);
        bars[2].rectTransform.anchoredPosition = new Vector2(0, -gap - 4.5f);
        bars[3].rectTransform.anchoredPosition = new Vector2(-gap - 4.5f, 0);
        foreach (var b in bars) b.color = col;
        dot.color = col;

        bool hit = hitTime > 0f;
        for (int i = 0; i < 4; i++)
        {
            hitMarks[i].enabled = hit;
            float a = (45 + 90 * i) * Mathf.Deg2Rad;
            hitMarks[i].rectTransform.anchoredPosition = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * 9f;
        }

        float d = gun.maxDurability > 0f ? Mathf.Clamp01(gun.durability / gun.maxDurability) : 1f;
        durFill.rectTransform.sizeDelta = new Vector2(46f * d, 2f);
        durFill.color = Color.Lerp(new Color(1f, 0.2f, 0.15f), new Color(0.4f, 1f, 0.35f), d);

        status.text = gun.IsJammed ? $"ЗАКЛИНИЛО  {gun.JamTimeLeft:0.0}" : "";
        status.color = Red;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        hitTime -= dt;
        bloom = Mathf.MoveTowards(bloom, 0f, 40f * dt);
        if (drawnFrame != Time.frameCount) cross.gameObject.SetActive(false);   // нет активной пушки

        if (messageTime > 0f)
        {
            messageTime -= dt;
            var c = bigMessage.color; c.a = Mathf.Clamp01(messageTime / 0.5f); bigMessage.color = c;
            if (messageTime <= 0f) bigMessage.text = "";
        }
    }

    static Image MakeImage(Transform parent, Vector2 size, Color c)
    {
        var img = new GameObject("img", typeof(RectTransform)).AddComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.sizeDelta = size;
        img.color = c;
        img.raycastTarget = false;
        var o = img.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.6f);
        o.effectDistance = new Vector2(1f, -1f);
        return img;
    }

    static Text MakeText(Transform parent, int size, Vector2 pos)
    {
        var t = new GameObject("text", typeof(RectTransform)).AddComponent<Text>();
        t.rectTransform.SetParent(parent, false);
        t.rectTransform.sizeDelta = new Vector2(900, 80);
        t.rectTransform.anchoredPosition = pos;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.8f);
        o.effectDistance = new Vector2(2f, -2f);
        return t;
    }
}
