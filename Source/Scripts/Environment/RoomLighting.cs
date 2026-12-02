using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Odanın ışık profili: birkaç ışık durumu (ör. "GucYok" / "GucVar") ve aralarında geçiş.
/// Her durumun bir kök nesnesi vardır; altında o durumun ışıkları (<see cref="PracticalLight"/>), ana Directional'ı
/// ve global Volume'u (post-processing) durur. Durum seçilince kökü açılır, öbür durumların kökleri kapanır;
/// ayrıca ortam ışığı (Gradient: gök / ufuk / zemin) ve yansıma şiddeti o durumunkine geçer.
/// Lambaların gövdeleri (duvardaki armatür) durum köklerinin dışında, odada durur; PracticalLight.glowRenderers ile
/// camları ışıkla birlikte söner. Her iki durumda da yanan ışıklar (çıkış tabelası) hiçbir durumun altında olmamalı.
///
/// Kullanım: <c>SetState("GucVar")</c> (Play'de lambalar sırayla / titreyerek yanar, ortam ışığı geçer),
/// <c>SetState("GucYok", instant: true)</c> (sahne yüklenirken kalıcı durumu uygulamak için).
/// Editörde startState gösterilir (Inspector'daki önizleme düğmeleri). Edit modunda ortam ışığı yalnız bu sahne
/// aktif sahneyse yazılır (RenderSettings aktif sahnenindir).
///
/// Platformlar: ışıklar gerçek zamanlı, bake gerekmez. Mobile_RPAsset'te ek ışık gölgesi yoktur ve nesne başına
/// en çok 4 ek ışık çizilir; bu yüzden durum başına tek gölgeli ışık ana Directional'dır, lambalar kısa menzillidir.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class RoomLighting : MonoBehaviour
{
    [Serializable]
    public class State
    {
        [Tooltip("Durumun adı; SetState(\"...\") bununla çağrılır.")]
        public string name = "Durum";

        [Tooltip("Bu durumun ışıkları, ana Directional'ı ve Volume'u bunun altında. Durum kapalıyken pasif olur.")]
        public GameObject root;

        [Header("Ortam ışığı (Gradient)")]
        [ColorUsage(false, true)] public Color skyColor = new Color(0.20f, 0.21f, 0.24f);
        [ColorUsage(false, true)] public Color equatorColor = new Color(0.14f, 0.14f, 0.15f);
        [ColorUsage(false, true)] public Color groundColor = new Color(0.06f, 0.06f, 0.06f);

        [Tooltip("Gökyüzü yansımasının şiddeti; yer altında düşük tutun, yoksa parlak yüzeyler gökyüzünü yansıtır.")]
        [Range(0f, 1f)] public float reflectionIntensity = 0.3f;

        [NonSerialized] public PracticalLight[] lamps = new PracticalLight[0];
        [NonSerialized] public Volume[] volumes = new Volume[0];
        [NonSerialized] public Light sun;
    }

    public List<State> states = new List<State>();

    [Tooltip("Sahne açılınca bu durumla başlar; editörde de bu durum gösterilir.")]
    public int startState;

    [Tooltip("Ortam ışığının ve post-processing'in geçiş süresi (sn). Lambaların gecikme ve süreleri PracticalLight'ta.")]
    [Min(0.01f)] public float transitionTime = 1.5f;

    /// <summary>Şu anki durumun sırası (-1: henüz uygulanmadı).</summary>
    public int CurrentState { get; private set; } = -1;

    public string CurrentStateName => CurrentState >= 0 && CurrentState < states.Count ? states[CurrentState].name : null;

    private int fromState = -1;
    private float blend = 1f;

    // Köklerin önceki karedeki açıklığı: kök dışarıdan (Hierarchy'deki kutucuk, SetActive) açılırsa o duruma geçilir
    private bool[] rootWasActive = new bool[0];

    private void OnEnable()
    {
        Collect();
        ApplyImmediate(Mathf.Clamp(startState, 0, Mathf.Max(0, states.Count - 1)));
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        // OnValidate içinde SetActive yapılamaz
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || !isActiveAndEnabled) return;
            Collect();
            ApplyImmediate(Mathf.Clamp(startState, 0, Mathf.Max(0, states.Count - 1)));
        };
    }
