using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Bulmacaların durumunu (ör. karo dönüşleri) oyun oturumu boyunca hatırlar; odadan çıkıp dönünce bulmaca
/// bıraktığın gibi (çözüldüyse çözülmüş) kalır. Diske <see cref="SaveSystem"/> yazar (<see cref="All"/>, <see cref="Version"/>).
/// </summary>
public static class PuzzleMemory
{
    private static readonly Dictionary<string, int[]> States = new Dictionary<string, int[]>();

    // Fast Play (domain reload kapalı) static alanları sıfırlamaz; her oyun oturumunda temizle
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        States.Clear();
        Version = 0;
    }

    /// <summary>Her değişiklikte artar; kayıt sistemi "yazılacak yeni bir şey var mı?" diye buna bakar.</summary>
    public static int Version { get; private set; }

    /// <summary>Bütün durumlar (kayıt sistemi için; değiştirmeyin).</summary>
    public static IEnumerable<KeyValuePair<string, int[]>> All => States;

    /// <summary>Bütün bulmaca durumlarını siler (Yeni Oyun).</summary>
    public static void Clear()
    {
        States.Clear();
        Version++;
    }

    public static void Save(string key, int[] state)
    {
        if (States.TryGetValue(key, out int[] old) && SameState(old, state)) return;
        States[key] = (int[])state.Clone();
        Version++;
    }

    private static bool SameState(int[] a, int[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i]) return false;
        return true;
    }

    public static bool TryLoad(string key, out int[] state)
    {
        if (States.TryGetValue(key, out int[] saved))
        {
            state = (int[])saved.Clone();
            return true;
        }
        state = null;
        return false;
    }

    /// <summary>Sahne adı + hiyerarşi yolu; aynı sahnedeki iki bulmacanın adı aynı olmamalı.</summary>
    public static string KeyOf(Component component)
    {
        var path = new StringBuilder(component.name);
        for (Transform t = component.transform.parent; t != null; t = t.parent)
            path.Insert(0, t.name + "/");
        return component.gameObject.scene.name + ":" + path;
    }
}
