using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightProtocol.Mechanics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Night Protocol → Inspection:
///  • Setup Generator Smoke — создаёт дым над генераторной и связывает его с рычагом генератора.
///  • Make Selected Lamps (+ similar) — превращает выделенные фонари и все такие же в сцене в InspectionLamp.
///  • Select All Inspection Lamps — выделяет все настроенные фонари.
/// </summary>
public static class InspectionSetup
{
    const string Folder = "Assets/NightProtocol/Mechanics/VFX";
    const string TexPath = Folder + "/T_SmokePuff.png";
    const string MatPath = Folder + "/M_GeneratorSmoke.mat";

    // ---------------------------------------------------------------- Smoke
    [MenuItem("Night Protocol/Inspection/Setup Generator Smoke")]
    public static void SetupSmoke()
    {
        var progress = Object.FindAnyObjectByType<NPShiftProgress>();
        var lever = progress ? GeneratorSmoke.ReadLever(progress) : null;
        if (!lever)
            lever = Object.FindObjectsByType<MechanicalInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(m => m.displayName.ToLower().Contains("generator"));
        if (!lever) { EditorUtility.DisplayDialog("Generator Smoke", "Не нашёл рычаг генератора (MechanicalInteractable).", "OK"); return; }

        var existing = Object.FindAnyObjectByType<GeneratorSmoke>(FindObjectsInactive.Include);
        if (existing) Undo.DestroyObjectImmediate(existing.gameObject);

        var mat = SmokeMaterial();
        var go = new GameObject("GeneratorSmoke");
        Undo.RegisterCreatedObjectUndo(go, "Generator Smoke");
        go.transform.position = SmokeSpot(lever.transform);
        go.transform.rotation = Quaternion.identity;

        var ps = go.AddComponent<ParticleSystem>();
        ConfigureSmoke(ps, mat);
        var smoke = go.AddComponent<GeneratorSmoke>();
        smoke.generatorLever = lever;
        smoke.smoke = new[] { ps };

        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[Inspection] Дым создан в {go.transform.position} и связан с «{lever.name}». Подвиньте объект GeneratorSmoke к трубе/вентиляции, если нужно.", go);
    }

