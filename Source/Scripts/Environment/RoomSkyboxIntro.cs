using UnityEngine;

/// <summary>
/// Sahneye (odaya) girişte gökyüzü bantlarını kaydırarak yerine oturtur: OdaGokyuzu shader'ının okuduğu global
/// <c>_OdaGokyuzuGiris</c> değerini 1'den 0'a indirir. Oda içinde arka plan sabittir; bantlar yalnız bu girişte ve
/// kamera görünüş değiştirirken (shader kamera açısından kendisi hesaplar) kayar.
/// RoomSkyboxBuilder sahnenin kamerasına (CameraRig) ekler.
/// </summary>
[DisallowMultipleComponent]
public class RoomSkyboxIntro : MonoBehaviour
{
    private static readonly int GirisId = Shader.PropertyToID("_OdaGokyuzuGiris");

    [Tooltip("Bantların yerine oturma süresi (sn).")]
    [Min(0f)] public float duration = 0.9f;

    [Tooltip("Başlamadan önce bekleme (sn); sahne yüklenirken ilk karelerin takılması kaymayı yutmasın diye.")]
    [Min(0f)] public float delay = 0.05f;

    private float _t;

    private void OnEnable()
    {
        _t = -delay;
        Shader.SetGlobalFloat(GirisId, duration > 0f ? 1f : 0f);
    }

    private void OnDisable()
    {
        // Fast Play ve editör için: global değer oyun dışına sızmasın
        Shader.SetGlobalFloat(GirisId, 0f);
    }

    private void Update()
    {
        if (_t >= duration)
            return;
        _t += Time.unscaledDeltaTime;
        float k = duration > 0f ? Mathf.Clamp01(_t / duration) : 1f;
        // Hızlı başlayıp yumuşak duran eğri
        float eased = 1f - Mathf.Pow(1f - k, 3f);
        Shader.SetGlobalFloat(GirisId, 1f - eased);
        if (_t >= duration)
            Shader.SetGlobalFloat(GirisId, 0f);
    }
}
