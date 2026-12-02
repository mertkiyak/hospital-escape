using UnityEngine;

/// <summary>
/// Toplanabilen plak. Envantere alınır, oradan sürüklenip pikaba (<see cref="Turntable"/>) bırakılınca bu plağın sesi çalar.
/// Çalınacak müziği değiştirmek için "Ses" alanına istediğin AudioClip'i sürükle.
/// </summary>
public class VinylRecord : Pickup
{
    [Header("Plak")]
    [Tooltip("Pikapta çalacak ses veya müzik.")]
    public AudioClip clip;

    [Tooltip("Açıksa plak pikaptan alınana kadar başa sarar; kapalıysa ses bitince kol kalkar ve tabla durur.")]
    public bool loop = true;

    [Range(0f, 1f)]
    public float volume = 0.8f;
}
