using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using AtlasRect = ArchiveCardViewer.AtlasRect;
using ArchiveData = ArchiveCardViewer.ArchiveData;
using DrawerEntry = ArchiveCardViewer.DrawerEntry;
using LetterEntry = ArchiveCardViewer.LetterEntry;
using MeshBuilder = OpenableClosetBuilder.MeshBuilder;

/// <summary>
/// Seçili rafı (shelf_054, 2 sütun x 4 sıra) arşive çevirir: bölmeleri modelden ölçer, her bölmeye harf aralığı etiketli kayan
/// bir çekmece koyar (OpenableDrawer), içine harf sekmeli kâğıt destelerini dizer (ArchiveTab), raf ve çekmece görünüşlerini
/// ve FocusZone'u ekler. Harf aralıkları, kartlar ve dokular Tools/generate_archive_files.py'den gelir (ArsivDosyalari.*).
/// Sıra, odadan bakınca soldan sağa ve yukarıdan aşağıyadır; ilk bölme A ile başlar, son bölme Z ile biter.
/// Yeniden çalıştırılırsa çekmeceler yeniden kurulur; var olan görünüşler ve Focus_ bölgesi olduğu gibi korunur.
/// </summary>
public static class ArchiveShelfBuilder
{
    private const string MenuPath = "Hospital Escape/Bulmaca/Seçili Rafı Arşiv Çekmeceli Yap";
    private const string OutDir = "Assets/Models/Arsiv";
    private const string AtlasPath = "Assets/Textures/ArsivDosyalari.png";
    private const string PortraitsPath = "Assets/Textures/ArsivPortreler.png";
    private const string ManifestPath = "Assets/Textures/ArsivDosyalari.json";
    private const string MaterialPath = "Assets/Materials/ArsivDosyalari.mat";
    private const string PaperMaterialPath = "Assets/Materials/ArsivKagitlar.mat";
    private const string RootName = "ArsivCekmeceleri";

    // Palet sırası generate_archive_files.py ile aynı
    private const int ColorBody = 0, ColorInner = 1, ColorHandle = 2, ColorFrame = 3, ColorCard = 4, ColorFirstSheet = 5, SheetColors = 3;

    private const float SideGap = 0.004f;        // ön panel ile bölme kenarı arasındaki boşluk
    private const float FrontProud = 0.004f;     // ön panelin raf tablasının önüne taşması
    private const float FrontThickness = 0.015f;
    private const float BackClearance = 0.008f;  // kutu ile rafın arka paneli arasındaki boşluk
    private const float Wall = 0.006f;
    private const float WallHeight = 0.2f;       // kutu duvarları; sekmeler üstünden görünsün diye alçak
    private const float OpenDistance = 0.31f;

    private const float LabelWidth = 0.15f, LabelHeight = 0.075f;
    private const float LabelRise = 0.075f;      // etiketin bölme ortasından yukarı kayması
    private const float HandleDrop = 0.055f;     // kulbun bölme ortasından aşağı kayması

    private const float StackHalfWidth = 0.165f;
    private const float FirstStackDepth = 0.105f; // üstten bakınca ilk sekme ön panelin arkasında kalmasın
    private const float StacksDepth = 0.24f;      // tüm harf destelerinin kapladığı derinlik
    private const float DividerThickness = 0.004f;
    private const float SheetThickness = 0.005f;
    private const float SheetSpacing = 0.008f;
    private const float SheetDrop = 0.004f;       // kâğıtlar ayraç kartının üst kenarından bu kadar alçak
    private const float SheetJitter = 0.006f;     // kâğıt yüksekliklerinin düzensizliği
    private const float TabWidth = 0.09f, TabHeight = 0.036f;
    private const float TabSlack = 0.005f;        // sekmeye tıklamayı kolaylaştıran collider payı
    private const float TabHeadroom = 0.04f;      // sekme tepesi ile ön panelin üst kenarı arası
    private static readonly float[] TabSlots = { 0.11f, 0f, -0.11f }; // odadan bakınca sol, orta, sağ

    private const float RackViewSize = 0.98f, DrawerViewSize = 0.28f;
    private const float DesignAspect = 16f / 9f; // görünüşler bu en-boy oranında duvarın dışını göstermeyecek şekilde kaydırılır
    private const float PaperBrightness = 0.85f; // kâğıtlar Unlit: karanlıkta da sekmeler okunur

    private struct Bay
    {
        public float xMin, xMax, yMin, yMax;
    }

