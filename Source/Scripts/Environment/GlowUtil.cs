using UnityEngine;

/// <summary>
/// Renderer'ların belirli malzeme yuvalarını (submesh) MaterialPropertyBlock ile ışıtır. URP malzeme doğrulaması siyah
/// emisyonlu malzemede <c>_EMISSION</c>'ı kapattığından <see cref="Prepare"/> o yuvalara emisyonu açık kopya atar.
/// </summary>
public static class GlowUtil
{
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static MaterialPropertyBlock block;

    /// <summary>Adı <paramref name="materialName"/>'i içeren malzeme yuvalarının indeksleri (boşsa hepsi).</summary>
    public static int[] Slots(Renderer r, string materialName)
    {
        if (r == null) return new int[0];
        Material[] mats = r.sharedMaterials;
        var list = new System.Collections.Generic.List<int>();
        for (int i = 0; i < mats.Length; i++)
            if (string.IsNullOrEmpty(materialName) || (mats[i] != null && mats[i].name.Contains(materialName))) list.Add(i);
        return list.ToArray();
    }

    /// <summary>Verilen yuvalara emisyonu açık malzeme kopyası atar (bir kez).</summary>
    public static void Prepare(Renderer r, int[] slots)
    {
        if (r == null || slots == null || slots.Length == 0) return;
        Material[] mats = r.sharedMaterials;
        bool changed = false;
        foreach (int i in slots)
        {
            Material m = mats[i];
            if (m == null || m.name.EndsWith("(Isik)")) continue;
            m = new Material(m) { name = m.name + " (Isik)" };
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (m.HasProperty(EmissionId)) m.SetColor(EmissionId, Color.black);
            mats[i] = m;
            changed = true;
        }
        if (changed) r.sharedMaterials = mats;
    }

    /// <summary>Yuvaların emisyonunu ayarlar. <paramref name="baseColor"/> verilirse taban rengi de değişir (LED).</summary>
    public static void Set(Renderer r, int[] slots, Color emission, Color? baseColor = null)
    {
        if (r == null || slots == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        foreach (int i in slots)
        {
            r.GetPropertyBlock(block, i);
            block.SetColor(EmissionId, emission);
            if (baseColor.HasValue) block.SetColor(BaseColorId, baseColor.Value);
            r.SetPropertyBlock(block, i);
        }
    }

    /// <summary>LED gibi küçük parçalar: taban rengi emisyonun tonuna çekilir, sönükken koyu gri.</summary>
    public static void SetLed(Renderer r, int[] slots, Color emission)
    {
        float m = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b));
        Color baseColor = m > 0.001f ? new Color(emission.r / m, emission.g / m, emission.b / m) * 0.8f
                                     : new Color(0.06f, 0.06f, 0.06f);
        Set(r, slots, emission, baseColor);
    }
}
