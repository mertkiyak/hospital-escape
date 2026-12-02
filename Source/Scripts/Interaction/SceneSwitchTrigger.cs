using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Bu scriptin bağlı olduğu nesneye (örn. kırmızı küp) dokunulduğunda
/// belirtilen sahneye geçiş yapar.
/// Scene1'deki küpe targetScene = "Scene02",
/// Scene02'deki küpe targetScene = "Scene1" yazılır.
/// </summary>
[RequireComponent(typeof(Collider))]
public class SceneSwitchTrigger : Interactable
{
    [Header("Geçilecek Sahne")]
    [Tooltip("Build Settings içindeki sahne adı. Örn: Scene1 veya Scene02")]
    public string targetScene = "Scene02";

    [Header("Dokunma Ayarları")]
    [Tooltip("Sadece bu etikete sahip nesne değdiğinde geçiş yapılır. Boş bırakılırsa herkes tetikler.")]
    public string requiredTag = "Player";

    [Tooltip("Fare ile tıklayınca da geçiş yapılsın mı?")]
    public bool alsoSwitchOnClick = true;

    private bool isLoading = false;

    private void OnTriggerEnter(Collider other)
    {
        TrySwitch(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        TrySwitch(collision.gameObject);
    }

    public override bool CanInteract => base.CanInteract && alsoSwitchOnClick;

    // Tıklama InteractionController üzerinden gelir
    public override void Interact() => Switch();

    private void TrySwitch(GameObject other)
    {
        if (!string.IsNullOrEmpty(requiredTag) && !other.CompareTag(requiredTag))
            return;

        Switch();
    }

    /// <summary>
    /// Sahne geçişini başlatır (UI butonundan da çağrılabilir).
    /// </summary>
    public void Switch()
    {
        if (isLoading) return;

        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogError($"[{name}] targetScene boş. Inspector'dan sahne adını gir.", this);
            return;
        }

        if (Application.CanStreamedLevelBeLoaded(targetScene))
        {
            if (GameFlow.IsLoading) return;
            isLoading = true;
            SceneDoorMemory.PreviousScene = SceneManager.GetActiveScene().name;
            GameFlow.LoadScene(targetScene, GameFlow.ScreenFocus(this)); // oda tetikleyicinin ters yönüne kayar
        }
        else
        {
            Debug.LogError($"[{name}] '{targetScene}' sahnesi yüklenemedi. " +
                           "File > Build Settings listesine ekli ve adı doğru mu kontrol et.", this);
        }
    }
}
