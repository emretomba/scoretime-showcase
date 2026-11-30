using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Rigidbody))]
public class BallController : MonoBehaviour
{
    [Header("Power")]
    [SerializeField] private float minShotSpeed = 20f;
    [SerializeField] private float maxShotSpeed = 40f;
    [SerializeField] private float minSwipeSpeed = 0.6f;
    [SerializeField] private float maxSwipeSpeed = 3.0f;

    [Header("Loft")]
    [SerializeField] private float minLaunchAngle = 10f;
    [SerializeField] private float maxLaunchAngle = 34f;
    [SerializeField] private float loftSensitivity = 1.6f;

    [Header("Aim Control")]
    [Tooltip("Horizontal sensitivity — lower values make aiming easier")]
    [Range(0.2f, 1f)][SerializeField] private float horizontalSensitivity = 0.55f;
    [Tooltip("Maximum aim angle from center")]
    [SerializeField] private float maxAimAngle = 32f;
    [Tooltip("Number of samples kept for swipe smoothing")]
    [SerializeField] private int smoothSamples = 5;
    [Tooltip("How many seconds before finger lift are considered")]
    [SerializeField] private float sampleWindow = 0.12f;

    [Header("Spin (Curve)")]
    [Tooltip("Side deviation below this threshold produces no curve")]
    [SerializeField] private float spinDeadzone = 0.3f;
    [SerializeField] private float sideSpinFactor = 2.0f;
    [SerializeField] private float backSpinFactor = 3f;
    [SerializeField] private float magnusStrength = 0.08f;
    [SerializeField] private float maxMagnusAccel = 25f;

    [Header("Weight")]
    [SerializeField] private float gravityScale = 5f;
    [SerializeField] private float fallMultiplier = 1.8f;

    [Header("Input Area")]
    [SerializeField] private float inputAreaTopRatio = 0.5f;
    [SerializeField] private float minSwipeRatio = 0.03f;

    [Header("Visuals")]
    [SerializeField] private BallVisuals visuals;

    [SerializeField] private BallFire fire;
    
    private struct Sample
    {
        public Vector2 pos;
        public float time;
    }

    private readonly List<Sample> samples = new List<Sample>(32);

    private Rigidbody rb;
    private Camera mainCam;
    private Vector3 initialPosition;
    private bool isShooting = false;
    private bool swipeValid = false;

