using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Kapının arkasındaki koridorun kökü. Altına konan HER nesne (zemin, duvar, lamba, eşya...) kendiliğinden
/// koridor parçası olur:
///  - "KapiArkasi" katmanına alınır → sadece kapı boşluğundaki maskeden (KapiMaskesi) görünür, odanın dışına taşmaz.
///  - Doğrudan alt nesnelere HideableWall eklenir/ayarlanır (normalMode = Yok, alsoHideWhen = kapının duvarı):
///    kapının duvarı gizlenince onlar da gizlenir, başka hiçbir açıda gizlenmezler.
/// Alt nesneler birden çok parçalıysa (ör. bir prefab) hepsi tek parça gibi gizlenir.
/// Editörde hiyerarşi her değiştiğinde (nesne sürükleme, kopyalama, silme) çalışır; Play'de de açılışta bir kez.
/// Kurulum ve maske: Hospital Escape > Model > Seçili Kapının Arkasına Koridor Kur. Kapı ya da kapının duvarı
/// değişirse (taşınır, boyutu değişir) menüyü yeniden çalıştırın; koridor parçaları korunur.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class DoorPortal : MonoBehaviour
{
    public const string LayerName = "KapiArkasi";
    public const string MaskShaderName = "HospitalEscape/PortalMaske";
    public const string CenterName = "KoridorMerkezi";

    [Tooltip("Arkasına koridor kurulan kapı.")]
    public OpenableDoor door;

    [Tooltip("Kapının bulunduğu duvar; koridor bu duvar gizlenince gizlenir. Boşalırsa (duvar değiştirildi) kapıya en yakın duvar bulunur.")]
    public HideableWall wall;

    [Tooltip("Koridorun merkezi (bilgi amaçlı; parçalar artık yönle gizlenmediği için hesaplarda kullanılmaz).")]
    public Transform center;

    [Tooltip("Koridor duvarları ve zemini menü tarafından mı üretildi?")]
    public bool generated;

    [Tooltip("Menünün ürettiği nesneler (maske, merkez, üretilen duvar/zemin). Menü yeniden kurulurken sadece bunlar silinir.")]
    public List<GameObject> generatedObjects = new List<GameObject>();

    private void OnEnable()
    {
        Sync();
#if UNITY_EDITOR
        if (!Application.isPlaying) EditorApplication.hierarchyChanged += OnHierarchyChanged;
#endif
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        EditorApplication.hierarchyChanged -= OnHierarchyChanged;
#endif
    }

    private void OnTransformChildrenChanged() => Sync();

#if UNITY_EDITOR
    private void OnHierarchyChanged()
    {
        if (this != null && !Application.isPlaying) Sync();
    }
#endif

    /// <summary>Kökün altındaki her şeyi koridor parçası olarak ayarlar. Değişiklik yoksa hiçbir şeye dokunmaz.</summary>
    public void Sync()
    {
        int layer = LayerMask.NameToLayer(LayerName);
        if (layer < 0) return;

        if (wall == null) Set(this, ref wall, FindWall());
        if (center == null)
        {
            var c = transform.Find(CenterName);
            if (c != null) Set(this, ref center, c);
        }

        bool addedWall = false;
        var pieces = new List<GameObject>();

        foreach (Transform child in transform)
        {
            if (IsInfrastructure(child))
            {
                // Maske de duvarla birlikte kapanmalı: açık kalırsa stencil'i duvar gizliyken de yazar ve aynı katmandaki
                // başka bir portalın nesneleri (pencere arkasındaki oda vb.) bu kapının ekrandaki yerinden görünür.
                if (IsMask(child)) addedWall |= SyncMask(child.gameObject);
                continue;
            }
            SetLayerRecursive(child, layer);

            if (child.GetComponentsInChildren<Renderer>(true).Length == 0) continue;
            pieces.Add(child.gameObject);

            var hw = child.GetComponent<HideableWall>();
            if (hw == null) { hw = AddWall(child.gameObject); addedWall = true; }

            // Maske kapı boşluğu dışını zaten kırptığı için parçalar kendi yönleriyle gizlenmez (yoksa koridordaki
            // bir dolap kapıya bakan açıda kaybolurdu); sadece kapının duvarıyla birlikte gizlenirler.
            if (hw.normalMode != HideableWall.NormalMode.Yok) { Record(hw); hw.normalMode = HideableWall.NormalMode.Yok; hw.Recalculate(); }
            if (hw.areaCenter != null) { Record(hw); hw.areaCenter = null; }
            if (wall != null && (hw.alsoHideWhen.Count != 1 || hw.alsoHideWhen[0] != wall))
            {
                Record(hw);
                hw.alsoHideWhen.Clear();
                hw.alsoHideWhen.Add(wall);
            }
            // Kopyalanan bir oda duvarının eşyaları koridor parçasıyla birlikte gizlenmesin
            if (hw.attachedObjects.Exists(g => g == null || !g.transform.IsChildOf(transform)))
            {
                Record(hw);
                hw.attachedObjects.RemoveAll(g => g == null || !g.transform.IsChildOf(transform));
            }
        }

#if UNITY_EDITOR
        // Başka bir duvarın Bağlı Nesneler listesinde kalan parça iki kez gizlenir (gölge ayarı bozulur)
        if (!Application.isPlaying && pieces.Count > 0)
        {
            foreach (var other in FindObjectsByType<HideableWall>())
            {
                if (other.transform.IsChildOf(transform)) continue;
                if (!other.attachedObjects.Exists(g => g != null && g.transform.IsChildOf(transform))) continue;
                Record(other);
                other.attachedObjects.RemoveAll(g => g != null && g.transform.IsChildOf(transform));
            }
        }
#endif

        if (addedWall && Application.isPlaying)
            foreach (var hider in FindObjectsByType<WallHider>()) hider.RescanWalls();
    }

    /// <summary>Maske ve merkez koridor parçası değildir.</summary>
    private bool IsInfrastructure(Transform t)
    {
        if (t == center || t.name == CenterName) return true;
        if (generatedObjects.Contains(t.gameObject) && t.GetComponent<Renderer>() == null) return true;
        return IsMask(t);
    }

    private static bool IsMask(Transform t)
    {
        var r = t.GetComponent<Renderer>();
        return r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null &&
               r.sharedMaterial.shader.name == MaskShaderName;
    }

    /// <summary>Maskeye kendi yönüyle hiç gizlenmeyen, sadece kapının duvarıyla gizlenen bir HideableWall verir.</summary>
    private bool SyncMask(GameObject mask)
    {
        bool added = false;
        var hw = mask.GetComponent<HideableWall>();
        if (hw == null) { hw = AddWall(mask); added = true; }
        if (hw.normalMode != HideableWall.NormalMode.Yok) { Record(hw); hw.normalMode = HideableWall.NormalMode.Yok; hw.Recalculate(); }
        if (hw.areaCenter != null) { Record(hw); hw.areaCenter = null; }
        if (hw.attachedObjects.Count > 0) { Record(hw); hw.attachedObjects.Clear(); }
        if (wall != null && (hw.alsoHideWhen.Count != 1 || hw.alsoHideWhen[0] != wall))
        {
            Record(hw);
            hw.alsoHideWhen.Clear();
            hw.alsoHideWhen.Add(wall);
        }
        return added;
    }

    /// <summary>Kapının duvarı: kapıyı Bağlı Nesneler'inde tutan duvar, yoksa kapıya en yakın duvar.</summary>
    private HideableWall FindWall()
    {
        if (door == null) return null;
        HideableWall best = null;
        float bestDist = float.MaxValue;
        Vector3 doorPos = door.transform.position;
        foreach (var hw in FindObjectsByType<HideableWall>())
        {
            if (hw.transform.IsChildOf(transform) || IsMask(hw.transform)) continue;
            if (hw.attachedObjects.Contains(door.gameObject)) return hw;
            foreach (var r in hw.GetComponentsInChildren<Renderer>())
            {
                float d = (r.bounds.ClosestPoint(doorPos) - doorPos).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = hw; }
            }
        }
        return best;
    }

    private void SetLayerRecursive(Transform t, int layer)
    {
        if (t.gameObject.layer != layer)
        {
            Record(t.gameObject);
            t.gameObject.layer = layer;
        }
        foreach (Transform c in t) SetLayerRecursive(c, layer);
    }

    private void Set<T>(Object owner, ref T field, T value) where T : Object
    {
        if (field == value) return;
        Record(owner);
        field = value;
    }

    // Editörde değişiklikler Undo'ya yazılır ve sahne kaydedilmesi gereken olarak işaretlenir
    private static void Record(Object o)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            Undo.RecordObject(o, "Koridor parçası");
            EditorUtility.SetDirty(o);
        }
#endif
    }

    private static HideableWall AddWall(GameObject go)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) return Undo.AddComponent<HideableWall>(go);
#endif
        return go.AddComponent<HideableWall>();
    }
}
