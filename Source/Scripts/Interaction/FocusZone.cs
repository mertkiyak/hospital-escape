using System.Collections;
using UnityEngine;

/// <summary>
/// Tıklanınca kamerayı bir odak görünüşüne (ör. masanın üstü) götüren bölge. Genelde odaklanılacak eşyaları
/// saran bir trigger BoxCollider'ı olur. Kendi görünüşündeyken tıklanamaz; tıklama içinden geçip
/// üstündeki eşyalara (Inspectable vb.) ulaşır.
/// İstenirse odağa varınca kendiliğinden daha yakın bir görünüşe de geçer (ör. önce dolabın geneli,
/// sonra asma kilit; kilit açılıp gizlendiyse genel görünüşte kalır).
/// </summary>
[DisallowMultipleComponent]
public class FocusZone : Interactable
{
    [Header("Odak")]
    [Tooltip("Tıklanınca geçilecek odak görünüşü.")]
    public CameraView view;

    [Tooltip("Açıksa bir oda görünüşünden tıklanınca odak görünüşünün Geri'si o oda görünüşü olur " +
             "(nesne birden çok oda görünüşünden görülüyorsa Geri geldiğin yere döner).")]
    public bool backToOrigin;

    [System.Serializable]
    public struct OriginView
    {
        [Tooltip("Tıklamanın yapıldığı görünüş.")]
        public CameraView from;

        [Tooltip("Bu görünüşten tıklanınca geçilecek odak görünüşü.")]
        public CameraView view;
    }

    [Header("Geldiği Görünüşe Göre (Opsiyonel)")]
    [Tooltip("Tıklama listedeki bir görünüşten yapılırsa Odak yerine onun karşılığına gidilir (ör. masaya karşıdan " +
             "tıklanınca karşıdan bakan odak). Listede olmayan görünüşler yukarıdaki odağı kullanır.")]
    public OriginView[] originViews;

    [Header("Ardından (Opsiyonel)")]
    [Tooltip("Doluysa, odak görünüşüne varınca kamera kendiliğinden bu daha yakın görünüşe geçer (ör. dolap -> kilit). " +
             "Bu görünüşün Geri alanı genelde yukarıdaki odak görünüşüdür.")]
    public CameraView thenView;

    [Tooltip("İkinci geçiş sadece bu nesne sahnede aktifken yapılır (ör. asma kilit: açılınca gizlendiği için " +
             "kamera genel görünüşte kalır). Boşsa her zaman yapılır.")]
    public GameObject thenOnlyIfActive;

    [Tooltip("Odak görünüşüne vardıktan sonra ikinci geçişe kadar beklenen süre (sn).")]
    public float thenDelay = 0.25f;

    // Kendi görünüşlerinden birindeyken ve onların altındaki iç içe bir odak görünüşündeyken (ör. masa -> çekmeceler)
    // tıklanamaz; böylece iç görünüşteki eşyalara tıklama geri masaya atmaz.
    public override bool CanInteract
    {
        get
        {
            if (!base.CanInteract || view == null || CameraRig.Instance == null) return false;
            CameraView current = CameraRig.Instance.Current;
            if (current == null) return true;
            return !IsOwnView(current) && !IsOwnView(current.back);
        }
    }

    private bool IsOwnView(CameraView candidate)
    {
        if (candidate == null) return false;
        if (candidate == view) return true;
        if (originViews == null) return false;
        foreach (OriginView origin in originViews)
        {
            if (origin.view == candidate) return true;
        }
        return false;
    }

    private CameraView ViewFrom(CameraView current)
    {
        if (originViews != null)
        {
            foreach (OriginView origin in originViews)
            {
                if (origin.from == current && origin.view != null) return origin.view;
            }
        }
        return view;
    }

    public override void Interact()
    {
        CameraView current = CameraRig.Instance.Current;
        CameraView target = ViewFrom(current);
        if (backToOrigin && target != null && current != null && !current.IsFocusView) target.back = current;
        CameraRig.Instance.GoTo(target);
        if (thenView != null && CameraRig.Instance.Current == view)
        {
            StopAllCoroutines();
            StartCoroutine(GoToThenView());
        }
    }

    private IEnumerator GoToThenView()
    {
        // Brain geçişi ancak sonraki LateUpdate'te başlatır; IsBusy'ye bakmak yetmez, görünüşe varmasını bekle
        CameraRig rig = CameraRig.Instance;
        while (rig != null && rig.Current == view && !rig.HasArrived(view)) yield return null;
        if (thenDelay > 0f) yield return new WaitForSeconds(thenDelay);

        // Beklerken oyuncu geri çıktıysa veya kilit artık yoksa olduğu yerde kalsın
        if (rig == null || rig.Current != view) yield break;
        if (thenOnlyIfActive != null && !thenOnlyIfActive.activeInHierarchy) yield break;
        rig.GoTo(thenView);
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