    public float CurrentSpeed => rb != null ? rb.linearVelocity.magnitude : 0f;
    public bool IsShooting => isShooting;
    public BallFire Fire => fire;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        mainCam = Camera.main;
        initialPosition = transform.position;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;   // No input during countdown/pause
        if (isShooting) return;
        HandleInput();
    }

    void FixedUpdate()
    {
        if (!isShooting) return;

        Vector3 magnus = Vector3.Cross(rb.angularVelocity, rb.linearVelocity) * magnusStrength;
        magnus = Vector3.ClampMagnitude(magnus, maxMagnusAccel);
        rb.AddForce(magnus, ForceMode.Acceleration);

        float g = rb.linearVelocity.y < 0f ? gravityScale * fallMultiplier : gravityScale;
        rb.AddForce(Physics.gravity * (g - 1f), ForceMode.Acceleration);
    }

    // --- INPUT ---

    private void HandleInput()
    {
        // Touch API on mobile, mouse in the Editor
        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);

            switch (t.phase)
            {
                case TouchPhase.Began:
                    BeginSwipe(t.position);
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    RecordSample(t.position);
                    break;
                case TouchPhase.Ended:
                    RecordSample(t.position);
                    EndSwipe();
                    break;
                case TouchPhase.Canceled:
                    swipeValid = false;
                    samples.Clear();
                    break;
            }
            return;
        }

        if (Input.GetMouseButtonDown(0)) BeginSwipe(Input.mousePosition);
        else if (Input.GetMouseButton(0)) RecordSample(Input.mousePosition);
        else if (Input.GetMouseButtonUp(0)) { RecordSample(Input.mousePosition); EndSwipe(); }
    }

    private void BeginSwipe(Vector2 pos)
    {
        samples.Clear();

        if (!IsValidStartPosition(pos))
        {
            swipeValid = false;
            return;
        }

        swipeValid = true;
        RecordSample(pos);
    }

    private void RecordSample(Vector2 pos)
    {
        if (!swipeValid) return;
        samples.Add(new Sample { pos = pos, time = Time.unscaledTime });

        // Keep the buffer bounded
        if (samples.Count > 64) samples.RemoveAt(0);
    }

    private void EndSwipe()
    {
        if (!swipeValid || samples.Count < 2) { swipeValid = false; return; }
        swipeValid = false;

        Vector2 startPos = samples[0].pos;
        Vector2 endPos = samples[samples.Count - 1].pos;

        // --- Filter out finger-lift jitter ---
        // Use the average of the last N samples as the end point
        int take = Mathf.Min(smoothSamples, samples.Count);
        Vector2 avgEnd = Vector2.zero;
        int counted = 0;
        float cutoff = samples[samples.Count - 1].time - sampleWindow;

        for (int i = samples.Count - 1; i >= 0 && counted < take; i--)
        {
            if (samples[i].time < cutoff && counted > 0) break;
            avgEnd += samples[i].pos;
            counted++;
        }
        if (counted > 0) endPos = avgEnd / counted;

        Vector2 swipeVector = endPos - startPos;
        float duration = Mathf.Max(samples[samples.Count - 1].time - samples[0].time, 0.02f);

        LaunchBall(swipeVector, duration);
        samples.Clear();
    }

    // --- LAUNCH ---

    private void LaunchBall(Vector2 swipeVector, float duration)
    {
        float normalizedLength = swipeVector.magnitude / mainCam.pixelRect.height;
        if (normalizedLength < minSwipeRatio) return;

        // Power: from swipe speed
        float swipeSpeed = normalizedLength / duration;
        float powerT = Mathf.InverseLerp(minSwipeSpeed, maxSwipeSpeed, swipeSpeed);
        float shotSpeed = Mathf.Lerp(minShotSpeed, maxShotSpeed, powerT);

        // Loft: from swipe length
        float loftRatio = Mathf.Clamp01(normalizedLength * loftSensitivity);
        float launchAngle = Mathf.Lerp(minLaunchAngle, maxLaunchAngle, loftRatio);

        // --- Aim: damp the horizontal component ---
        Vector2 aimVector = new Vector2(swipeVector.x * horizontalSensitivity, swipeVector.y);

        // No forward component (downward swipe): no shot
        if (aimVector.y <= 0f) return;

        // --- Clamp to the maximum aim angle ---
        float aimAngle = Mathf.Atan2(aimVector.x, aimVector.y) * Mathf.Rad2Deg;
        aimAngle = Mathf.Clamp(aimAngle, -maxAimAngle, maxAimAngle);

        Vector3 camForward = mainCam.transform.forward;
        Vector3 camRight = mainCam.transform.right;
        camForward.y = 0f; camRight.y = 0f;
        camForward.Normalize(); camRight.Normalize();

        // Convert the clamped angle into a direction vector
        float aimRad = aimAngle * Mathf.Deg2Rad;
        Vector3 horizontalDir = (camForward * Mathf.Cos(aimRad) + camRight * Mathf.Sin(aimRad)).normalized;

        float angleRad = launchAngle * Mathf.Deg2Rad;
        Vector3 launchDir = horizontalDir * Mathf.Cos(angleRad) + Vector3.up * Mathf.Sin(angleRad);

        rb.linearVelocity = launchDir * shotSpeed;

        // --- Curve: only from a deliberate sideways swipe ---
        float sideRatio = aimAngle / maxAimAngle;   // -1 ile 1
        if (Mathf.Abs(sideRatio) < spinDeadzone) sideRatio = 0f;
        else sideRatio = Mathf.Sign(sideRatio) * (Mathf.Abs(sideRatio) - spinDeadzone) / (1f - spinDeadzone);

        rb.angularVelocity = Vector3.up * (sideRatio * sideSpinFactor) - camRight * backSpinFactor;

        isShooting = true;

        if (UIManager.Instance != null) UIManager.Instance.HideSwipeHint();
        if (visuals != null) visuals.Punch(1.2f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayKick(powerT);

        GameManager.Instance.RegisterShot();
    }

    // --- HELPERS ---

    private bool IsValidStartPosition(Vector2 screenPos)
    {
        if (EventSystem.current != null)
        {
            bool overUI = Input.touchCount > 0
                ? EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId)
                : EventSystem.current.IsPointerOverGameObject();
            if (overUI) return false;
        }

        Rect area = mainCam.pixelRect;   // The camera's actual on-screen rect

        // Touches on the letterbox bars must not start a shot
        if (!area.Contains(screenPos)) return false;

        // Bottom-area check is relative to the play area
        return screenPos.y <= area.yMin + area.height * inputAreaTopRatio;
    }

    public void ResetBall()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = initialPosition;
        rb.rotation = Quaternion.identity;
        transform.position = initialPosition;

        isShooting = false;
        swipeValid = false;
        samples.Clear();

        if (visuals != null) visuals.ResetVisuals();
        if (fire != null) fire.OnBallReset();
    }

    private void OnCollisionEnter(Collision collision)
    {
        float impact = collision.relativeVelocity.magnitude;
        if (impact < 3f) return;

        if (visuals != null) visuals.Punch(impact / 25f);

        if (collision.gameObject.layer == LayerMask.NameToLayer("Field"))
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayGroundBounce(Mathf.Clamp01(impact / 30f));
        }
    }
}