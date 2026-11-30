using System.Collections.Generic;
using UnityEngine;

// Эффекты стрельбы: один набор систем частиц на сцену, на выстрел ничего не создаётся.
// Материалы берутся из Resources/GunFx (создаёт Tools/Оружие/Настроить стрельбу).
public class GunFx : MonoBehaviour
{
    static GunFx inst;
    static GunFx I
    {
        get
        {
            if (inst == null) inst = new GameObject("GunFx").AddComponent<GunFx>();
            return inst;
        }
    }

    Material addMat, alphaMat;
    ParticleSystem sparks, glow, smoke, blood, debris;
    Light flashLight;
    float lightTime, lightPeak;

    class Tracer { public LineRenderer core, trail; public Vector3 from, to; public float t, len, speed; }
    readonly List<Tracer> active = new List<Tracer>();
    readonly Stack<Tracer> pool = new Stack<Tracer>();

    void Awake()
    {
        Texture2D dot = MakeDot();
        addMat = MakeMat("GunFx/FxAdd", true, dot);
        alphaMat = MakeMat("GunFx/FxAlpha", false, dot);

        sparks = MakePs("Sparks", addMat, ParticleSystemRenderMode.Stretch, 1.2f, true);
        glow = MakePs("Glow", addMat, ParticleSystemRenderMode.Billboard, 0f, false);
        smoke = MakePs("Smoke", alphaMat, ParticleSystemRenderMode.Billboard, -0.05f, false);
        blood = MakePs("Blood", alphaMat, ParticleSystemRenderMode.Billboard, 1.5f, true);
        debris = MakePs("Debris", alphaMat, ParticleSystemRenderMode.Mesh, 2.2f, true);

        SizeCurve(sparks, 1f, 0.2f);
        SizeCurve(glow, 1f, 0.3f);
        SizeCurve(smoke, 0.5f, 1.6f);
        SizeCurve(blood, 1f, 0.5f);
        FadeOut(sparks); FadeOut(glow); FadeOut(smoke); FadeOut(blood);

        var dr = debris.GetComponent<ParticleSystemRenderer>();
        dr.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var debrisMat = new Material(alphaMat);
        debrisMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
        debrisMat.mainTexture = Texture2D.whiteTexture;
        dr.sharedMaterial = debrisMat;
        var dm = debris.main;
        dm.startRotation3D = true;
        var rot = debris.rotationOverLifetime;
        rot.enabled = true; rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
        rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
        rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

        var lgo = new GameObject("FlashLight");
        lgo.transform.SetParent(transform, false);
        flashLight = lgo.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.range = 6f;
        flashLight.intensity = 0f;
        flashLight.shadows = LightShadows.None;
        flashLight.enabled = false;
    }

    void OnDestroy() { if (inst == this) inst = null; }

    // ---------------------------------------------------------------- публичное API

    // Трассер: яркая «пуля» с хвостом летит от ствола к точке попадания + тонкий след, который быстро гаснет.
    public static void Shot(Vector3 from, Vector3 to, Color color)
    {
        var tr = I.GetTracer();
        tr.from = from; tr.to = to; tr.t = 0f;
        tr.len = Vector3.Distance(from, to);
        tr.speed = 260f;
        tr.core.startColor = new Color(1f, 1f, 1f, 1f);
        tr.core.endColor = new Color(color.r, color.g, color.b, 0f);
        tr.trail.startColor = new Color(color.r, color.g, color.b, 0.35f);
        tr.trail.endColor = new Color(color.r, color.g, color.b, 0.35f);
        tr.trail.SetPosition(0, from);
        tr.trail.SetPosition(1, to);
        tr.core.enabled = tr.trail.enabled = true;
        I.active.Add(tr);
    }

    public static void MuzzleFlash(Vector3 pos, Vector3 dir, Color color)
    {
        var g = I;
        g.EmitGlow(pos, color, 0.55f, 0.05f);
        g.EmitGlow(pos + dir * 0.15f, color, 0.35f, 0.04f);
        g.EmitSparks(pos, dir, 4, 6f, 0.25f, color, 0.15f);
        g.EmitSmoke(pos + dir * 0.1f, 1, new Color(0.7f, 0.7f, 0.7f, 0.25f), 0.25f, 0.6f);
        g.Flash(pos, color, 2.5f, 0.06f);
    }

