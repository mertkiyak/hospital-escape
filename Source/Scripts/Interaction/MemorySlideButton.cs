using System.Collections;
using UnityEngine;

/// <summary>
/// Hafıza ekranındaki ◄ / ► tuşu (<see cref="MemorySlideshow"/>'un overlay'inde, collider'lı 3D yazı).
/// Tıklanınca önceki/sonraki kareye geçer ve kısa bir basılma hareketi yapar.
/// </summary>
public class MemorySlideButton : Interactable
{
    public MemorySlideshow slideshow;
    [Tooltip("-1 = önceki, +1 = sonraki.")]
    public int direction = 1;

    private Vector3 restScale;
    private Coroutine press;

    private void Awake()
    {
        restScale = transform.localScale;
        if (slideshow == null) slideshow = GetComponentInParent<MemorySlideshow>();
    }

    private void OnDisable()
    {
        press = null;
        transform.localScale = restScale;
    }

    public override bool CanInteract => base.CanInteract && slideshow != null && slideshow.IsOn;

    public override void Interact()
    {
        if (direction < 0) slideshow.Previous();
        else slideshow.Next();
        if (press != null) StopCoroutine(press);
        press = StartCoroutine(Press());
    }

    private IEnumerator Press()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            transform.localScale = restScale * (1f - 0.25f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        transform.localScale = restScale;
        press = null;
    }
}
