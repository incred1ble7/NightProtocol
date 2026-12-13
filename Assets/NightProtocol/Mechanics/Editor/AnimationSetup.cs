using System.Collections.Generic;
using System.Linq;
using NightProtocol.Mechanics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Night Protocol → Animation:
///  • Setup Generator Animation — встраивает разрезанную модель (шестерни, стрелка, лампы, глушитель) в префаб генератора.
///  • Setup Flashlight Hands — ставит руку с фонарём под камеру игрока и подключает NPFlashlightHands.
/// </summary>
public static class AnimationSetup
{
    const string GenPrefab = "Assets/NightProtocol/Mechanics/Prefabs/Generator.prefab";
    const string GenModel = "Assets/NightProtocol/Mechanics/Models/Generator_Animated.fbx";
    const string ArmModel = "Assets/NightProtocol/Player/Models/FP_ArmFlashlight.fbx";
    const string MatFolder = "Assets/NightProtocol/Mechanics/Materials";
    const string PlayerMatFolder = "Assets/NightProtocol/Player/Materials";
    const string FlashlightMat = "Assets/Assets/Flashlight/Materials/M_Flashlight.mat";

    // ------------------------------------------------------------------ Generator
    [MenuItem("Night Protocol/Animation/Setup Generator Animation")]
    public static void SetupGenerator()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(GenModel);
        if (!model) { EditorUtility.DisplayDialog("Generator", "Не найден " + GenModel, "OK"); return; }

        var root = PrefabUtility.LoadPrefabContents(GenPrefab);
        try
        {
            var oldHousing = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Housing.001" && t.GetComponent<MeshRenderer>());
            if (!oldHousing) throw new System.Exception("В префабе нет Housing.001");

            var old = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Generator_Animated");
            if (old) Object.DestroyImmediate(old.gameObject);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = "Generator_Animated";
            var parent = oldHousing.parent;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;

            var newHousing = Find(inst.transform, "Gen_Housing");
            // совмещаем новый корпус со старым
            Matrix4x4 rel = inst.transform.worldToLocalMatrix * newHousing.localToWorldMatrix;
            Matrix4x4 target = oldHousing.localToWorldMatrix * rel.inverse;
            inst.transform.position = target.GetColumn(3);
            inst.transform.rotation = target.rotation;
            var ls = target.lossyScale; var ps = parent ? parent.lossyScale : Vector3.one;
            inst.transform.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z);

            var oldMr = oldHousing.GetComponent<MeshRenderer>();
            var genMat = oldMr.sharedMaterial;
            oldMr.enabled = false; // коллайдер старого корпуса остаётся

            // материалы
            var steel = Lit(MatFolder + "/M_GearSteel.mat", new Color(0.34f, 0.33f, 0.31f), 0.9f, 0.55f);
            var brass = Lit(MatFolder + "/M_GearBrass.mat", new Color(0.62f, 0.47f, 0.2f), 0.9f, 0.62f);
            var needleMat = Lit(MatFolder + "/M_GaugeNeedle.mat", new Color(0.85f, 0.1f, 0.04f), 0.1f, 0.5f);
            var green = Lit(MatFolder + "/M_GenLampGreen.mat", new Color(0.05f, 0.25f, 0.06f), 0f, 0.8f, emission: true);
            var red = Lit(MatFolder + "/M_GenLampRed.mat", new Color(0.3f, 0.03f, 0.02f), 0f, 0.8f, emission: true);

