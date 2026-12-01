using UnityEngine;
using UnityEngine.UI;

public class ContinueButtonWiggle : MonoBehaviour
{
    [SerializeField, Range(0f, 10f)] private float angle = 3.5f;
    [SerializeField, Range(0f, 0.15f)] private float scaleAmount = 0.035f;
    [SerializeField, Min(0.1f)] private float cyclesPerSecond = 1.2f;

    private RectTransform rect;
    private Button button;
    private Quaternion originalRotation;
    private Vector3 originalScale;
    private float elapsed;
    private bool wasWiggling;

    private void OnEnable()
    {
        rect = transform as RectTransform;
        button = GetComponent<Button>();
        originalRotation = transform.localRotation;
        originalScale = transform.localScale;
        elapsed = 0f;
        wasWiggling = false;
    }

    private void Update()
    {
        if (rect == null) return;

        // IsInteractable also respects a disabled parent CanvasGroup.
        if (button != null && (!button.IsActive() || !button.IsInteractable()))
        {
            if (wasWiggling) ResetPose();
            elapsed = 0f;
            wasWiggling = false;
            return;
        }

        wasWiggling = true;
        elapsed += Time.unscaledDeltaTime;
        float wave = Mathf.Sin(elapsed * Mathf.PI * 2f * cyclesPerSecond);

        rect.localRotation =
            originalRotation * Quaternion.Euler(0f, 0f, angle * wave);
        rect.localScale =
            originalScale * (1f + scaleAmount * wave * wave);
    }

    private void ResetPose()
    {
        if (rect == null) return;
        rect.localRotation = originalRotation;
        rect.localScale = originalScale;
    }

    private void OnDisable()
    {
        ResetPose();
        elapsed = 0f;
        wasWiggling = false;
    }
}
