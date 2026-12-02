using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Mağaza ekran görüntüleri: Game görünümünü sabit bir çözünürlüğe alır ve
// Play'deyken arayüz dahil ekranı Docs/Magaza/Ekran/ altına PNG olarak yazar.
public static class StoreScreenshots
{
    public const int Width = 1920;
    public const int Height = 1080;

    public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "Magaza", "Ekran"));

    [MenuItem("Hospital Escape/Mağaza/Game Görünümünü 1920x1080 Yap")]
    public static void SetStoreSizeMenu()
    {
        Debug.Log("[StoreScreenshots] " + SetGameViewSize(Width, Height, "Magaza 1920x1080"));
    }

    [MenuItem("Hospital Escape/Mağaza/Ekran Görüntüsü Al (Play)")]
    public static void CaptureMenu()
    {
        Debug.Log("[StoreScreenshots] " + Capture(DateTime.Now.ToString("yyyyMMdd_HHmmss")));
    }

    public static string Capture(string name)
    {
        if (!EditorApplication.isPlaying) return "Play modunda değil";
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, name + ".png");
        ScreenCapture.CaptureScreenshot(path);
        return path;
    }

    // Game görünümüne özel sabit çözünürlük ekler (yoksa) ve onu seçer. Unity'nin iç API'si; reflection ile.
    public static string SetGameViewSize(int w, int h, string label)
    {
        try
        {
            Assembly asm = typeof(Editor).Assembly;
            Type sizesType = asm.GetType("UnityEditor.GameViewSizes");
            Type singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            object sizes = singleton.GetProperty("instance").GetValue(null);
            object group = sizesType.GetMethod("GetGroup").Invoke(sizes, new object[] { (int)GameViewSizes_CurrentGroup(sizesType, sizes) });

            Type sizeType = asm.GetType("UnityEditor.GameViewSize");
            Type sizeKind = asm.GetType("UnityEditor.GameViewSizeType");
            MethodInfo getTotal = group.GetType().GetMethod("GetTotalCount");
            MethodInfo getSize = group.GetType().GetMethod("GetGameViewSize");
            int total = (int)getTotal.Invoke(group, null);
            int index = -1;
            for (int i = 0; i < total; i++)
            {
                object s = getSize.Invoke(group, new object[] { i });
                int sw = (int)sizeType.GetProperty("width").GetValue(s);
                int sh = (int)sizeType.GetProperty("height").GetValue(s);
                string kind = sizeType.GetProperty("sizeType").GetValue(s).ToString();
                if (sw == w && sh == h && kind == "FixedResolution") { index = i; break; }
            }
            if (index < 0)
            {
                ConstructorInfo ctor = sizeType.GetConstructor(new[] { sizeKind, typeof(int), typeof(int), typeof(string) });
                object fixedRes = Enum.Parse(sizeKind, "FixedResolution");
                object newSize = ctor.Invoke(new object[] { fixedRes, w, h, label });
                group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
                index = (int)getTotal.Invoke(group, null) - 1;
            }

            Type gvType = asm.GetType("UnityEditor.GameView");
            EditorWindow gv = EditorWindow.GetWindow(gvType);
            BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo select = gvType.GetMethod("SizeSelectionCallback", f);
            if (select != null) select.Invoke(gv, new object[] { index, null });
            else
            {
                PropertyInfo p = gvType.GetProperty("selectedSizeIndex", f);
                if (p == null) return "Game görünümünde boyut seçme API'si bulunamadı";
                p.SetValue(gv, index);
            }
            gv.Repaint();
            return string.Format("Game görünümü {0}x{1} (indeks {2})", w, h, index);
        }
        catch (Exception e)
        {
            return "Boyut ayarlanamadı: " + e.Message;
        }
    }

    static int GameViewSizes_CurrentGroup(Type sizesType, object sizes)
    {
        PropertyInfo p = sizesType.GetProperty("currentGroupType");
        return p != null ? (int)p.GetValue(sizes) : (int)GameViewSizeGroupType.Standalone;
    }
}
