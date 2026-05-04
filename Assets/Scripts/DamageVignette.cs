using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class DamageVignette : MonoBehaviour
{
    [SerializeField] private Image vignetteImage;
    [SerializeField] private float flashDuration = 0.4f;
    [SerializeField] private float maxAlpha = 0.6f;

    private Coroutine currentFlash;

    public void TriggerFlash()
    {
        if (currentFlash != null)
        {
            StopCoroutine(currentFlash);
        }
        SetAlpha(maxAlpha);
        currentFlash = StartCoroutine(FadeOutRoutine());
    }

    private IEnumerator FadeOutRoutine()
    {
        float duration = Mathf.Max(0.01f, flashDuration);
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            SetAlpha(Mathf.Lerp(maxAlpha, 0f, t / duration));
            yield return null;
        }

        SetAlpha(0f);
        currentFlash = null;
    }

    private void SetAlpha(float alpha)
    {
        if (vignetteImage == null)
        {
            return;
        }

        Color c = vignetteImage.color;
        c.a = alpha;
        vignetteImage.color = c;
    }
}