#endif

    /// <summary>Durum köklerindeki lambaları, Volume'ları ve ana ışığı bulur. Köklere çalışma anında ışık eklenirse çağırın.</summary>
    public void Collect()
    {
        foreach (var s in states)
        {
            if (s.root == null) { s.lamps = new PracticalLight[0]; s.volumes = new Volume[0]; s.sun = null; continue; }

            // Play'de PracticalLight'ı olmayan ışıklar da yumuşak geçişle yönetilsin
            if (Application.isPlaying)
            {
                foreach (var l in s.root.GetComponentsInChildren<Light>(true))
                    if (l.GetComponentInParent<PracticalLight>(true) == null) l.gameObject.AddComponent<PracticalLight>();
            }

            s.lamps = s.root.GetComponentsInChildren<PracticalLight>(true);
            foreach (var lamp in s.lamps) lamp.Init();
            s.volumes = s.root.GetComponentsInChildren<Volume>(true);
            s.sun = null;
            foreach (var l in s.root.GetComponentsInChildren<Light>(true))
            {
                if (l.type != LightType.Directional) continue;
                if (s.sun == null || l.intensity > s.sun.intensity) s.sun = l;
            }
        }
    }

    public int IndexOf(string stateName) => states.FindIndex(s => s.name == stateName);

    public void SetState(string stateName, bool instant = false)
    {
        int i = IndexOf(stateName);
        if (i < 0) { Debug.LogWarning($"RoomLighting: '{stateName}' adlı durum yok.", this); return; }
        SetState(i, instant);
    }

    public void SetState(int index, bool instant = false)
    {
        if (index < 0 || index >= states.Count) return;
        if (!Application.isPlaying || instant) { ApplyImmediate(index); return; }
        if (index == CurrentState && blend >= 1f) return;

        fromState = CurrentState;
        CurrentState = index;
        blend = 0f;

        var to = states[index];
        if (to.root != null && !to.root.activeSelf)
        {
            foreach (var lamp in to.lamps) lamp.SetImmediate(false); // bir kare bile tam parlak görünmesin
            to.root.SetActive(true);
        }
        foreach (var lamp in to.lamps) lamp.TurnOn();

        for (int i = 0; i < states.Count; i++)
        {
            if (i == index) continue;
            foreach (var lamp in states[i].lamps) lamp.TurnOff();
        }
        if (to.sun != null) RenderSettings.sun = to.sun;
    }

    /// <summary>Durumu animasyonsuz uygular.</summary>
    public void ApplyImmediate(int index)
    {
        if (index < 0 || index >= states.Count) return;
        CurrentState = index;
        fromState = -1;
        blend = 1f;

        for (int i = 0; i < states.Count; i++)
        {
            var s = states[i];
            bool on = i == index;
            if (s.root != null && s.root.activeSelf != on) s.root.SetActive(on);
            foreach (var lamp in s.lamps) if (lamp != null) lamp.SetImmediate(on);
            foreach (var v in s.volumes) if (v != null && !Mathf.Approximately(v.weight, on ? 1f : 0f)) v.weight = on ? 1f : 0f;
        }
        ApplyEnvironment(states[index], states[index], 1f);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float dt = Time.deltaTime;

        DetectManualSwitch();

        foreach (var s in states)
            foreach (var lamp in s.lamps)
                if (lamp != null) lamp.Tick(dt);

        if (blend < 1f && CurrentState >= 0)
        {
            blend = Mathf.Min(1f, blend + dt / transitionTime);
            float t = Mathf.SmoothStep(0f, 1f, blend);
            var to = states[CurrentState];
            var from = fromState >= 0 ? states[fromState] : to;
            ApplyEnvironment(from, to, t);
            foreach (var v in to.volumes) if (v != null) v.weight = t;
            if (from != to) foreach (var v in from.volumes) if (v != null) v.weight = 1f - t;
        }

        // sönmesi biten durumların kökünü kapat (ışıklar ve Volume'lar boşuna hesaplanmasın)
        for (int i = 0; blend >= 1f && i < states.Count; i++)
        {
            if (i == CurrentState || states[i].root == null || !states[i].root.activeSelf) continue;
            bool dark = true;
            foreach (var lamp in states[i].lamps) if (lamp != null && lamp.Level > 0f) { dark = false; break; }
            if (dark) states[i].root.SetActive(false);
        }
        RememberRoots();
    }

    /// <summary>
    /// Şu anki durum olmayan bir kök bu karede kapalıdan açığa geçtiyse (Hierarchy'de elle ya da başka bir script
    /// SetActive ile açtıysa) o duruma animasyonlu geçer. Yoksa aşağıdaki "sönmesi biten kökü kapat" adımı onu
    /// hemen geri kapatırdı. Kökleri RoomLighting yalnız yeni durum için açar, o da o anda şu anki durum olur.
    /// </summary>
    private void DetectManualSwitch()
    {
        if (rootWasActive.Length != states.Count) { RememberRoots(); return; }
        for (int i = 0; i < states.Count; i++)
        {
            var root = states[i].root;
            if (i == CurrentState || root == null) continue;
            if (root.activeSelf && !rootWasActive[i])
            {
                SetState(i);
                break;
            }
        }
    }

    private void RememberRoots()
    {
        if (rootWasActive.Length != states.Count) rootWasActive = new bool[states.Count];
        for (int i = 0; i < states.Count; i++)
            rootWasActive[i] = states[i].root != null && states[i].root.activeSelf;
    }

    private void ApplyEnvironment(State a, State b, float t)
    {
        // RenderSettings aktif sahnenindir; editörde başka sahne aktifken onunkini bozma
        if (!Application.isPlaying && gameObject.scene != SceneManager.GetActiveScene()) return;

        Color sky = Color.Lerp(a.skyColor, b.skyColor, t);
        Color eq = Color.Lerp(a.equatorColor, b.equatorColor, t);
        Color gr = Color.Lerp(a.groundColor, b.groundColor, t);
        float refl = Mathf.Lerp(a.reflectionIntensity, b.reflectionIntensity, t);

        // yalnız farklıysa yaz: sahne açılırken boşuna kirlenmesin
        if (RenderSettings.ambientMode != AmbientMode.Trilight) RenderSettings.ambientMode = AmbientMode.Trilight;
        if (RenderSettings.ambientSkyColor != sky) RenderSettings.ambientSkyColor = sky;
        if (RenderSettings.ambientEquatorColor != eq) RenderSettings.ambientEquatorColor = eq;
        if (RenderSettings.ambientGroundColor != gr) RenderSettings.ambientGroundColor = gr;
        if (!Mathf.Approximately(RenderSettings.reflectionIntensity, refl)) RenderSettings.reflectionIntensity = refl;
        if (b.sun != null && RenderSettings.sun != b.sun) RenderSettings.sun = b.sun;
    }
}
