using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keypad tuşunu InteractionController'a bağlar: tıklanınca aynı nesnedeki KeypadButton'a basar.
/// Keypad paketinin kendi KeypadInteractor'ı yerine bu kullanılır (tıklamayı tek yer yönetsin diye).
/// Keypad'de <see cref="KeypadPower"/> varsa ve güç yoksa tuş sadece içeri girip çıkar, kod girilmez.
/// Tuş objesinde bir Collider olmalıdır.
/// </summary>
[RequireComponent(typeof(KeypadButton))]
public class KeypadKey : Interactable
{
    private KeypadButton button;
    private KeypadPower power;
    private Vector3 restLocalPos;
    private bool moving;

    private void Awake()
    {
        button = GetComponent<KeypadButton>();
        power = GetComponentInParent<KeypadPower>();
        restLocalPos = transform.localPosition;
        HookControllerSounds(GetComponentInParent<KeypadController>());
    }

    // Doğru / yanlış kod sesleri: her keypad'e bir kez bağlanır (tuşların hepsi bu bileşeni taşır)
    private static readonly HashSet<KeypadController> hooked = new HashSet<KeypadController>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => hooked.Clear();

    private static void HookControllerSounds(KeypadController controller)
    {
        hooked.RemoveWhere(c => c == null);
        if (controller == null || !hooked.Add(controller)) return;
        Transform t = controller.transform;
        controller.onCorrect.AddListener(() =>
        {
            Sfx.Play(SoundIds.Accept, t.position);
            Sfx.Solved();
        });
        controller.onWrong.AddListener(() => Sfx.Play(SoundIds.Denied, t.position));
    }

    public override void Interact()
    {
        if (power != null && !power.CanUse)
        {
            if (!moving) StartCoroutine(DeadPress());
            power.DeadPress();
            return;
        }
        Sfx.Play(SoundIds.Beep, transform.position);
        button.Press();
    }

    // Güçsüz tuş: KeypadButton'ın basma hareketinin aynısı, ama denetleyiciye bildirilmez
    private IEnumerator DeadPress()
    {
        moving = true;
        transform.localPosition = restLocalPos - new Vector3(0f, 0f, 0.004f);
        yield return new WaitForSeconds(0.08f);
        transform.localPosition = restLocalPos;
        moving = false;
    }
}
