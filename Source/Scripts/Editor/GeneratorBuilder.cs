using UnityEditor;
using UnityEngine;

/// <summary>
/// Hospital Escape > Bulmaca > Jeneratörü Kur: seçili LowPolyGenerator'a (model açılmış, alt nesneleri
/// Switch_Pompa/Isitma/Sogutma, Button_Mars, Fan, Needle_Rpm/Temp, Lamp_OnIsitma) DieselGenerator'ı kurar:
/// kökte bırakma hedefi trigger'ı, panel kontrollerinde GeneratorControl + BoxCollider, egzoz bacasının ucunda
/// ExhaustSmoke (Egzoz_Duman). Pivotlar Tools/generate_generator.py çıktısından (Unity yerel, X ters).
/// Yeniden çalıştırılabilir: var olan bileşenleri günceller, elle atanmış görünüşlere dokunmaz.
/// Görünüşler isimle aranır: panel = View_Odak_&lt;kök adı&gt;, yakıt = View_Odak_YakitTanki.
/// </summary>
public static class GeneratorBuilder
{
    private const string SmokeMatPath = "Assets/Materials/JeneratorDuman.mat";
    private const string LampMatPath = "Assets/Materials/JeneratorLambaYanik.mat";

    [MenuItem("Hospital Escape/Bulmaca/Jeneratörü Kur")]
    private static void BuildSelected()
    {
        GameObject go = Selection.activeGameObject;
        if (!Build(go, out string error))
            EditorUtility.DisplayDialog("Jeneratörü Kur", error, "Tamam");
    }

    [MenuItem("Hospital Escape/Bulmaca/Jeneratörü Kur", true)]
    private static bool BuildSelectedValidate() => Selection.activeGameObject != null;

    public static bool Build(GameObject go, out string error)
    {
        error = null;
        if (go == null) { error = "Önce jeneratörü seçin."; return false; }
        Transform root = go.transform;
        if (root.Find("Switch_Pompa") == null && root.parent != null) root = root.parent; // alt nesne seçildiyse
        if (root.Find("Switch_Pompa") == null || root.Find("Button_Mars") == null)
        {
            error = "Seçili nesne LowPolyGenerator değil (Switch_Pompa / Button_Mars alt nesneleri yok). " +
                    "Model prefab'ı açılmış (unpacked) olmalı.";
            return false;
        }

        Undo.SetCurrentGroupName("Jeneratörü Kur");
        int group = Undo.GetCurrentGroup();

        DieselGenerator gen = GetOrAdd<DieselGenerator>(root.gameObject);
        Undo.RecordObject(gen, "Jeneratörü Kur");

        // Bırakma hedefi: tüm gövdeyi saran, tıklamayı engellemeyen trigger
        BoxCollider drop = GetOrAdd<BoxCollider>(root.gameObject);
        Undo.RecordObject(drop, "Jeneratörü Kur");
        drop.isTrigger = true;
        drop.center = new Vector3(0f, 0.95f, 0f);
        drop.size = new Vector3(2.5f, 1.95f, 1.05f);

        CameraView panelView = FindView("View_Odak_" + root.name);
        gen.pump = SetupSwitch(root, "Switch_Pompa", DieselGenerator.Control.Pompa, -0.60f, gen, panelView);
        gen.heater = SetupSwitch(root, "Switch_Isitma", DieselGenerator.Control.Isitma, -0.71f, gen, panelView);
        gen.cooler = SetupSwitch(root, "Switch_Sogutma", DieselGenerator.Control.Sogutma, -0.82f, gen, panelView);

        Transform mars = root.Find("Button_Mars");
        GeneratorControl start = GetOrAdd<GeneratorControl>(mars.gameObject);
        Undo.RecordObject(start, "Jeneratörü Kur");
        start.generator = gen;
        start.control = DieselGenerator.Control.Mars;
        start.pivot = new Vector3(-0.95f, 1.18f, 0.22f);
        start.axis = Vector3.back;
        start.pressDepth = 0.008f;
        if (start.onlyInView == null) start.onlyInView = panelView;
        SetBox(mars.gameObject, new Vector3(-0.95f, 1.18f, 0.234f), new Vector3(0.05f, 0.05f, 0.03f));
        gen.starter = start;

        gen.fan = root.Find("Fan");
        gen.rpmNeedle = root.Find("Needle_Rpm");
        gen.tempNeedle = root.Find("Needle_Temp");
        Transform lamp = root.Find("Lamp_OnIsitma");
        gen.preheatLamp = lamp != null ? lamp.GetComponent<Renderer>() : null;
        gen.lampOnMaterial = LampMaterial();
        if (gen.fuelView == null) gen.fuelView = FindView("View_Odak_YakitTanki");

        // Egzoz bacasının ucu (kapağı 0, 1, 0.35 yönüne eğik)
        Transform smokeT = root.Find("Egzoz_Duman");
        if (smokeT == null)
        {
            var s = new GameObject("Egzoz_Duman");
            Undo.RegisterCreatedObjectUndo(s, "Jeneratörü Kur");
            smokeT = s.transform;
            smokeT.SetParent(root, false);
        }
        Undo.RecordObject(smokeT, "Jeneratörü Kur");
        smokeT.localPosition = new Vector3(0.55f, 1.91f, -0.37f);
        smokeT.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(0f, 1f, 0.35f).normalized);
        smokeT.localScale = Vector3.one;
        ExhaustSmoke smoke = GetOrAdd<ExhaustSmoke>(smokeT.gameObject);
        Undo.RecordObject(smoke, "Jeneratörü Kur");
        smoke.material = SmokeMaterial();
        gen.smoke = smoke;

