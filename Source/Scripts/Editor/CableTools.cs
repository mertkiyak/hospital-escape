using UnityEditor;
using UnityEngine;

/// <summary>
/// Hospital Escape > Model > Kablo Ekle: seçili nesnenin altına (yoksa Scene görünümünün ortasına) ayarlanabilir bir kablo koyar.
/// Ayarlar Cable bileşeninin Inspector'ındadır; uçlar Scene görünümünde sürüklenir.
/// </summary>
public static class CableTools
{
    [MenuItem("Hospital Escape/Model/Kablo Ekle")]
    private static void AddCable()
    {
        var go = new GameObject("Kablo");
        Undo.RegisterCreatedObjectUndo(go, "Kablo Ekle");

        Transform parent = Selection.activeTransform;
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
        }
        else if (SceneView.lastActiveSceneView != null)
        {
            go.transform.position = SceneView.lastActiveSceneView.pivot;
        }

        go.AddComponent<Cable>();
        go.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial();
        Selection.activeGameObject = go;
    }

    private static Material GetMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(Cable.MaterialPath);
        if (material != null) return material;

        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetFloat("_Smoothness", 0.35f);
        AssetDatabase.CreateAsset(material, Cable.MaterialPath);
        return material;
    }
}

/// <summary>Kablo seçiliyken uçlara Scene görünümünde taşıma tutamaçları koyar; Inspector'a uzunluk ekler.</summary>
[CustomEditor(typeof(Cable))]
[CanEditMultipleObjects]
public class CableEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (targets.Length > 1) return;

        var cable = (Cable)target;
        if (cable.startPoint == null || cable.endPoint == null) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Ölçüler", EditorStyles.boldLabel);

        // Başka bir nesneye bağlı ucu buradan taşımak o nesneyi de taşırdı
        using (new EditorGUI.DisabledScope(!OwnsPoint(cable, cable.endPoint)))
        {
            EditorGUI.BeginChangeCheck();
            float length = EditorGUILayout.DelayedFloatField(
                new GUIContent("Uzunluk", "Uçlar arası düz mesafe (metre). Değiştirince bitiş noktası aynı doğrultuda taşınır."), cable.Length);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(cable.endPoint, "Kablo Uzunluğu");
                cable.Length = length;
            }
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.FloatField(new GUIContent("Kablo Boyu", "Sarkmayla birlikte eğri boyunca gerçek uzunluk."), cable.ArcLength);
        }
    }

    private void OnSceneGUI()
    {
        var cable = (Cable)target;
        if (cable.startPoint == null || cable.endPoint == null) return;

        DrawPoint(cable, cable.startPoint, "Başlangıç");
        DrawPoint(cable, cable.endPoint, "Bitiş");
    }

    private static void DrawPoint(Cable cable, Transform point, string label)
    {
        Vector3 position = point.position;
        Handles.Label(position + Vector3.up * HandleUtility.GetHandleSize(position) * 0.25f, label, EditorStyles.boldLabel);

        // Başka bir nesneye bağlı uç o nesneyle taşınır, kabloyu seçerken kazara kaymasın
        if (!OwnsPoint(cable, point)) return;

        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.PositionHandle(position, Tools.pivotRotation == PivotRotation.Local ? point.rotation : Quaternion.identity);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(point, "Kablo Ucunu Taşı");
            point.position = moved;
            cable.Rebuild();
        }
    }

    private static bool OwnsPoint(Cable cable, Transform point) => point.parent == cable.transform;
}
