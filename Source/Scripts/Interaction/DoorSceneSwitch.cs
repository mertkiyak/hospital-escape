using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sahneler arası geçişte "hangi sahneden geldik" bilgisini tutar; geldiğimiz odanın kapısı,
/// sahne yüklenince kapanma animasyonu oynasın diye kullanılır.
/// </summary>
public static class SceneDoorMemory
{
    /// <summary>Son sahne geçişinde terk edilen sahnenin adı. Oyun ilk açıldığında boştur.</summary>
    public static string PreviousScene;

    // Fast Play (domain reload kapalı) static alanları sıfırlamaz; her oyun oturumunda temizle
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => PreviousScene = null;
}

/// <summary>
/// Odadan çıkış kapısı. Kapıya (veya çift kapının herhangi bir kanadına) tıklanınca kapı/kanatlar açılır,
/// açılma animasyonu bitince belirtilen sahneye OTOMATİK geçilir; kullanıcının tekrar tıklaması gerekmez.
/// Hedef sahneden geri dönüldüğünde bu kapı açık başlar ve kapanma animasyonuyla kapanır.
/// Kurulum: boş bir GameObject'e (veya kapı kasasına) ekle, <c>door</c>'a OpenableDoor'u ata;
/// çift kapıysa diğer kanadı <c>otherLeaves</c>'e ekle. Kapı kilitliyken tıklama kapıyı açmaz (OpenableDoor kuralı);
/// açılması için ör. keypad <c>door.SetLocked(false)</c> + <c>door.Open()</c> çağırır, geçiş yine otomatik olur.
/// </summary>
[DisallowMultipleComponent]
public class DoorSceneSwitch : Interactable
{
    [Header("Kapı")]
    [Tooltip("Açık olup olmadığına bakılacak kapı (kanat). Boşsa üst/kardeş nesnelerde aranır.")]
    public OpenableDoor door;

    [Tooltip("Çift kapının diğer kanatları: biri açılınca hepsi birlikte açılır, hepsi açılınca geçiş yapılır.")]
    public OpenableDoor[] otherLeaves;

    [Header("Geçilecek Sahne")]
    [Tooltip("Build Settings içindeki sahne adı. Örn: Scene02")]
    public string targetScene = "Scene02";

    [Tooltip("Açıksa hedef olarak en son gelinen sahne kullanılır (ör. Scene02'den Scene01 ya da Scene03'e dönüş). " +
             "Kayıt yoksa (sahne doğrudan açıldıysa) Target Scene kullanılır.")]
    public bool returnToPreviousScene;

    [Header("Geçiş")]
    [Tooltip("Kapı açılma animasyonunu bitirince, tekrar tıklamaya gerek kalmadan sahneyi değiştir.")]
    public bool autoSwitchWhenOpened = true;

    [Tooltip("Kapı tamamen açıldıktan sonra sahne değişmeden önce beklenecek süre (sn).")]
    [Min(0f)] public float switchDelay = 0.2f;

    [Tooltip("Hedef sahneden bu odaya dönüldüğünde kapı açık başlayıp kapanma animasyonu oynasın.")]
    public bool closeOnArrival = true;

    private bool isLoading;
    private Coroutine autoSwitch;

    /// <summary>Gerçekte yüklenecek sahne adı.</summary>
    public string ResolvedTarget =>
        returnToPreviousScene && !string.IsNullOrEmpty(SceneDoorMemory.PreviousScene)
            ? SceneDoorMemory.PreviousScene
            : targetScene;

    private void Reset()
    {
        door = FindDoor();
    }

#if UNITY_EDITOR
    // Scene görünümünde kapının üstünde hangi sahneye gittiği yazar; eksik/hatalı ad kırmızı görünür
    private void OnDrawGizmos()
    {
        string target = ResolvedTarget;
        bool ok = !string.IsNullOrEmpty(target) && IsInBuildSettings(target);
        Vector3 pos = door != null ? door.transform.position : transform.position;

        var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel);
        style.normal.textColor = ok ? Color.cyan : Color.red;
        UnityEditor.Handles.Label(pos + Vector3.up * 1.5f,
            ok ? $"→ {target}" : $"→ {(string.IsNullOrEmpty(target) ? "(boş)" : target)} (Build Settings'te yok!)", style);
    }

    // Application.CanStreamedLevelBeLoaded editörde sahne listesini Play'e girerken alır; edit modda
    // son Play'deki listeye bakar (sahne eklenip/yeniden adlandırılınca yanlış kırmızı). Listeyi doğrudan oku.
    private static bool IsInBuildSettings(string sceneName)
    {
        foreach (UnityEditor.EditorBuildSettingsScene scene in UnityEditor.EditorBuildSettings.scenes)
        {
            if (!scene.enabled) continue;
            string path = scene.path;
            if (path.EndsWith(".unity")) path = path.Substring(0, path.Length - ".unity".Length);
            if (path == sceneName || System.IO.Path.GetFileName(path) == sceneName) return true;
        }
        return false;
    }
