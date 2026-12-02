using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Odanın müziği, oda tonu ve ara ara çalan uzak sesleri. Sahnede bir tane olur (herhangi bir nesneye eklenir).
/// Sahne açılınca <see cref="SoundSystem"/> önceki odanın seslerinden bunlara yumuşakça geçer; tesise güç gelince
/// (<see cref="FacilityPower"/>) "güç var" sürümlerine geçer. Sahnede RoomAudio yoksa ses bankasının
/// varsayılan odası çalar.
/// </summary>
[DisallowMultipleComponent]
public class RoomAudio : MonoBehaviour
{
    [Tooltip("Açıksa boş bırakılan klipler ses bankasının varsayılan odasından alınır. Kapalıysa boş alan sessizdir.")]
    public bool fillFromDefaults = true;

    public SoundBank.RoomSet sounds = new SoundBank.RoomSet();

    internal static readonly List<RoomAudio> Active = new List<RoomAudio>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Active.Clear();

    private void OnEnable()
    {
        Active.Add(this);
        SoundSystem.MarkRoomDirty();
    }

    private void OnDisable()
    {
        Active.Remove(this);
        SoundSystem.MarkRoomDirty();
    }

    private void OnValidate()
    {
        if (Application.isPlaying && isActiveAndEnabled) SoundSystem.MarkRoomDirty();
    }

    /// <summary>Boş alanları (açıksa) bankanın varsayılanlarıyla doldurulmuş ses seti.</summary>
    public SoundBank.RoomSet Resolve(SoundBank bank)
    {
        if (!fillFromDefaults || bank == null) return sounds;
        SoundBank.RoomSet d = bank.defaultRoom;
        return new SoundBank.RoomSet
        {
            music = sounds.music != null ? sounds.music : d.music,
            musicPowered = sounds.musicPowered != null ? sounds.musicPowered : d.musicPowered,
            musicVolume = sounds.musicVolume,
            ambience = sounds.ambience != null ? sounds.ambience : d.ambience,
            ambiencePowered = sounds.ambiencePowered != null ? sounds.ambiencePowered : d.ambiencePowered,
            ambienceVolume = sounds.ambienceVolume,
            randomSounds = sounds.randomSounds != null && sounds.randomSounds.Length > 0 ? sounds.randomSounds : d.randomSounds,
            randomInterval = sounds.randomInterval,
            randomVolume = sounds.randomVolume,
        };
    }
}