            SetMat(inst, "Gen_Housing", genMat);
            SetMat(inst, "Gen_Muffler", genMat);
            SetMat(inst, "Gen_Needle", needleMat);
            SetMat(inst, "Gen_LampGreen", green);
            SetMat(inst, "Gen_LampRed", red);
            SetMat(inst, "Gen_GearBig", steel);
            SetMat(inst, "Gen_GearSmallA", brass);
            SetMat(inst, "Gen_GearSmallB", steel);
            SetMat(inst, "Gen_Axles", steel);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            var anim = root.GetComponent<GeneratorRunAnimation>();
            if (!anim) anim = root.AddComponent<GeneratorRunAnimation>();
            anim.generatorLever = root.GetComponentInChildren<MechanicalInteractable>(true);
            anim.gears = new[]
            {
                new GeneratorRunAnimation.Gear { transform = Find(inst.transform, "Gen_GearBig"), ratio = 1f },
                new GeneratorRunAnimation.Gear { transform = Find(inst.transform, "Gen_GearSmallA"), ratio = -24f / 9f },
                new GeneratorRunAnimation.Gear { transform = Find(inst.transform, "Gen_GearSmallB"), ratio = -24f / 8f },
            };
            anim.needle = Find(inst.transform, "Gen_Needle");
            anim.muffler = Find(inst.transform, "Gen_Muffler");
            anim.lampGreen = Find(inst.transform, "Gen_LampGreen").GetComponent<Renderer>();
            anim.lampRed = Find(inst.transform, "Gen_LampRed").GetComponent<Renderer>();
            anim.lampGreenLight = LampLight(anim.lampGreen.transform, new Color(0.3f, 1f, 0.35f));
            anim.lampRedLight = LampLight(anim.lampRed.transform, new Color(1f, 0.15f, 0.08f));
            anim.vibrationRoot = inst.transform;

