using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Odadaki sabit bir bakış noktası. Bir CinemachineCamera'nın üzerinde durur; hangi görünüşün aktif olduğuna
/// CameraRig karar verir, geçişi (blend) Cinemachine yapar.
///
/// İki tür görünüş vardır:
/// - Oda görünüşü: sol/sağ komşuları olur, oklarla aralarında dolaşılır.
/// - Odak görünüşü (ör. masanın üstü): "Geri" alanı doludur; oklar gizlenir, Geri butonu / ESC oraya döner.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera))]
public class CameraView : MonoBehaviour
{
    [Header("Komşular (Oklar)")]
    [Tooltip("Sol oka basınca geçilecek görünüş. Boşsa sol ok gizlenir.")]
    public CameraView left;

    [Tooltip("Sağ oka basınca geçilecek görünüş. Boşsa sağ ok gizlenir.")]
    public CameraView right;

    [Header("Odak")]
    [Tooltip("Doluysa bu bir odak görünüşüdür: Geri butonu / ESC / sağ tık bu görünüşe döner.")]
    public CameraView back;

    private const int LivePriority = 10;

    private CinemachineCamera vcam;

    public bool IsFocusView => back != null;

    public CinemachineCamera Vcam
    {
        get
        {
            if (vcam == null) vcam = GetComponent<CinemachineCamera>();
            return vcam;
        }
    }

    /// <summary>Aktif görünüş en yüksek önceliği alır; Cinemachine Brain ona doğru geçiş yapar.</summary>
    public void SetLive(bool live)
    {
        Vcam.Priority = live ? LivePriority : 0;
    }

    private void OnDrawGizmos()
    {
        Vector3 p = transform.position;
        Gizmos.color = IsFocusView ? new Color(0.2f, 0.9f, 1f) : new Color(1f, 0.85f, 0.2f);
        Gizmos.DrawWireSphere(p, 0.15f);
        Gizmos.DrawLine(p, p + transform.forward * 0.6f);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 p = transform.position;
        Gizmos.color = Color.yellow;
        if (left != null) Gizmos.DrawLine(p, left.transform.position);
        if (right != null) Gizmos.DrawLine(p, right.transform.position);
        Gizmos.color = Color.cyan;
        if (back != null) Gizmos.DrawLine(p, back.transform.position);
    }
}
