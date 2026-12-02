using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Egzozdan çıkan low poly duman topakları. <see cref="Puff"/> her çağrıldığında birkaç gri topak (düz gölgeli
/// ikosahedron) nesnenin yerel +Y yönünde yükselir, büyür, yana kayar ve solar. Collider yoktur, tıklamayı engellemez.
/// Renk/saydamlık MaterialPropertyBlock ile (<c>_BaseColor</c>); malzeme saydam olmalı (Assets/Materials/JeneratorDuman.mat).
/// </summary>
[DisallowMultipleComponent]
public class ExhaustSmoke : MonoBehaviour
{
    [Tooltip("Saydam malzeme (URP Lit, Surface Type = Transparent).")]
    public Material material;

    [Header("Topak")]
    public Color darkColor = new Color(0.10f, 0.10f, 0.10f, 0.85f);
    public Color lightColor = new Color(0.42f, 0.42f, 0.43f, 0.55f);

    [Tooltip("Ömür (sn).")]
    public float lifetime = 2.6f;

    [Tooltip("Başlangıç ve bitiş çapı (metre, dünya).")]
    public float startSize = 0.07f;
    public float endSize = 0.34f;

    [Tooltip("Başlangıç yükselme hızı (m/sn); zamanla yavaşlar.")]
    public float riseSpeed = 0.6f;

    [Tooltip("Rastgele yana kayma hızı (m/sn).")]
    public float drift = 0.12f;

    [Tooltip("Aynı anda en fazla topak sayısı.")]
    public int maxPuffs = 32;

    private class PuffState
    {
        public Transform t;
        public MeshRenderer r;
        public float age, life, size, spin;
        public Vector3 velocity, axis;
        public Color color;
    }

    private static Mesh puffMesh;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private readonly List<PuffState> puffs = new List<PuffState>();
    private readonly List<(float time, float darkness)> queued = new List<(float, float)>();
    private MaterialPropertyBlock block;

    /// <summary>Kısa bir duman patlaması: <paramref name="count"/> topak, ~0.4 sn içinde. darkness 0 = açık gri, 1 = kara.</summary>
    public void Puff(int count, float darkness)
    {
        for (int i = 0; i < count; i++)
            queued.Add((Time.time + Random.Range(0f, 0.4f) * (i == 0 ? 0f : 1f), darkness));
    }

    private void Update()
    {
        for (int i = queued.Count - 1; i >= 0; i--)
        {
            if (queued[i].time > Time.time) continue;
            Spawn(queued[i].darkness);
            queued.RemoveAt(i);
        }

        Vector3 up = transform.up;
        foreach (PuffState p in puffs)
        {
            if (!p.t.gameObject.activeSelf) continue;
            p.age += Time.deltaTime;
            float k = p.age / p.life;
            if (k >= 1f)
            {
                p.t.gameObject.SetActive(false);
                continue;
            }

            // Yükselir ve yavaşlar, hafif yukarı kaldırma kuvveti hep var
            p.velocity = Vector3.Lerp(p.velocity, up * (riseSpeed * 0.25f) + p.axis * drift * 0.3f, Time.deltaTime * 1.2f);
            p.t.position += p.velocity * Time.deltaTime;
            p.t.Rotate(p.axis, p.spin * Time.deltaTime, Space.World);

            float size = Mathf.Lerp(startSize, endSize, 1f - (1f - k) * (1f - k)) * p.size;
            p.t.localScale = Vector3.one * (size / Mathf.Max(transform.lossyScale.x, 0.0001f));

            // Hızla belirir, yavaşça solar
            float alpha = Mathf.Clamp01(k / 0.08f) * (1f - k) * (1f - k);
            Color c = p.color;
            c.a *= alpha;
            block.SetColor(BaseColorId, c);
            p.r.SetPropertyBlock(block);
        }
    }

    private void Spawn(float darkness)
    {
        if (block == null) block = new MaterialPropertyBlock();
        PuffState p = null;
        foreach (PuffState q in puffs)
            if (!q.t.gameObject.activeSelf) { p = q; break; }

        if (p == null)
        {
            if (puffs.Count >= maxPuffs) return;
            var go = new GameObject("Duman");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = PuffMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            p = new PuffState { t = go.transform, r = r };
            puffs.Add(p);
        }

        p.age = 0f;
        p.life = lifetime * Random.Range(0.8f, 1.2f);
        p.size = Random.Range(0.75f, 1.25f);
        p.spin = Random.Range(-60f, 60f);
        p.axis = Random.onUnitSphere;
        p.velocity = transform.up * riseSpeed * Random.Range(0.8f, 1.2f) + Random.insideUnitSphere * drift;
        p.color = Color.Lerp(lightColor, darkColor, Mathf.Clamp01(darkness + Random.Range(-0.1f, 0.1f)));
        p.t.position = transform.position + Random.insideUnitSphere * startSize * 0.3f;
        p.t.rotation = Random.rotation;
        p.t.localScale = Vector3.zero;
        p.t.gameObject.SetActive(true);
    }

    // Düz gölgeli ikosahedron (her yüz kendi köşeleriyle)
    private static Mesh PuffMesh()
    {
        if (puffMesh != null) return puffMesh;

        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] v =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
        };
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        var verts = new Vector3[f.Length];
        var tris = new int[f.Length];
        float scale = 0.5f / v[0].magnitude; // çap 1
        for (int i = 0; i < f.Length; i++)
        {
            verts[i] = v[f[i]] * scale;
            tris[i] = i;
        }
        // Unity sol elli: sarımı ters çevir ki yüzler dışa baksın
        for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);

        puffMesh = new Mesh { name = "DumanTopagi", vertices = verts, triangles = tris };
        puffMesh.RecalculateNormals();
        puffMesh.RecalculateBounds();
        return puffMesh;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.gray;
        Gizmos.DrawLine(transform.position, transform.position + transform.up * 0.3f);
        Gizmos.DrawWireSphere(transform.position, startSize * 0.5f);
    }
}