            PrefabUtility.SaveAsPrefabAsset(root, GenPrefab);
            Debug.Log("[Animation] Генератор: шестерни, стрелка, лампы, глушитель подключены к " + GenPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Light LampLight(Transform lamp, Color c)
    {
        var go = new GameObject(lamp.name + "_Glow");
        go.transform.SetParent(lamp, false);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.range = 0.3f; l.intensity = 0.12f; l.color = c; l.shadows = LightShadows.None;
        return l;
    }

    static void SetMat(GameObject inst, string name, Material m)
    {
        var t = Find(inst.transform, name);
        if (!t || !m) return;
        var r = t.GetComponent<Renderer>();
        if (r) r.sharedMaterials = Enumerable.Repeat(m, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
    }

    static Material Lit(string path, Color baseColor, float metallic, float smooth, bool emission = false)
    {
        EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (emission)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", baseColor);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ Hands
    static readonly string[] Fingers = { "Index", "Middle", "Ring", "Pinky", "Thumb" };

    [MenuItem("Night Protocol/Animation/Setup Flashlight Hands")]
    public static void SetupHands()
    {
        var player = Object.FindAnyObjectByType<GreyboxFirstPerson>(FindObjectsInactive.Include);
        if (!player || !player.viewCamera) { EditorUtility.DisplayDialog("Hands", "Не найден игрок с камерой (GreyboxFirstPerson).", "OK"); return; }
        var cam = player.viewCamera.transform;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArmModel);
        if (!model) { EditorUtility.DisplayDialog("Hands", "Не найден " + ArmModel, "OK"); return; }

        // свет фонаря — из старого NPFlashlight
        Light light = null;
        var oldFl = player.GetComponentInChildren<NPFlashlight>(true);
        if (!oldFl) oldFl = Object.FindAnyObjectByType<NPFlashlight>(FindObjectsInactive.Include);
        if (oldFl)
        {
            light = new SerializedObject(oldFl).FindProperty("flashlight").objectReferenceValue as Light;
            Undo.RecordObject(oldFl, "Disable NPFlashlight");
            oldFl.enabled = false;
        }
        if (!light) light = cam.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Spot);

        foreach (var oldName in new[] { "FP_ArmPivot", "FP_Arms" })
        {
            var prev = cam.Find(oldName);
            if (!prev) continue;
            if (light && light.transform.IsChildOf(prev)) Undo.SetTransformParent(light.transform, cam, "Unparent light");
            Undo.DestroyObjectImmediate(prev.gameObject);
        }

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, cam.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(inst, "FP Arms");
        inst.name = "FP_Arms";
        inst.transform.SetParent(cam, false);
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
        var animator = inst.GetComponent<Animator>(); if (animator) animator.enabled = false;

        var bones = new List<Transform>();
        foreach (var f in Fingers) for (int i = 1; i <= 3; i++) { var b = Find(inst.transform, $"{f}_0{i}"); if (b) bones.Add(b); }

        var clips = AssetDatabase.LoadAllAssetsAtPath(ArmModel).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        var gripClip = clips.FirstOrDefault(c => c.name.Contains("Hand_Grip"));
        var openClip = clips.FirstOrDefault(c => c.name.Contains("Hand_Open"));
        var open = Sample(inst, openClip, bones);
        var grip = Sample(inst, gripClip, bones);

        var flash = Find(inst.transform, "FP_Flashlight");
        var beam = Find(inst.transform, "FP_Flashlight_Beam");
        var gripBone = Find(inst.transform, "Grip");
        var elbow = Find(inst.transform, "Arm_Forearm");

        // поза: луч фонаря — вперёд, локоть — вниз-вправо
        Vector3 beamDir = cam.InverseTransformDirection((beam.position - flash.position).normalized);
        Quaternion r1 = Quaternion.FromToRotation(beamDir, new Vector3(0.05f, -0.1f, 1f).normalized);
        Vector3 elbowV = r1 * cam.InverseTransformPoint(elbow.position) - r1 * cam.InverseTransformPoint(flash.position);
        Vector3 fwd = new Vector3(0.05f, -0.1f, 1f).normalized;
        Vector3 have = Vector3.ProjectOnPlane(elbowV, fwd);
        Vector3 want = Vector3.ProjectOnPlane(new Vector3(-0.12f, -1f, 0f), fwd);
        Quaternion r2 = Quaternion.AngleAxis(Vector3.SignedAngle(have, want, fwd), fwd);
        Quaternion holdRot = r2 * r1;
        Vector3 gripLocal = cam.InverseTransformPoint(flash.position); // при нулевой позе корня
        Vector3 gripTarget = new Vector3(0.17f, -0.14f, 0.45f);
        Vector3 holdPos = gripTarget - holdRot * gripLocal;
        // опорная точка в кулаке: все движения руки крутятся вокруг кулака, а не вокруг камеры
        var pivot = new GameObject("FP_ArmPivot");
        Undo.RegisterCreatedObjectUndo(pivot, "FP Arm Pivot");
        pivot.transform.SetParent(cam, false);
        pivot.transform.localPosition = gripTarget; pivot.transform.localRotation = Quaternion.identity;
        inst.transform.SetParent(pivot.transform, false);
        inst.transform.localRotation = holdRot; inst.transform.localPosition = holdPos - gripTarget;

        var camComp = cam.GetComponent<Camera>();
        if (camComp && camComp.fieldOfView < 70f) { Undo.RecordObject(camComp, "FOV"); camComp.fieldOfView = 70f; }

        // свет — из головы фонаря, чтобы луч качался вместе с рукой и не засвечивал руку сзади
        if (light)
        {
            Undo.SetTransformParent(light.transform, beam, "Light to flashlight");
            var dir = (beam.position - flash.position).normalized;
            light.transform.SetPositionAndRotation(beam.position + dir * 0.01f, Quaternion.LookRotation(dir, cam.up));
            light.transform.localScale = Vector3.one;
            light.shadowNearPlane = 0.1f;
        }

        // материалы и тени
        var rends = inst.GetComponentsInChildren<Renderer>(true);
        var flMat = AssetDatabase.LoadAssetAtPath<Material>(FlashlightMat);
        var skin = Lit(PlayerMatFolder + "/M_FP_Skin.mat", new Color(0.72f, 0.53f, 0.43f), 0f, 0.35f);
        var sleeve = Lit(PlayerMatFolder + "/M_FP_Sleeve.mat", new Color(0.15f, 0.16f, 0.12f), 0f, 0.15f);
        foreach (var r in rends)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            if (r.name == "FP_Flashlight" && flMat) r.sharedMaterial = flMat;
            if (r.name == "FP_Hand")
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = mats[i] && mats[i].name.Contains("Sleeve") ? sleeve : skin;
                r.sharedMaterials = mats;
            }
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        var hands = player.GetComponent<NPFlashlightHands>();
        if (!hands) hands = Undo.AddComponent<NPFlashlightHands>(player.gameObject);
        hands.EditorAssign(player, light, pivot.transform, flash, gripBone, beam, rends, bones.ToArray(), open, grip, gripTarget, Quaternion.identity);
        EditorUtility.SetDirty(hands);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Selection.activeGameObject = inst;
        Debug.Log($"[Animation] Рука с фонарём установлена под {cam.name}. Костей пальцев: {bones.Count}, клипы: {(openClip ? openClip.name : "нет")}, {(gripClip ? gripClip.name : "нет")}.");
    }

    static Quaternion[] Sample(GameObject inst, AnimationClip clip, List<Transform> bones)
    {
        if (clip) clip.SampleAnimation(inst, 0f);
        return bones.Select(b => b.localRotation).ToArray();
    }

    // ------------------------------------------------------------------ utils
    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
