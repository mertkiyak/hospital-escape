using UnityEngine;

/// <summary>
/// LED renderer'larını birbirinden bağımsız, rastgele aralıklarla yakıp söndürür (sunucu dolapları, konsol).
/// Sönmek = MaterialPropertyBlock ile emisyonu sıfırlayıp rengi koyulaştırmak; renderer açık kalır, böylece
/// HideableWall'un gizleme/gösterme işiyle çakışmaz. Sadece Play'de çalışır.
/// </summary>
public class LedBlinker : MonoBehaviour
{
    [Tooltip("Yanıp sönecek LED renderer'ları; boşsa bu nesne ve altındakiler.")]
    public Renderer[] renderers;

    [Tooltip("Yanık kalma süresi aralığı (saniye).")]
    public Vector2 onTime = new Vector2(0.2f, 2.5f);

    [Tooltip("Sönük kalma süresi aralığı (saniye).")]
    public Vector2 offTime = new Vector2(0.05f, 0.8f);

    [Tooltip("Sönükken LED'in rengi.")]
    public Color offColor = new Color(0.05f, 0.05f, 0.05f);

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock offBlock;
    private bool[] isOn;
    private float[] nextSwitch;

    private void OnEnable()
    {
        if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>(true);
        offBlock = new MaterialPropertyBlock();
        offBlock.SetColor(EmissionId, Color.black);
        offBlock.SetColor(BaseColorId, offColor);

        isOn = new bool[renderers.Length];
        nextSwitch = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            isOn[i] = true;
            nextSwitch[i] = Time.time + Random.Range(0f, onTime.y);
        }
    }

    private void OnDisable()
    {
        if (isOn == null) return;
        for (int i = 0; i < renderers.Length; i++) Set(i, true);
    }

    private void Update()
    {
        float now = Time.time;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (now < nextSwitch[i]) continue;
            Set(i, !isOn[i]);
            var range = isOn[i] ? onTime : offTime;
            nextSwitch[i] = now + Random.Range(range.x, range.y);
        }
    }

    private void Set(int i, bool on)
    {
        isOn[i] = on;
        var r = renderers[i];
        if (r == null) return;
        int count = r.sharedMaterials.Length;
        for (int j = 0; j < count; j++) r.SetPropertyBlock(on ? null : offBlock, j);
    }
}
