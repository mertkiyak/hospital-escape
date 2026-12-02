using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// <b>Hospital Escape > Model > Hikâye Belgesi Prefab'larını Kur</b>: Tools/generate_story_documents.py'nin ürettiği
/// kâğıt modellerinden (Assets/Models/Belgeler/*.obj) okunabilir belge prefab'ları kurar. Her prefab tek bir
/// MeshRenderer (ön / arka / kenar malzemesi), tıklanabilsin diye birkaç mm kalınlığında bir BoxCollider ve
/// <see cref="Inspectable"/> (mektup parçalarında <see cref="Pickup"/>) taşır. İnceleme açısı ön yüzü kameraya
/// çevirir, döndürme serbesttir (arka yüzler de okunur). Malzemeler Assets/Models/Belgeler/Materials/'a yazılır.
/// Python script'i yeniden çalıştırınca bunu da yeniden çalıştır; prefab'lar aynı yola yazıldığı için sahnelerdeki
/// kopyalar güncellenir.
/// </summary>
public static class StoryDocumentBuilder
{
    public const string Folder = "Assets/Models/Belgeler";
    private const string MatFolder = Folder + "/Materials";

    private struct Doc
    {
        public string name, mat, title, itemId;
        public bool wall;   // duvar tablosu: resim +Z'ye bakar, kenar malzemesi koyu çerçeve
        public Doc(string name, string mat, string title, string itemId = null, bool wall = false)
        { this.name = name; this.mat = mat; this.title = title; this.itemId = itemId; this.wall = wall; }
    }

    private static readonly Doc[] Docs =
    {
        new Doc("Gazete_MeridianOvgu", "Gazete_MeridianOvgu", "Gazete kupürü — 3 Ekim"),
        new Doc("NobetDefteri_Sayfa", "NobetDefteri_Sayfa", "Nöbet defterinden bir sayfa"),
        new Doc("Gazete_DenetciKayip", "Gazete_DenetciKayip", "Gazete kupürü — 17 Şubat"),
        new Doc("Mektup_Parca1", "Mektup", "Yırtık Mektup (Parça 1/3)", "mektup_parca_1"),
        new Doc("Mektup_Parca2", "Mektup", "Yırtık Mektup (Parça 2/3)", "mektup_parca_2"),
        new Doc("Mektup_Parca3", "Mektup", "Yırtık Mektup (Parça 3/3)", "mektup_parca_3"),
        new Doc("Voss_AraRapor", "Voss_AraRapor", "Gizli iç yazışma"),
        new Doc("Gazete_HastaneKapatildi", "Gazete_HastaneKapatildi", "Gazete kupürü — 21 Mart"),
        new Doc("Hana_Notu", "Hana_Notu", "Hana'nın notu"),
        new Doc("Jenerator_Talimat", "Jenerator_Talimat", "Jeneratör Çalıştırma Talimatı", "jenerator_talimati"),
        new Doc("Elektrik_Tablosu", "Elektrik_Tablosu", "Elektrik tablosu", wall: true),
    };

    // Ön yüz (+Y) kameraya, belgenin üstü (+Z) yukarı bakar.
    private static readonly Vector3 InspectRotation = new Vector3(-90f, 0f, 0f);
    // Duvar tablosu: ön yüz (+Z) kameraya.
    private static readonly Vector3 WallInspectRotation = new Vector3(0f, 180f, 0f);
    private const float ColliderThickness = 0.008f;

    public static string PrefabPath(string docName) => $"{Folder}/{docName}.prefab";

    [MenuItem("Hospital Escape/Model/Hikâye Belgesi Prefab'larını Kur")]
    public static void BuildAllMenu()
    {
        int n = BuildAll();
        Debug.Log($"[Belgeler] {n} prefab yazıldı: {Folder}");
    }

    public static int BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder(Folder, "Materials");

        int count = 0;
        foreach (var doc in Docs)
        {
            string modelPath = $"{Folder}/{doc.name}.obj";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var mf = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogWarning($"[Belgeler] Model bulunamadı: {modelPath} (önce Tools/generate_story_documents.py)");
                continue;
            }

            var mats = new[]
            {
                TextureMaterial(doc.mat + "_Front"),
                TextureMaterial(doc.mat + "_Back"),
                EdgeMaterial(doc.mat + "_Edge", doc.mat, doc.wall),
            };

            var go = new GameObject(doc.name);
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;

                Bounds b = mf.sharedMesh.bounds;
                var box = go.AddComponent<BoxCollider>();
                box.center = b.center;
                box.size = doc.wall ? b.size
                    : new Vector3(b.size.x, Mathf.Max(b.size.y, ColliderThickness), b.size.z);

                Inspectable insp = string.IsNullOrEmpty(doc.itemId)
                    ? go.AddComponent<Inspectable>()
                    : go.AddComponent<Pickup>();
                if (insp is Pickup pickup) pickup.itemId = doc.itemId;
                insp.displayName = doc.title;
                insp.startView = Inspectable.StartView.Ozel;
                insp.inspectRotation = doc.wall ? WallInspectRotation : InspectRotation;
                insp.rotationAxes = Inspectable.RotationAxes.Serbest;

                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(doc.name));
                count++;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
        AssetDatabase.SaveAssets();
        return count;
    }

    private static Material TextureMaterial(string matName)
    {
        string texPath = $"{Folder}/{matName}.png";
        if (AssetImporter.GetAtPath(texPath) is TextureImporter ti &&
            (ti.anisoLevel != 4 || ti.wrapMode != TextureWrapMode.Clamp))
        {
            ti.anisoLevel = 4;              // eğik bakışta yazı bulanmasın
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        var mat = LoadOrCreate(matName);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material EdgeMaterial(string matName, string docMat, bool wall = false)
    {
        // Kenar rengi: ön dokunun ortalama tonu yerine sabit kâğıt rengi yeterli
        var mat = LoadOrCreate(matName);
        mat.SetTexture("_BaseMap", null);
        mat.SetColor("_BaseColor", wall ? new Color32(52, 46, 40, 255)
            : docMat.StartsWith("Gazete")
            ? new Color32(226, 220, 200, 255)
            : new Color32(238, 234, 222, 255));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreate(string matName)
    {
        string path = $"{MatFolder}/{matName}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
        mat.SetFloat("_Smoothness", 0.08f);
        mat.SetFloat("_SpecularHighlights", 0f);
        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