        SetupFiller(root, gen);

        EditorUtility.SetDirty(gen);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = root.gameObject;
        Debug.Log($"[Jeneratörü Kur] {root.name}: panel görünüşü {(panelView != null ? panelView.name : "YOK")}, " +
                  $"yakıt görünüşü {(gen.fuelView != null ? gen.fuelView.name : "YOK")}.", gen);
        return true;
    }

    private static GeneratorControl SetupSwitch(Transform root, string name, DieselGenerator.Control kind, float x,
                                                DieselGenerator gen, CameraView view)
    {
        Transform t = root.Find(name);
        GeneratorControl c = GetOrAdd<GeneratorControl>(t.gameObject);
        Undo.RecordObject(c, "Jeneratörü Kur");
        c.generator = gen;
        c.control = kind;
        c.pivot = new Vector3(x, 1.18f, 0.232f);
        c.axis = Vector3.right;
        c.onAngle = -70f;
        if (c.onlyInView == null) c.onlyInView = view;
        // Kol + taban plakası (kol aşağı-öne bakar)
        SetBox(t.gameObject, new Vector3(x, 1.17f, 0.247f), new Vector3(0.036f, 0.055f, 0.05f));
        return c;
    }

    // Doldurma ağzı (Tools/generate_fuel_filler.py): modeldeki küçük kapağın üstüne, tankın üstüne (yerel 0.62, 0.30, 0.42).
    // Yer elle değiştirildiyse korunur.
    private const string FillerModel = "Assets/Models/LowPolyFuelFiller.obj";

    private static void SetupFiller(Transform root, DieselGenerator gen)
    {
        Transform filler = root.Find("Yakit_Dolum");
        if (filler == null)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(FillerModel);
            if (model == null)
            {
                Debug.LogWarning($"[Jeneratörü Kur] {FillerModel} yok; doldurma ağzı kurulmadı (python Tools/generate_fuel_filler.py).");
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            go.name = "Yakit_Dolum";
            Undo.RegisterCreatedObjectUndo(go, "Jeneratörü Kur");
            filler = go.transform;
            filler.localPosition = new Vector3(0.62f, 0.30f, 0.42f);
            filler.localRotation = Quaternion.identity;
            filler.localScale = Vector3.one;
        }
        gen.filler = filler;
        gen.fillerCap = filler.Find("Kapak");
        gen.pourPoint = filler.localPosition + new Vector3(0f, 0.13f, 0.03f);
    }

    private static void SetBox(GameObject go, Vector3 center, Vector3 size)
    {
        BoxCollider box = GetOrAdd<BoxCollider>(go);
        Undo.RecordObject(box, "Jeneratörü Kur");
        box.isTrigger = false;
        box.center = center;
        box.size = size;
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }

    private static CameraView FindView(string name)
    {
        foreach (CameraView v in Object.FindObjectsByType<CameraView>(FindObjectsInactive.Include))
            if (v.name == name) return v;
        return null;
    }

    private static Material SmokeMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SmokeMatPath);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "JeneratorDuman" };
        mat.SetColor("_BaseColor", new Color(0.4f, 0.4f, 0.4f, 0.6f));
        mat.SetFloat("_Smoothness", 0f);
        mat.SetFloat("_Metallic", 0f);
        // Saydam (Alpha blend)
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_ReceiveShadows", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_RECEIVE_SHADOWS_OFF");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetShaderPassEnabled("DepthOnly", false);
        mat.SetShaderPassEnabled("ShadowCaster", false);
        AssetDatabase.CreateAsset(mat, SmokeMatPath);
        return mat;
    }

    private static Material LampMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(LampMatPath);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "JeneratorLambaYanik" };
        mat.SetColor("_BaseColor", new Color(1f, 0.32f, 0.12f));
        mat.SetFloat("_Smoothness", 0.8f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(1f, 0.28f, 0.08f) * 3f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(mat, LampMatPath);
        return mat;
    }
}
