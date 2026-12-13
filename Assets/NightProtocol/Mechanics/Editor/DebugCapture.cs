using System.IO;
using System.Linq;
using NightProtocol.Mechanics;
using UnityEditor;
using UnityEngine;

/// <summary>Отладка: снимки генератора и вида игрока в Temp/ (работает и в Play Mode).</summary>
public static class DebugCapture
{
    [MenuItem("Night Protocol/Debug/Capture Generator")]
    public static void CaptureGenerator()
    {
        var gen = Object.FindAnyObjectByType<GeneratorRunAnimation>();
        if (!gen) { Debug.LogWarning("GeneratorRunAnimation не найден"); return; }
        var rs = (gen.vibrationRoot ? gen.vibrationRoot : gen.transform).GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var go = new GameObject("~CaptureCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 40f; cam.nearClipPlane = 0.02f;
        var fwd = gen.transform.forward; var right = gen.transform.right;
        float d = b.extents.magnitude * 2.2f;
        var views = new (string, Vector3, Vector3, float)[]
        {
            ("a", -fwd, Vector3.zero, 1f), ("b", fwd, Vector3.zero, 1f), ("c", right, Vector3.zero, 1f), ("d", -right, Vector3.zero, 1f),
        };
        int i = 0;
        foreach (var (name, dir, off, k) in views)
        {
            var p = b.center + (dir.normalized + (fwd * 0f) + Vector3.up * 0.25f).normalized * d * k;
            Shoot(cam, p, b.center, $"Temp/cap_gen_{name}.png", 800, 600);
            i++;
        }
        Object.DestroyImmediate(go);
        Debug.Log("[Capture] Генератор: Temp/cap_gen_*.png");
    }

    [MenuItem("Night Protocol/Debug/Capture Generator Close-ups")]
    public static void CaptureGeneratorClose()
    {
        var gen = Object.FindAnyObjectByType<GeneratorRunAnimation>();
        if (!gen) return;
        var go = new GameObject("~CaptureCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>(); cam.fieldOfView = 35f; cam.nearClipPlane = 0.01f;
        int i = 0;
        foreach (var t in new[] { gen.needle, gen.gears.Length > 0 ? gen.gears[0].transform : null, gen.muffler })
        {
            if (!t) continue;
            var axisChild = t.Cast<Transform>().FirstOrDefault(c => c.name.EndsWith("_Axis"));
            Vector3 dir = axisChild ? (axisChild.position - t.position).normalized : -gen.transform.forward;
            var target = t.GetComponent<Renderer>() ? t.GetComponent<Renderer>().bounds.center : t.position;
            Shoot(cam, target + dir * 0.35f + Vector3.up * 0.05f, target, $"Temp/cap_close_{i++}.png", 800, 600);
            Shoot(cam, target - dir * 0.35f + Vector3.up * 0.05f, target, $"Temp/cap_close_{i++}.png", 800, 600);
        }
        Object.DestroyImmediate(go);
    }

    [MenuItem("Night Protocol/Debug/Capture Player View")]
    public static void CapturePlayer()
    {
        var fp = Object.FindAnyObjectByType<GreyboxFirstPerson>();
        if (!fp || !fp.viewCamera) return;
        var cam = fp.viewCamera;
        var rt = new RenderTexture(1280, 720, 24);
        var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        Save(rt, "Temp/cap_player.png");
        Object.DestroyImmediate(rt);
    }


    static float drawStart; static int drawShot; static readonly float[] drawTimes = { 0.1f, 0.22f, 0.33f, 0.45f, 0.58f, 0.7f, 0.82f, 0.95f, 1.2f };

    [MenuItem("Night Protocol/Debug/Capture Flashlight Draw (Play Mode)")]
    public static void CaptureDraw()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Только в Play Mode"); return; }
        var hands = Object.FindAnyObjectByType<NPFlashlightHands>();
        if (!hands) return;
        if (hands.IsHeld) hands.Toggle();
        drawShot = -1;
        EditorApplication.delayCall += () => { hands.Toggle(); drawStart = Time.time; drawShot = 0; };
        EditorApplication.update -= DrawTick; EditorApplication.update += DrawTick;
    }

    static void DrawTick()
    {
        if (!Application.isPlaying || drawShot < 0) { if (!Application.isPlaying) EditorApplication.update -= DrawTick; return; }
        if (drawShot >= drawTimes.Length) { EditorApplication.update -= DrawTick; Debug.Log("[Capture] Temp/cap_draw_*.png"); return; }
        if (Time.time - drawStart >= drawTimes[drawShot])
        {
            var fp = Object.FindAnyObjectByType<GreyboxFirstPerson>();
            var cam = fp.viewCamera;
            var rt = new RenderTexture(640, 360, 24);
            var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
            Save(rt, $"Temp/cap_draw_{drawShot}.png");
            Object.DestroyImmediate(rt);
            drawShot++;
        }
    }

    static void Shoot(Camera cam, Vector3 pos, Vector3 target, string path, int w, int h)
    {
        cam.transform.position = pos; cam.transform.LookAt(target);
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        Save(rt, path);
        Object.DestroyImmediate(rt);
    }

    static void Save(RenderTexture rt, string path)
    {
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