    [MenuItem(MenuPath)]
    private static void BuildSelected()
    {
        GameObject root = Build(Selection.activeGameObject, out string error);
        if (root == null)
        {
            EditorUtility.DisplayDialog("Arşiv Rafı", error, "Tamam");
            return;
        }
        Selection.activeGameObject = root;
    }

    [MenuItem(MenuPath, true)]
    private static bool Validate()
    {
        GameObject go = Selection.activeGameObject;
        return go != null && go.scene.IsValid() && go.GetComponent<MeshFilter>() != null;
    }

    public static GameObject Build(GameObject shelf, out string error)
    {
        error = null;
        Transform t = shelf.transform;
        if (!OpenableClosetBuilder.IsUniform(t.lossyScale))
        {
            error = "Rafın ölçeği eşit değil; çekmeceler çarpılır.";
            return null;
        }

        var rig = Object.FindAnyObjectByType<CameraRig>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        CameraView backView = FrontRoomView(t);
        if (cam == null || backView == null)
        {
            error = "Sahnede CameraRig veya rafa önden bakan oda görünüşü yok.";
            return null;
        }

        var textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestPath);
        if (textAsset == null)
        {
            error = $"{ManifestPath} yok. Önce Tools/generate_archive_files.py çalıştırın.";
            return null;
        }
        var manifest = JsonUtility.FromJson<ArchiveData>(textAsset.text);

        Mesh src = shelf.GetComponent<MeshFilter>().sharedMesh;
        if (!OpenableClosetBuilder.TryReadMesh(src, out Vector3[] v, out _, out int[] tri))
        {
            error = OpenableClosetBuilder.MeshNotReadableMessage;
            return null;
        }
        if (!MeasureBays(v, tri, out List<Bay> bays, out float frontZ, out float backZ) || bays.Count != manifest.drawers.Length)
        {
            error = $"Raf {manifest.drawers.Length} bölmeli görünmüyor (bulunan: {bays.Count}). Araç, ön yüzü +Z olan dikmeler ve tablalar arar.";
            return null;
        }

        Undo.SetCurrentGroupName("Arşiv Rafı");
        int group = Undo.GetCurrentGroup();

        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Models", "Arsiv");
        Texture2D portraits = ImportPortraits();
        Texture2D atlas = ImportAtlas();
        Material material = CreateBodyMaterial(atlas);
        Material paperMaterial = CreatePaperMaterial(atlas);

        Transform oldRoot = t.Find(RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);

        var root = new GameObject(RootName) { layer = shelf.layer };
        Undo.RegisterCreatedObjectUndo(root, RootName);
        root.transform.SetParent(t, false);
        var viewer = root.AddComponent<ArchiveCardViewer>();
        viewer.dataFile = textAsset;
        viewer.portraits = portraits;

        Transform viewsRoot = backView.transform.parent;
        Vector2 walls = MeasureWalls(t, frontZ);

        // Odak bölgesi: rafı ve açık çekmeceleri sarar; odadan tıklamalar çekmeceyi açmadan önce rafa odaklanır
        Transform zone = viewsRoot.Find("Focus_" + RootName);
        bool newZone = zone == null;
        if (newZone)
        {
            zone = new GameObject("Focus_" + RootName).transform;
            Undo.RegisterCreatedObjectUndo(zone.gameObject, zone.name);
            zone.SetParent(viewsRoot, false);
        }

        // Raf görünüşü: tüm raf (açık çekmeceler dahil) ekrana sığar
        Quaternion rackRotation = t.rotation * Quaternion.Euler(30f, 180f, 0f);
        Vector3 rackTarget = KeepInsideWalls(t.TransformPoint(new Vector3(0f, 0.85f, frontZ)), RackViewSize, t, walls);
        CameraView rackView = FindOrCreateView("View_Odak_ArsivRafi", viewsRoot, rackTarget, 4f, rackRotation, cam, RackViewSize, zone);
        if (rackView.back == null) rackView.back = backView;