    static Vector3 SmokeSpot(Transform lever)
    {
        // Ищем здание генераторной; дым идёт из-под крыши над генератором.
        var room = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(t => { var n = t.name.ToLower(); return n.Contains("generatorroom") || n.Contains("generator_room") || n == "generator room"; })
            .OrderBy(t => Vector3.Distance(t.position, lever.position)).FirstOrDefault();
        if (room)
        {
            // Верх выхлопной трубы = самые верхние вершины модели генераторной.
            var pts = new List<Vector3>();
            foreach (var mf in room.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (!mesh) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
            }
            if (pts.Count > 0)
            {
                float top = pts.Max(p => p.y);
                var tip = pts.Where(p => p.y >= top - 0.05f).ToList();
                var c = new Vector3(tip.Average(p => p.x), top, tip.Average(p => p.z));
                if (Vector2.Distance(new Vector2(c.x, c.z), new Vector2(lever.position.x, lever.position.z)) < 20f)
                    return c + Vector3.up * 0.1f;
            }

            var rs = room.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                if (b.Contains(lever.position) || Vector3.Distance(b.center, lever.position) < 15f)
                    return new Vector3(lever.position.x, b.max.y + 0.2f, lever.position.z);
            }
        }
        return lever.position + Vector3.up * 3f;
    }

    static void ConfigureSmoke(ParticleSystem ps, Material mat)
    {
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.62f, 0.64f, 0.85f), new Color(0.78f, 0.77f, 0.76f, 0.7f));
        main.gravityModifier = -0.04f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var emission = ps.emission; emission.rateOverTime = 14f; // для предпросмотра в редакторе; в игре GeneratorSmoke обнуляет до запуска генератора

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9f;
        shape.radius = 0.25f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.55f); // лёгкий ветер
        vel.y = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        vel.z = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true; limit.limit = 2.5f; limit.dampen = 0.08f;

        var noise = ps.noise;
        noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.35f; noise.scrollSpeed = 0.25f; noise.octaveCount = 2;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.4f, 0.85f), new Keyframe(1f, 1f)));
        size.sizeMultiplier = 4.5f;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.45f, 0.45f, 0.45f), 0f), new GradientColorKey(new Color(0.8f, 0.8f, 0.82f), 0.5f), new GradientColorKey(new Color(0.9f, 0.9f, 0.92f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.1f), new GradientAlphaKey(0.4f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortMode = ParticleSystemSortMode.Distance;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.minParticleSize = 0f; r.maxParticleSize = 3f;
    }

    static Material SmokeMaterial()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/NightProtocol/Mechanics", "VFX");

        if (!File.Exists(TexPath))
        {
            File.WriteAllBytes(TexPath, PuffTexture(128).EncodeToPNG());
            AssetDatabase.ImportAsset(TexPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(TexPath);
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat) return mat;

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        mat = new Material(shader) { name = "M_GeneratorSmoke" };
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        // Transparent / Alpha blend, двусторонний, без записи в глубину
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_SoftParticlesEnabled")) { mat.SetFloat("_SoftParticlesEnabled", 1f); mat.EnableKeyword("_SOFTPARTICLES_ON"); }
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetOverrideTag("RenderType", "Transparent");
        AssetDatabase.CreateAsset(mat, MatPath);
        return mat;
    }

    // Мягкое «облачко»: радиальный градиент × fbm-шум.
    static Texture2D PuffTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
            float d = Mathf.Sqrt(u * u + v * v);
            float radial = Mathf.Clamp01(1f - d); radial = radial * radial * (3f - 2f * radial);
            float f = 0f, amp = 0.5f, freq = 3f;
            for (int o = 0; o < 4; o++) { f += amp * Mathf.PerlinNoise(x / (float)n * freq + 17.3f, y / (float)n * freq + 4.1f); amp *= 0.5f; freq *= 2f; }
            float a = Mathf.Clamp01(radial * Mathf.Lerp(0.55f, 1.35f, f));
            float shade = Mathf.Lerp(0.8f, 1f, f);
            px[y * n + x] = new Color(shade, shade, shade, a);
        }
        tex.SetPixels(px); tex.Apply();
        return tex;
    }

    // ---------------------------------------------------------------- Lamps
    [MenuItem("Night Protocol/Inspection/Make Selected Lamps (+ similar)")]
    public static void SetupLamps()
    {
        var picked = Selection.gameObjects.Where(g => g.scene.IsValid()).ToList();
        if (picked.Count == 0)
        {
            EditorUtility.DisplayDialog("Inspection Lamps", "Выделите в Hierarchy один или несколько фонарей (корневой объект фонаря), затем повторите.", "OK");
            return;
        }

        var lamps = new HashSet<GameObject>();
        foreach (var p in picked)
        {
            var root = LampRoot(p);
            lamps.Add(root);
            foreach (var s in FindSimilar(root)) lamps.Add(s);
        }

        var progress = Object.FindAnyObjectByType<NPShiftProgress>();
        int added = 0, noLight = 0;
        foreach (var go in lamps)
        {
            var lamp = go.GetComponent<InspectionLamp>();
            if (!lamp) { lamp = Undo.AddComponent<InspectionLamp>(go); added++; }
            lamp.shiftProgress = progress;
            if (go.GetComponent<NPCheckpoint>()) lamp.lampName = "beacon";
            if (go.GetComponentsInChildren<Light>(true).Length == 0) noLight++;
            if (!go.GetComponentInChildren<Collider>())
            {
                var bc = Undo.AddComponent<BoxCollider>(go);
                FitCollider(go, bc);
            }
            EditorUtility.SetDirty(lamp);
        }

        Selection.objects = lamps.Cast<Object>().ToArray();
        EditorSceneManager.MarkSceneDirty(picked[0].scene);
        Debug.Log($"[Inspection] Фонарей настроено: {lamps.Count} (новых {added})." +
                  (noLight > 0 ? $" У {noLight} нет компонента Light — у них погаснет только свечение материала." : "") +
                  "\n" + string.Join("\n", lamps.Select(l => "  • " + HierPath(l.transform))));
    }

    [MenuItem("Night Protocol/Inspection/Select All Inspection Lamps")]
    public static void SelectLamps()
    {
        var all = Object.FindObjectsByType<InspectionLamp>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(l => (Object)l.gameObject).ToArray();
        Selection.objects = all;
        Debug.Log($"[Inspection] Фонарей в сцене: {all.Length}");
    }

    static GameObject LampRoot(GameObject go)
    {
        var inst = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
        if (inst) return inst;
        // Light-объект внутри фонаря → поднимаемся к столбу
        if (go.GetComponent<Light>() && !go.GetComponent<Renderer>() && go.transform.parent) return go.transform.parent.gameObject;
        return go;
    }

    static IEnumerable<GameObject> FindSimilar(GameObject root)
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Select(t => t.gameObject).Where(g => g.scene == root.scene && g != root);

        var src = PrefabUtility.GetCorrespondingObjectFromSource(root);
        if (src)
            return all.Where(g => PrefabUtility.GetOutermostPrefabInstanceRoot(g) == g && PrefabUtility.GetCorrespondingObjectFromSource(g) == src);

        string baseName = BaseName(root.name);
        var mesh = root.GetComponentInChildren<MeshFilter>()?.sharedMesh;
        return all.Where(g =>
            BaseName(g.name) == baseName &&
            (!mesh || g.GetComponentInChildren<MeshFilter>()?.sharedMesh == mesh) &&
            !g.transform.IsChildOf(root.transform) && !root.transform.IsChildOf(g.transform));
    }

    static string BaseName(string n)
    {
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\s*\(\d+\)$", "");
        return System.Text.RegularExpressions.Regex.Replace(n, @"[_\s\.]?\d+$", "");
    }

    static void FitCollider(GameObject go, BoxCollider bc)
    {
        var rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        if (rs.Length == 0) return;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var t = go.transform;
        bc.center = t.InverseTransformPoint(b.center);
        var s = t.lossyScale;
        bc.size = new Vector3(b.size.x / Mathf.Max(0.0001f, Mathf.Abs(s.x)), b.size.y / Mathf.Max(0.0001f, Mathf.Abs(s.y)), b.size.z / Mathf.Max(0.0001f, Mathf.Abs(s.z)));
    }

    static string HierPath(Transform t) => t.parent ? HierPath(t.parent) + "/" + t.name : t.name;
}
