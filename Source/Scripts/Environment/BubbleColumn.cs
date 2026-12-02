using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sıvı dolu bir tüpte yükselen kabarcıklar. Sıvının mesh sınırları dik bir silindir sayılır; kabarcıklar
/// (küçük küreler) tabandan rastgele yerlerden doğar, hafifçe yalpalayarak yükselir, tepede yeniden doğar.
/// Kabarcıklar Play'de sıvının altına kurulur (sahneye kaydedilmez), sıvının katmanını ve rendering layer'ını
/// alır (portal maskesi ve ışık katmanları onlara da uygulanır). Sıvı gizlenince (HideableWall) onlar da gizlenir.
/// </summary>
public class BubbleColumn : MonoBehaviour
{
    [Tooltip("Kabarcıkların yükseldiği sıvı; boşsa bu nesnenin renderer'ı.")]
    public Renderer liquid;

    [Tooltip("Kabarcık malzemesi (saydam, sıvıdan sonra çizilsin diye render sırası sıvınınkinden büyük olmalı).")]
    public Material bubbleMaterial;

    [Tooltip("Aynı anda yükselen kabarcık sayısı.")]
    public int count = 14;

    [Tooltip("Kabarcık çapı aralığı (metre).")]
    public Vector2 size = new Vector2(0.015f, 0.04f);

    [Tooltip("Yükselme hızı aralığı (metre/saniye).")]
    public Vector2 speed = new Vector2(0.12f, 0.35f);

    [Tooltip("Kabarcıkların doğabileceği yarıçap, sıvı yarıçapına oranla.")]
    [Range(0f, 1f)] public float radiusFraction = 0.8f;

    [Tooltip("Yükselirken yana yalpalama genliği (metre).")]
    public float wobble = 0.015f;

    private Transform root;
    private Transform[] bubbles;
    private float[] speeds, phases;
    private Vector3[] anchors;
    private Bounds area;
    private float radius;

    private void Start()
    {
        if (liquid == null) liquid = GetComponent<Renderer>();
        var mf = liquid != null ? liquid.GetComponent<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh == null || bubbleMaterial == null) { enabled = false; return; }

        area = mf.sharedMesh.bounds; // sıvının yerel uzayında
        radius = Mathf.Min(area.extents.x, area.extents.z) * radiusFraction;

        root = new GameObject("Kabarciklar").transform;
        root.gameObject.hideFlags = HideFlags.DontSave;
        root.SetParent(liquid.transform, false);
        root.gameObject.layer = liquid.gameObject.layer;

        var mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        bubbles = new Transform[count];
        speeds = new float[count];
        phases = new float[count];
        anchors = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Kabarcik", typeof(MeshFilter), typeof(MeshRenderer));
            go.hideFlags = HideFlags.DontSave;
            go.layer = liquid.gameObject.layer;
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = bubbleMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.renderingLayerMask = liquid.renderingLayerMask;
            bubbles[i] = go.transform;
            Respawn(i, Random.Range(area.min.y, area.max.y));
        }
    }

    private void Respawn(int i, float y)
    {
        Vector2 p = Random.insideUnitCircle * radius;
        anchors[i] = new Vector3(area.center.x + p.x, y, area.center.z + p.y);
        speeds[i] = Random.Range(speed.x, speed.y);
        phases[i] = Random.value * 10f;
        bubbles[i].localScale = Vector3.one * Random.Range(size.x, size.y);
    }

    private void Update()
    {
        if (root == null) return;

        // HideableWall sıvıyı gizlediyse (kapalı ya da sadece gölge) kabarcıklar da görünmesin
        bool visible = liquid.enabled && liquid.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
        if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        if (!visible) return;

        float dt = Time.deltaTime, t = Time.time;
        float top = area.max.y - size.y;
        for (int i = 0; i < bubbles.Length; i++)
        {
            anchors[i].y += speeds[i] * dt;
            if (anchors[i].y > top) Respawn(i, area.min.y + size.y);
            float w = Mathf.Sin(t * 3f + phases[i]) * wobble;
            bubbles[i].localPosition = anchors[i] + new Vector3(w, 0f, Mathf.Cos(t * 2.3f + phases[i]) * wobble);
        }
    }

    // Bileşen kapatılınca (ör. PoweredGroup: güç yok) kabarcıklar da gizlensin; açılınca Update yeniden gösterir.
    private void OnDisable()
    {
        if (root != null) root.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }
}