        int drawers = 0;
        for (int i = 0; i < bays.Count; i++)
        {
            DrawerEntry entry = manifest.drawers[i];
            OpenableDrawer drawer = BuildDrawer(root.transform, bays[i], manifest, entry, frontZ, backZ, material, paperMaterial);
            drawers++;

            // Açılınca yakın plana geçilir (sekmeler seçilsin), kapanınca raf görünüşüne dönülür
            Quaternion rotation = t.rotation * Quaternion.Euler(45f, 180f, 0f);
            Vector3 target = KeepInsideWalls(drawer.transform.TransformPoint(new Vector3(0f, -0.02f, OpenDistance - 0.16f)), DrawerViewSize, t, walls);
            CameraView close = FindOrCreateView("View_Odak_Arsiv_" + entry.label, viewsRoot, target, 3.2f, rotation, cam, DrawerViewSize, drawer.transform);
            if (close.back == null) close.back = rackView;
            UnityEventTools.AddObjectPersistentListener<CameraView>(drawer.onOpen, rig.GoTo, close);
            UnityEventTools.AddObjectPersistentListener<CameraView>(drawer.onClose, rig.GoTo, rackView);

            BuildTabs(drawer, entry, viewer, close);
        }

        if (newZone)
        {
            Bounds rack = src.bounds;
            float zoneFront = frontZ + OpenDistance + 0.05f;
            zone.SetPositionAndRotation(t.position, t.rotation);
            var box = zone.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(rack.center.x, rack.center.y, (rack.min.z + zoneFront) * 0.5f);
            box.size = new Vector3(rack.size.x + 0.02f, rack.size.y + 0.02f, zoneFront - rack.min.z);
            zone.gameObject.AddComponent<FocusZone>().view = rackView;
        }

