using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kayıttan dönerken envanter eşyalarını yeniden kurmak için her eşyanın (Pickup) bir kopyası.
/// Kopyalar sahnelerdeki eşyalardan editörde üretilir: Hospital Escape > Kayıt > Eşya Kataloğunu Kur.
/// Yeni bir eşya eklenince ya da bir eşyanın görünüşü değişince menüyü yeniden çalıştırın.
/// Dosya Resources'ta durur (<see cref="ResourcePath"/>); kopyaların kökü pasif kaydedilir, yani
/// oluşturulunca hiçbir script'i çalışmaz.
/// </summary>
public class ItemCatalog : ScriptableObject
{
    public const string ResourcePath = "Kayit/EsyaKatalogu";

    [Serializable]
    public class Entry
    {
        public string id;
        public GameObject prefab;
    }

    public List<Entry> entries = new List<Entry>();

    private static ItemCatalog cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cached = null;

    public static ItemCatalog Load()
    {
        if (cached == null) cached = Resources.Load<ItemCatalog>(ResourcePath);
        return cached;
    }

    public GameObject Find(string id)
    {
        foreach (Entry e in entries)
            if (e != null && e.id == id) return e.prefab;
        return null;
    }

    /// <summary>Eşyanın kopyasını verilen kökün altında pasif oluşturur; katalogda yoksa null.</summary>
    public Pickup Spawn(string id, Transform parent)
    {
        GameObject prefab = Find(id);
        if (prefab == null) return null;

        GameObject go = Instantiate(prefab, parent, false);
        go.SetActive(false);
        go.name = prefab.name;
        Pickup pickup = go.GetComponent<Pickup>();
        if (pickup == null)
        {
            Destroy(go);
            return null;
        }
        pickup.itemId = id;
        return pickup;
    }
}