    // Попадание в стену/землю.
    public static void ImpactWorld(Vector3 pos, Vector3 normal)
    {
        var g = I;
        g.EmitSparks(pos, normal, 8, 7f, 0.6f, new Color(1f, 0.75f, 0.35f), 0.25f);
        g.EmitGlow(pos, new Color(1f, 0.7f, 0.3f), 0.3f, 0.06f);
        g.EmitSmoke(pos + normal * 0.05f, 2, new Color(0.55f, 0.5f, 0.45f, 0.35f), 0.3f, 0.8f);
    }

    // Попадание в зомби.
    public static void ImpactFlesh(Vector3 pos, Vector3 dir)
    {
        var g = I;
        for (int i = 0; i < 7; i++)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = (dir * Random.Range(1f, 3f) + Random.insideUnitSphere * 2f + Vector3.up),
                startSize = Random.Range(0.06f, 0.14f),
                startLifetime = Random.Range(0.3f, 0.55f),
                startColor = new Color(Random.Range(0.35f, 0.55f), 0f, 0f, 0.9f)
            };
            g.blood.Emit(p, 1);
        }
    }

    // Клин: искры и густой дым из затвора.
    public static void Jam(Vector3 pos, Vector3 dir)
    {
        var g = I;
        g.EmitSparks(pos, Vector3.up, 10, 4f, 0.9f, new Color(1f, 0.6f, 0.2f), 0.3f);
        g.EmitGlow(pos, new Color(1f, 0.45f, 0.1f), 0.4f, 0.12f);
        g.EmitSmoke(pos, 5, new Color(0.35f, 0.35f, 0.35f, 0.6f), 0.25f, 1.2f);
        g.Flash(pos, new Color(1f, 0.5f, 0.2f), 1.5f, 0.12f);
    }

    // Пока клин держится — по чуть-чуть дымит.
    public static void JamSmoke(Vector3 pos)
    {
        I.EmitSmoke(pos, 1, new Color(0.3f, 0.3f, 0.3f, 0.45f), 0.18f, 1.4f);
        if (Random.value < 0.25f) I.EmitSparks(pos, Vector3.up, 2, 2f, 0.8f, new Color(1f, 0.55f, 0.2f), 0.12f);
    }

    // Поломка: вспышка, сноп искр, металлические обломки и столб дыма.
    public static void Break(Vector3 pos, Color metal)
    {
        var g = I;
        g.Flash(pos, new Color(1f, 0.6f, 0.25f), 6f, 0.25f);
        g.EmitGlow(pos, new Color(1f, 0.55f, 0.2f), 1.4f, 0.18f);
        g.EmitGlow(pos, Color.white, 0.6f, 0.08f);
        g.EmitSparks(pos, Vector3.up, 45, 9f, 0.15f, new Color(1f, 0.7f, 0.3f), 0.6f);
        g.EmitSmoke(pos, 14, new Color(0.2f, 0.2f, 0.2f, 0.7f), 0.4f, 1.8f);
        for (int i = 0; i < 14; i++)
        {
            float shade = Random.Range(0.6f, 1.1f);
            var p = new ParticleSystem.EmitParams
            {
                position = pos + Random.insideUnitSphere * 0.15f,
                velocity = Random.insideUnitSphere * 4f + Vector3.up * Random.Range(2f, 5f),
                startSize3D = new Vector3(Random.Range(0.04f, 0.14f), Random.Range(0.02f, 0.06f), Random.Range(0.05f, 0.2f)),
                rotation3D = new Vector3(Random.Range(0, 360f), Random.Range(0, 360f), Random.Range(0, 360f)),
                startLifetime = Random.Range(2.5f, 4f),
                startColor = new Color(metal.r * shade, metal.g * shade, metal.b * shade, 1f)
            };
            g.debris.Emit(p, 1);
        }
    }

    // ---------------------------------------------------------------- работа

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var tr = active[i];
            tr.t += dt;
            float head = tr.t * tr.speed;
            float tail = head - 3.5f;   // длина светящегося хвоста, м
            Vector3 dir = tr.len > 0.001f ? (tr.to - tr.from) / tr.len : Vector3.forward;
            tr.core.SetPosition(0, tr.from + dir * Mathf.Clamp(head, 0f, tr.len));
            tr.core.SetPosition(1, tr.from + dir * Mathf.Clamp(tail, 0f, tr.len));

            float trailA = Mathf.Clamp01(1f - tr.t / 0.09f) * 0.35f;
            Color c = tr.trail.startColor; c.a = trailA;
            tr.trail.startColor = tr.trail.endColor = c;

            if (tail >= tr.len && trailA <= 0f)
            {
                tr.core.enabled = tr.trail.enabled = false;
                active.RemoveAt(i);
                pool.Push(tr);
            }
        }

        if (flashLight.enabled)
        {
            lightTime -= dt;
            flashLight.intensity = Mathf.Max(0f, lightPeak * lightTime / 0.06f);
            if (lightTime <= 0f) flashLight.enabled = false;
        }
    }

    Tracer GetTracer()
    {
        if (pool.Count > 0) return pool.Pop();
        var tr = new Tracer
        {
            core = MakeLine("TracerCore", 0.07f, 0.01f),
            trail = MakeLine("TracerTrail", 0.015f, 0.015f)
        };
        return tr;
    }

    LineRenderer MakeLine(string n, float w0, float w1)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = addMat;
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.startWidth = w0;
        lr.endWidth = w1;
        lr.numCapVertices = 2;
        lr.textureMode = LineTextureMode.Stretch;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;
        return lr;
    }

    void Flash(Vector3 pos, Color c, float intensity, float time)
    {
        flashLight.transform.position = pos;
        flashLight.color = c;
        lightPeak = intensity;
        lightTime = time;
        flashLight.intensity = intensity;
        flashLight.enabled = true;
    }

    void EmitGlow(Vector3 pos, Color c, float size, float life)
    {
        glow.Emit(new ParticleSystem.EmitParams
        {
            position = pos, velocity = Vector3.zero, startSize = size, startLifetime = life,
            startColor = c, rotation = Random.Range(0f, 360f)
        }, 1);
    }

    void EmitSparks(Vector3 pos, Vector3 dir, int n, float speed, float spread, Color c, float life)
    {
        for (int i = 0; i < n; i++)
        {
            Vector3 v = (dir + Random.insideUnitSphere * spread).normalized * speed * Random.Range(0.5f, 1f);
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = pos, velocity = v, startSize = Random.Range(0.02f, 0.05f),
                startLifetime = life * Random.Range(0.6f, 1.2f), startColor = c
            }, 1);
        }
    }

    void EmitSmoke(Vector3 pos, int n, Color c, float size, float life)
    {
        for (int i = 0; i < n; i++)
        {
            smoke.Emit(new ParticleSystem.EmitParams
            {
                position = pos + Random.insideUnitSphere * size * 0.3f,
                velocity = Vector3.up * Random.Range(0.3f, 0.9f) + Random.insideUnitSphere * 0.3f,
                startSize = size * Random.Range(0.8f, 1.3f),
                startLifetime = life * Random.Range(0.8f, 1.2f),
                startColor = c, rotation = Random.Range(0f, 360f)
            }, 1);
        }
    }

    // ---------------------------------------------------------------- построение

    ParticleSystem MakePs(string n, Material m, ParticleSystemRenderMode mode, float gravity, bool collide)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = 1500;
        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;
        if (collide)
        {
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.quality = ParticleSystemCollisionQuality.Low;
            col.bounce = 0.35f;
            col.dampen = 0.4f;
            col.lifetimeLoss = 0f;
        }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.renderMode = mode;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = 0.035f; r.lengthScale = 1f; }
        ps.Play();
        return ps;
    }

    static void SizeCurve(ParticleSystem ps, float a, float b)
    {
        var s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, a, 1f, b));
    }

    static void FadeOut(ParticleSystem ps)
    {
        var c = ps.colorOverLifetime;
        c.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
        c.color = g;
    }

    static Material MakeMat(string resPath, bool additive, Texture2D tex)
    {
        var src = Resources.Load<Material>(resPath);
        Material m;
        if (src != null) m = new Material(src);
        else
        {
            // shortcut: запасной вариант без ассета — в билде шейдер может не попасть, запустите Tools/Оружие/Настроить стрельбу
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            SetupParticleMat(m, additive);
        }
        m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        return m;
    }

    // Общая настройка прозрачного частичного материала URP (используется и редактор-скриптом).
    public static void SetupParticleMat(Material m, bool additive)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetColor("_BaseColor", Color.white);
    }

    static Texture2D MakeDot()
    {
        const int N = 64;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a = a * a;
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }
}