        EditorSceneManager.MarkSceneDirty(shelf.scene);
        Undo.CollapseUndoOperations(group);
        Debug.Log($"[Arşiv Rafı] {drawers} çekmece kuruldu, görünüş: {rackView.name}.", root);
        return root;
    }

    // Kullanıcının ayarladığı görünüşe dokunulmaz; yoksa yenisi kurulur
    private static CameraView FindOrCreateView(string viewName, Transform parent, Vector3 target, float distance, Quaternion rotation, Camera cam, float size, Transform lookAt)
    {
        Transform existing = parent.Find(viewName);
        if (existing != null)
        {
            var existingVcam = existing.GetComponent<Unity.Cinemachine.CinemachineCamera>();
            if (existingVcam != null)
            {
                Undo.RecordObject(existingVcam, "LookAt");
                existingVcam.LookAt = lookAt; // eski nesne silinince bağlantısı kopmasın
            }
            return existing.GetComponent<CameraView>();
        }
        return CameraViewTools.CreateView(viewName, parent, target - rotation * Vector3.forward * distance, rotation, cam, size, lookAt, 0);
    }

    // ---------------------------------------------------------------- Rafı ölçme

    // Dikmeler (uzun, dar +Z yüzleri) sütunları, tablalar (geniş, alçak +Z yüzleri) sıraları ayırır
    private static bool MeasureBays(Vector3[] v, int[] tri, out List<Bay> bays, out float frontZ, out float backZ)
    {
        var posts = new List<Vector2>();
        var boards = new List<Vector2>();
        frontZ = float.MaxValue;
        backZ = float.MinValue;

        for (int i = 0; i < tri.Length; i += 3)
        {
            Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
            if (Vector3.Cross(b - a, c - a).normalized.z < 0.9f) continue;
            var f = new Bounds(a, Vector3.zero);
            f.Encapsulate(b);
            f.Encapsulate(c);

            if (f.size.x > 0.5f && f.size.y > 1f)
            {
                backZ = Mathf.Max(backZ, f.center.z);
            }
            else if (f.size.y > 1f)
            {
                AddSpan(posts, f.min.x, f.max.x);
            }
            else if (f.size.x > 0.5f && f.size.y < 0.1f)
            {
                AddSpan(boards, f.min.y, f.max.y);
                frontZ = Mathf.Min(frontZ, f.center.z);
            }
        }

        bays = new List<Bay>();
        if (posts.Count < 2 || boards.Count < 2 || backZ == float.MinValue) return false;

        // Odadan bakınca sol yerel +X'tir; yukarıdan aşağıya, soldan sağa
        posts.Sort((p, q) => q.x.CompareTo(p.x));
        boards.Sort((p, q) => q.x.CompareTo(p.x));
        for (int row = 0; row + 1 < boards.Count; row++)
        {
            for (int col = 0; col + 1 < posts.Count; col++)
            {
                bays.Add(new Bay
                {
                    xMin = posts[col + 1].y,
                    xMax = posts[col].x,
                    yMin = boards[row + 1].y,
                    yMax = boards[row].x
                });
            }
        }
        return true;
    }

    private static void AddSpan(List<Vector2> spans, float min, float max)
    {
        foreach (Vector2 s in spans)
            if (Mathf.Abs(s.x - min) < 0.002f && Mathf.Abs(s.y - max) < 0.002f) return;
        spans.Add(new Vector2(min, max));
    }

    // Rafın önüne en çok "karşıdan" bakan oda görünüşü
    private static CameraView FrontRoomView(Transform shelf)
    {
        CameraView best = null;
        float bestScore = float.MinValue;
        foreach (CameraView view in Object.FindObjectsByType<CameraView>())
        {
            if (view.IsFocusView) continue;
            float score = -Vector3.Dot(CameraViewTools.Flat(view.transform.forward), shelf.forward);
            if (score > bestScore)
            {
                bestScore = score;
                best = view;
            }
        }
        return best;
    }

    // Rafın önünden yanlara ışın atıp odanın duvarlarını bulur: yerel X ekseninde (min, max) uzaklık; duvar yoksa sonsuz
    private static Vector2 MeasureWalls(Transform shelf, float frontZ)
    {
        Physics.SyncTransforms();
        Vector3 origin = shelf.TransformPoint(new Vector3(0f, 1f, frontZ + 0.5f));
        return new Vector2(-WallDistance(origin, -shelf.right), WallDistance(origin, shelf.right));
    }

    private static float WallDistance(Vector3 origin, Vector3 direction)
    {
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<HideableWall>() != null) nearest = Mathf.Min(nearest, hit.distance);
        }
        return nearest;
    }

    // Görünüşün merkezini, ekranın yan kenarı duvarı geçmeyecek kadar odaya doğru kaydırır
    private static Vector3 KeepInsideWalls(Vector3 target, float orthoSize, Transform shelf, Vector2 walls)
    {
        float halfWidth = orthoSize * DesignAspect;
        float min = walls.x + halfWidth, max = walls.y - halfWidth;
        if (min > max) return target;
        float along = Vector3.Dot(target - shelf.position, shelf.right);
        return target + shelf.right * (Mathf.Clamp(along, min, max) - along);
    }

    // ---------------------------------------------------------------- Çekmece

    // Pivot ön yüzün ortasında; yerel +Z dışarı. Yeniden kurulursa mesh dosyalarının üzerine yazılır
    private static OpenableDrawer BuildDrawer(Transform root, Bay bay, ArchiveData manifest, DrawerEntry entry,
        float frontZ, float backZ, Material material, Material paperMaterial)
    {
        float halfW = (bay.xMax - bay.xMin) * 0.5f - SideGap;
        float halfH = (bay.yMax - bay.yMin) * 0.5f - SideGap;
        float depth = frontZ + FrontProud - backZ - BackClearance;
        string suffix = entry.label;

        var mb = new MeshBuilder(Vector3.one);
        Vector2 body = Uv(manifest, manifest.palette[ColorBody]);
        Vector2 inner = Uv(manifest, manifest.palette[ColorInner]);
        Vector2 handle = Uv(manifest, manifest.palette[ColorHandle]);
        Vector2 frame = Uv(manifest, manifest.palette[ColorFrame]);

        // Ön panel
        Box(mb, new Vector3(-halfW, -halfH, -FrontThickness), new Vector3(halfW, halfH, 0f), body);

        // Kutu: taban, yanlar, arka
        float inset = halfW - 0.006f;
        float floor = -halfH + 0.002f;
        float top = floor + WallHeight;
        Box(mb, new Vector3(-inset, floor, -depth), new Vector3(inset, floor + Wall, -FrontThickness), inner);
        Box(mb, new Vector3(-inset, floor + Wall, -depth), new Vector3(-inset + Wall, top, -FrontThickness), inner);
        Box(mb, new Vector3(inset - Wall, floor + Wall, -depth), new Vector3(inset, top, -FrontThickness), inner);
        Box(mb, new Vector3(-inset + Wall, floor + Wall, -depth), new Vector3(inset - Wall, top, -depth + Wall), inner);

        // Etiket çerçevesi + etiket
        float labelHalfW = LabelWidth * 0.5f, labelHalfH = LabelHeight * 0.5f;
        Box(mb, new Vector3(-labelHalfW - 0.006f, LabelRise - labelHalfH - 0.006f, 0f),
            new Vector3(labelHalfW + 0.006f, LabelRise + labelHalfH + 0.006f, 0.003f), frame);
        Textured(mb, manifest, entry.labelRect, 0f, LabelRise, 0.0035f, labelHalfW, labelHalfH);

        // Kulp: iki ayak ve bir çubuk
        const float handleHalf = 0.055f;
        Box(mb, new Vector3(-handleHalf, -HandleDrop - 0.007f, 0f), new Vector3(-handleHalf + 0.012f, -HandleDrop + 0.007f, 0.016f), handle);
        Box(mb, new Vector3(handleHalf - 0.012f, -HandleDrop - 0.007f, 0f), new Vector3(handleHalf, -HandleDrop + 0.007f, 0.016f), handle);
        Box(mb, new Vector3(-handleHalf, -HandleDrop - 0.007f, 0.016f), new Vector3(handleHalf, -HandleDrop + 0.007f, 0.024f), handle);

        Mesh drawerMesh = OpenableClosetBuilder.SaveOrReplaceMesh(mb.ToMesh("Cekmece_" + suffix), $"{OutDir}/Cekmece_{suffix}.asset");

        var go = new GameObject("Cekmece_" + suffix) { layer = root.gameObject.layer };
        Undo.RegisterCreatedObjectUndo(go, go.name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3((bay.xMin + bay.xMax) * 0.5f, (bay.yMin + bay.yMax) * 0.5f, frontZ + FrontProud);
        go.AddComponent<MeshFilter>().sharedMesh = drawerMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;

        // Çekmecenin kendi şekli: ön panele ve duvarlara tıklamak açar/kapatır, içindeki harf gruplarına tıklama önce onlara ulaşır
        go.AddComponent<MeshCollider>().sharedMesh = drawerMesh;

        var drawer = go.AddComponent<OpenableDrawer>();
        drawer.slideAxis = Vector3.forward;
        drawer.openDistance = OpenDistance;

        BuildStacks(go.transform, manifest, entry, suffix, floor + Wall, halfH - TabHeadroom, paperMaterial);
        return drawer;
    }

    // Kâğıt desteleri tek mesh'tir (çekmecenin child'ı, collider'sız): her harfe ayraç kartı + sekme, arkasında birkaç kâğıt
    private static void BuildStacks(Transform drawer, ArchiveData manifest, DrawerEntry entry, string suffix, float floorY, float tabTop, Material material)
    {
        var mb = new MeshBuilder(Vector3.one);
        Vector2 cardColor = Uv(manifest, manifest.palette[ColorCard]);
        float bodyTop = tabTop - TabHeight;
        float groupDepth = StacksDepth / entry.letters.Length;
        int sheetIndex = 0;

        for (int i = 0; i < entry.letters.Length; i++)
        {
            LetterEntry letter = entry.letters[i];
            float z = StackFront(i, groupDepth);
            float tabX = TabSlots[letter.tabSlot];

            Box(mb, new Vector3(-StackHalfWidth, floorY, z - DividerThickness), new Vector3(StackHalfWidth, bodyTop, z), cardColor);
            Box(mb, new Vector3(tabX - TabWidth * 0.5f, bodyTop, z - DividerThickness), new Vector3(tabX + TabWidth * 0.5f, tabTop, z), cardColor);
            Textured(mb, manifest, letter.tabRect, tabX, bodyTop + TabHeight * 0.5f, z + 0.0005f, TabWidth * 0.5f, TabHeight * 0.5f);

            // Sabit düzensizlik; yeniden kurulumda değişmez
            int sheets = Mathf.Max(1, Mathf.FloorToInt((groupDepth - DividerThickness - SheetThickness) / SheetSpacing));
            for (int s = 0; s < sheets; s++, sheetIndex++)
            {
                float sheetZ = z - DividerThickness - 0.001f - s * SheetSpacing;
                float sheetTop = bodyTop - SheetDrop - Mathf.Repeat(sheetIndex * 0.618f, 1f) * SheetJitter;
                Vector2 color = Uv(manifest, manifest.palette[ColorFirstSheet + sheetIndex % SheetColors]);
                Box(mb, new Vector3(-StackHalfWidth, floorY, sheetZ - SheetThickness), new Vector3(StackHalfWidth, sheetTop, sheetZ), color);
            }
        }

        var go = new GameObject("Dosyalar") { layer = drawer.gameObject.layer };
        Undo.RegisterCreatedObjectUndo(go, go.name);
        go.transform.SetParent(drawer, false);
        go.AddComponent<MeshFilter>().sharedMesh = OpenableClosetBuilder.SaveOrReplaceMesh(mb.ToMesh("Dosyalar_" + suffix), $"{OutDir}/Dosyalar_{suffix}.asset");
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static float StackFront(int index, float groupDepth) => -FirstStackDepth - index * groupDepth;

    // Her harfe iki collider: kâğıtların gövdesi (sekme hizasının altında kalır ki arkadaki sekmeyi örtmesin) ve sekmenin kendisi
    private static void BuildTabs(OpenableDrawer drawer, DrawerEntry entry, ArchiveCardViewer viewer, CameraView closeView)
    {
        float halfH = drawer.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
        float floorY = drawer.GetComponent<MeshFilter>().sharedMesh.bounds.min.y + 0.002f + Wall;
        float tabTop = halfH - TabHeadroom;
        float bodyTop = tabTop - TabHeight;
        float groupDepth = StacksDepth / entry.letters.Length;

        for (int i = 0; i < entry.letters.Length; i++)
        {
            LetterEntry letter = entry.letters[i];
            float z = StackFront(i, groupDepth);
            float tabX = TabSlots[letter.tabSlot];

            var go = new GameObject("Harf_" + letter.letter) { layer = drawer.gameObject.layer };
            Undo.RegisterCreatedObjectUndo(go, go.name);
            go.transform.SetParent(drawer.transform, false);

            var stack = go.AddComponent<BoxCollider>();
            stack.center = new Vector3(0f, (floorY + bodyTop) * 0.5f, z - groupDepth * 0.5f);
            stack.size = new Vector3(StackHalfWidth * 2f, bodyTop - floorY, groupDepth);

            var tab = go.AddComponent<BoxCollider>();
            tab.center = new Vector3(tabX, bodyTop + TabHeight * 0.5f, z - DividerThickness * 0.5f);
            tab.size = new Vector3(TabWidth + TabSlack * 2f, TabHeight + TabSlack * 2f, DividerThickness + TabSlack * 2f);

            var archiveTab = go.AddComponent<ArchiveTab>();
            archiveTab.viewer = viewer;
            archiveTab.letter = letter.letter;
            archiveTab.onlyInView = closeView;
        }
    }

    // ---------------------------------------------------------------- Mesh yardımcıları

    private static void Box(MeshBuilder mb, Vector3 min, Vector3 max, Vector2 uv)
    {
        OpenableDrawerBuilder.Box(mb, min, max, Vector3.zero, uv);
    }

    // +Z'ye bakan dokulu dörtgen. Odadan bakınca sağ yerel -X olduğu için U, -X yönünde artar (yazı aynalı çıkmasın)
    private static void Textured(MeshBuilder mb, ArchiveData manifest, AtlasRect rect, float x, float y, float z, float halfW, float halfH)
    {
        const float inset = 1.5f; // komşu hücreden renk taşmasın
        float u0 = (rect.x + inset) / manifest.atlasWidth, u1 = (rect.x + rect.w - inset) / manifest.atlasWidth;
        float v1 = 1f - (rect.y + inset) / manifest.atlasHeight, v0 = 1f - (rect.y + rect.h - inset) / manifest.atlasHeight;
        mb.Quad(new Vector3(x + halfW, y - halfH, z), new Vector3(x - halfW, y - halfH, z),
            new Vector3(x - halfW, y + halfH, z), new Vector3(x + halfW, y + halfH, z), Vector3.forward,
            new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
    }

    // Hücrenin ortası (düz renk)
    private static Vector2 Uv(ArchiveData manifest, AtlasRect rect)
    {
        return new Vector2((rect.x + rect.w * 0.5f) / manifest.atlasWidth, 1f - (rect.y + rect.h * 0.5f) / manifest.atlasHeight);
    }

    private static Texture2D ImportAtlas()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
    }

    // Çekmece gövdesi odanın ışığına uyar
    private static Material CreateBodyMaterial(Texture2D atlas)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.SetTexture("_BaseMap", atlas);
        material.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // Unlit: Lit'in _EMISSION anahtarı editörde geri kapanıyor (bkz. WindowCookieBuilder)
    private static Material CreatePaperMaterial(Texture2D atlas)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(PaperMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, PaperMaterialPath);
        }
        material.SetTexture("_BaseMap", atlas);
        material.SetColor("_BaseColor", new Color(PaperBrightness, PaperBrightness, PaperBrightness));
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D ImportPortraits()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(PortraitsPath);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(PortraitsPath);
    }
}