#endif

    private void Awake()
    {
        if (door == null) door = FindDoor();
        if (door == null)
        {
            Debug.LogWarning($"[{name}] Kapı atanmamış; geçiş hiç tetiklenmez. Inspector'dan OpenableDoor'u ata.", this);
            return;
        }

        foreach (OpenableDoor leaf in Leaves())
            leaf.onOpen.AddListener(OnLeafOpened);
    }

    private void OnDestroy()
    {
        if (door == null) return;
        foreach (OpenableDoor leaf in Leaves())
            if (leaf != null) leaf.onOpen.RemoveListener(OnLeafOpened);
    }

    // Tüm Awake'ler bittikten sonra: geldiğimiz sahneye çıkan kapı açık başlayıp kapansın
    private void Start()
    {
        if (!closeOnArrival || door == null) return;
        string previous = SceneDoorMemory.PreviousScene;
        if (string.IsNullOrEmpty(previous) || previous != ResolvedTarget) return;

        // Kapı ilk karede açık görünsün; kapanma, sahne yükleme takılması bittikten sonra başlasın
        foreach (OpenableDoor leaf in Leaves())
            leaf.SetOpenImmediate(true);
        StartCoroutine(CloseOnArrivalRoutine());
    }

    // Büyük sahnelerde (Scene04 gibi) yüklemeden sonraki ilk karelerin deltaTime'ı çok büyük olur;
    // kapanma hemen başlarsa 1-2 karede biter ve animasyon hiç görünmez. Kareler oturunca başlat.
    private IEnumerator CloseOnArrivalRoutine()
    {
        float waited = 0f;
        do
        {
            yield return null;
            waited += Time.unscaledDeltaTime;
        } while (Time.unscaledDeltaTime > 0.05f && waited < 3f);

        yield return new WaitForSecondsRealtime(0.3f);

        foreach (OpenableDoor leaf in Leaves())
            leaf.Close();
    }

    private IEnumerable<OpenableDoor> Leaves()
    {
        if (door != null) yield return door;
        if (otherLeaves == null) yield break;
        foreach (OpenableDoor leaf in otherLeaves)
            if (leaf != null && leaf != door) yield return leaf;
    }

    // Önce üst nesnelerde arar; yoksa kardeş nesnelerde (kasa + kanat yan yana: door_018 kasa, door_017 kanat).
    // Kardeşlerde birden fazla kapı varsa hangisi olduğu belirsiz, elle atanmalı.
    private OpenableDoor FindDoor()
    {
        OpenableDoor found = GetComponentInParent<OpenableDoor>();
        if (found != null || transform.parent == null) return found;

        foreach (Transform sibling in transform.parent)
        {
            if (sibling == transform || !sibling.TryGetComponent(out OpenableDoor d)) continue;
            if (found != null) return null;
            found = d;
        }
        return found;
    }

    private void OnLeafOpened()
    {
        if (!autoSwitchWhenOpened || isLoading || autoSwitch != null) return;
        // Kapı açılırken hedef sahne arka planda yüklenmeye başlasın; geçiş anında büyük kısmı hazır olur
        GameFlow.Preload(ResolvedTarget);
        autoSwitch = StartCoroutine(AutoSwitch());
    }

    private IEnumerator AutoSwitch()
    {
        // Çift kapıda tıklanmayan kanat(lar) da birlikte açılsın
        foreach (OpenableDoor leaf in Leaves())
            if (!leaf.IsOpen) leaf.Open();

        while (true)
        {
            bool anyOpen = false, allDone = true;
            foreach (OpenableDoor leaf in Leaves())
            {
                if (!leaf.IsOpen) continue;
                anyOpen = true;
                if (!leaf.IsFullyOpen) allDone = false;
            }

            // Açılırken kullanıcı kapıyı geri kapattıysa geçişten vazgeç
            if (!anyOpen)
            {
                autoSwitch = null;
                yield break;
            }
            if (allDone) break;
            yield return null;
        }

        if (switchDelay > 0f) yield return new WaitForSeconds(switchDelay);
        autoSwitch = null;
        Switch();
    }

    // Kapının eşiğine sonradan tıklama (kapı açıkken) da geçiş yapar; animasyon bitmeden geçilmez
    public override bool CanInteract => base.CanInteract && !isLoading && door != null && door.IsFullyOpen;

    public override void Interact() => Switch();

    /// <summary>Sahne geçişini başlatır (kapı durumuna bakmadan; UnityEvent'ten de çağrılabilir).</summary>
    public void Switch()
    {
        if (isLoading) return;

        string target = ResolvedTarget;
        if (string.IsNullOrEmpty(target))
        {
            Debug.LogError($"[{name}] targetScene boş. Inspector'dan sahne adını gir.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(target))
        {
            Debug.LogError($"[{name}] '{target}' sahnesi yüklenemedi. " +
                           "File > Build Settings listesine ekli ve adı doğru mu kontrol et.", this);
            return;
        }

        if (GameFlow.IsLoading) return;
        isLoading = true;
        SceneDoorMemory.PreviousScene = SceneManager.GetActiveScene().name;
        // Oda kapının ters yönüne kayar, yeni oda kapının olduğu yandan gelir
        Component source = TryGetComponent(out Collider _) || door == null ? this : (Component)door;
        GameFlow.LoadScene(target, GameFlow.ScreenFocus(source));
    }
}
