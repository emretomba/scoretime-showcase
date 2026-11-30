using System.Collections;
using UnityEngine;

public class GameFeel : MonoBehaviour
{
    public static GameFeel Instance;

    [Header("Camera Shake")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float shakeDuration = 0.14f;
    [SerializeField] private float shakeStrength = 0.22f;

    [Header("Hit-Stop")]
    [SerializeField] private float hitStopDuration = 0.06f;
    [SerializeField] private float hitStopScale = 0.05f;

    private Vector3 camBasePos;
    private Coroutine shakeRoutine;
    private Coroutine hitStopRoutine;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (cameraTransform != null)
            camBasePos = cameraTransform.localPosition;
    }

    // --- Public API ---

    public void Shake(float strengthMultiplier = 1f)
    {
        if (cameraTransform == null) return;
        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(ShakeRoutine(shakeStrength * strengthMultiplier));
    }

    public void HitStop(float durationMultiplier = 1f)
    {
        if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
        hitStopRoutine = StartCoroutine(HitStopRoutine(hitStopDuration * durationMultiplier));
    }

    // Goal moment: both effects together
    public void GoalImpact(int comboMultiplier)
    {
        // Effects get stronger as the combo grows
        float intensity = 1f + (comboMultiplier - 1) * 0.25f;
        HitStop(intensity);
        Shake(intensity);
    }

    // --- Coroutines ---

    private IEnumerator ShakeRoutine(float strength)
    {
        float elapsed = 0f;

        while (elapsed < shakeDuration)
        {
            elapsed += Time.unscaledDeltaTime; // keeps running during hit-stop
            float damper = 1f - (elapsed / shakeDuration); // damp towards the end

            Vector2 offset = Random.insideUnitCircle * strength * damper;
            cameraTransform.localPosition = camBasePos + new Vector3(offset.x, offset.y, 0f);

            yield return null;
        }

        cameraTransform.localPosition = camBasePos;
        shakeRoutine = null;
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        // Skip hit-stop if the game is already paused/over
        if (Time.timeScale == 0f) yield break;

        Time.timeScale = hitStopScale;
        yield return new WaitForSecondsRealtime(duration);

        // CRITICAL: if the game ended meanwhile, don't restore timeScale and resume it
        bool gameEnded = GameManager.Instance != null && GameManager.Instance.IsGameOver;
        if (!gameEnded) Time.timeScale = 1f;

        hitStopRoutine = null;
    }
}