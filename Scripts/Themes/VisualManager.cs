using System.Collections;
using UnityEngine;

public class VisualManager : MonoBehaviour
{
    public static VisualManager Instance;

    public enum CrowdState { Idle, Cheer, Boo }

    [Header("Themes")]
    [SerializeField] private StadiumTheme[] themes;

    [Header("Scene References")]
    [SerializeField] private Renderer fieldRenderer;
    [SerializeField] private Renderer crowdRenderer;
    [SerializeField] private string materialColorPropertyName = "_EmissionColor";

    [Header("Crowd Reaction")]
    [SerializeField] private float reactionDuration = 2f;

    [Header("Transition Effect")]
    [SerializeField] private float transitionDuration = 0.8f;
    [SerializeField] private CanvasGroup flashOverlay;   // Full-screen white Image
    [SerializeField] private float flashPeak = 0.55f;

    [Header("Idle Animation")]
    [SerializeField] private float idleFrameInterval = 0.5f;
    [SerializeField] private float cheerFrameInterval = 0.18f;

    [SerializeField] private Renderer adBoardRenderer;
    [SerializeField] private Renderer logoRenderer;

    private Material fieldMatInstance;
    private Material crowdMatInstance;
    private Material adBoardMatInstance;
    private Material logoMatInstance;
    private float adBaseIntensity = 1f;
    private GoalSkin goalSkin;
    
    private static readonly int BottomColorId = Shader.PropertyToID("_BottomColor");
    private static readonly int TopColorId = Shader.PropertyToID("_TopColor");
    private static readonly int AdIntensityId = Shader.PropertyToID("_Intensity");

    private int currentThemeIndex = 0;
    private Coroutine reactionRoutine;
    private Coroutine transitionRoutine;

    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private Coroutine intensityRoutine;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    private void Start()
    {
        // Take our own instances of the field and crowd materials
        if (fieldRenderer != null) fieldMatInstance = fieldRenderer.material;
        if (crowdRenderer != null) crowdMatInstance = crowdRenderer.material;

        // Theme transition flash starts hidden
        if (flashOverlay != null) flashOverlay.alpha = 0f;

        // Every run starts on the grass field
        currentThemeIndex = 0;
        ApplyTheme(currentThemeIndex, instant: true);
    }

    private void Update()
    {
        if (themes == null || themes.Length == 0 || crowdMatInstance == null) return;

        StadiumTheme theme = themes[currentThemeIndex];

        Texture2D frameA, frameB;
        float interval;

        if (logoMatInstance != null && themes[currentThemeIndex].logoFlicker)
        {
            float a = 0.85f + Mathf.PerlinNoise(Time.time * 3f, 0f) * 0.15f;
            Color c = logoMatInstance.GetColor("_BaseColor");
            c.a = a;
            logoMatInstance.SetColor("_BaseColor", c);
        }

        switch (currentState)
        {
            case CrowdState.Cheer:
                frameA = theme.crowdCheer; frameB = theme.crowdCheerAlt;
                interval = cheerFrameInterval;
                break;
            case CrowdState.Boo:
                return;   // Boo is a single frame, no animation
            default:
                frameA = theme.crowdIdle; frameB = theme.crowdIdleAlt;
                interval = idleFrameInterval;
                break;
        }

        if (frameB == null) return;   // No second frame: stay static

        frameTimer += Time.deltaTime;
        if (frameTimer < interval) return;

        frameTimer = 0f;
        altFrame = !altFrame;
        crowdMatInstance.mainTexture = altFrame ? frameB : frameA;
    }

    // --- CROWD REACTIONS ---

    public void CrowdCheer() => TriggerReaction(CrowdState.Cheer);
    public void CrowdBoo() => TriggerReaction(CrowdState.Boo);

    private void SetCrowdIntensity(float target, float duration = 0.25f)
    {
        if (intensityRoutine != null) StopCoroutine(intensityRoutine);
        intensityRoutine = StartCoroutine(IntensityRoutine(target, duration));
    }

    private void SetAdBoardIntensity(float reaction)
    {
        if (adBoardMatInstance == null || !adBoardMatInstance.HasProperty(AdIntensityId)) return;
        adBoardMatInstance.SetFloat(AdIntensityId, adBaseIntensity * reaction);
    }

    private IEnumerator IntensityRoutine(float target, float duration)
    {
        if (crowdMatInstance == null) yield break;

        float start = crowdMatInstance.GetFloat(IntensityId);
        float e = 0f;
        while (e < duration)
        {
            e += Time.deltaTime;
            crowdMatInstance.SetFloat(IntensityId, Mathf.Lerp(start, target, e / duration));
            yield return null;
        }
        crowdMatInstance.SetFloat(IntensityId, target);
        intensityRoutine = null;
    }

    private void TriggerReaction(CrowdState state)
    {
        if (reactionRoutine != null) StopCoroutine(reactionRoutine);
        reactionRoutine = StartCoroutine(ReactionRoutine(state));
    }

    private IEnumerator ReactionRoutine(CrowdState state)
    {
        SetCrowdTexture(state);

        yield return new WaitForSeconds(reactionDuration);

        SetCrowdTexture(CrowdState.Idle);
        reactionRoutine = null;
    }

    private CrowdState currentState = CrowdState.Idle;
    private float frameTimer = 0f;
    private bool altFrame = false;

    private void SetCrowdTexture(CrowdState state)
    {
        if (themes == null || themes.Length == 0) return;
        if (crowdMatInstance == null) return;
    
        StadiumTheme theme = themes[currentThemeIndex];
        Texture2D target = state switch
        {
            CrowdState.Cheer => theme.crowdCheer,
            CrowdState.Boo => theme.crowdBoo,
            _ => theme.crowdIdle
        };
    
        if (target == null) target = theme.crowdIdle;
        if (target == null) return;
    
        crowdMatInstance.mainTexture = target;
    
        // Restart the animation loop for this state
        currentState = state;
        frameTimer = 0f;
        altFrame = false;
    
        // Set wave and flash intensity for this state
        float intensity = state switch
        {
            CrowdState.Cheer => 2.4f,   // Excitement: big wave, lots of flashes
            CrowdState.Boo   => 0.25f,  // Disappointment: nearly still
            _                => 1f
        };
        SetCrowdIntensity(intensity);
        SetAdBoardIntensity(intensity);
    }

    // --- THEME CHANGE ---

    public void ChangeToNextTheme()
    {
        if (themes == null || themes.Length < 2) return;

        // Pick a random theme other than the current one (non-repeating)
        int next;
        do
        {
            next = Random.Range(0, themes.Length);
        }
        while (next == currentThemeIndex);

        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(TransitionRoutine(next));
    }

    private IEnumerator TransitionRoutine(int newIndex)
    {
        // Cancel any running crowd reaction
        if (reactionRoutine != null)
        {
            StopCoroutine(reactionRoutine);
            reactionRoutine = null;
        }

        float half = transitionDuration * 0.5f;

        // Phase 1: white flash rises
        float e = 0f;
        while (e < half)
        {
            e += Time.deltaTime;
            if (flashOverlay != null)
                flashOverlay.alpha = Mathf.Lerp(0f, flashPeak, e / half);
            yield return null;
        }

        // Swap at the peak of the flash so the eye doesn't notice
        currentThemeIndex = newIndex;
        ApplyTheme(newIndex, instant: true);

        // Phase 2: flash fades out
        e = 0f;
        while (e < half)
        {
            e += Time.deltaTime;
            if (flashOverlay != null)
                flashOverlay.alpha = Mathf.Lerp(flashPeak, 0f, e / half);
            yield return null;
        }

        if (flashOverlay != null) flashOverlay.alpha = 0f;
        transitionRoutine = null;
    }

    public void RegisterGoal(GoalSkin skin)
    {
        goalSkin = skin;
        ApplyGoalSkin();
    }

    private void ApplyGoalSkin()
    {
        if (goalSkin == null || themes == null || themes.Length == 0) return;
        StadiumTheme theme = themes[currentThemeIndex];
        goalSkin.ApplyMaterials(theme.goalPostMaterial, theme.goalNetMaterial);
    }

    private void ApplyTheme(int index, bool instant)
    {
        if (themes == null || index < 0 || index >= themes.Length) return;

        StadiumTheme theme = themes[index];

        // --- 1. Field ---
        if (fieldMatInstance != null && theme.fieldTexture != null)
        {
            fieldMatInstance.SetTexture("_BaseMap", theme.fieldTexture);
            fieldMatInstance.SetTexture("_EmissionMap", theme.fieldTexture);   // so no ghost of the old field remains
            fieldMatInstance.SetColor(materialColorPropertyName, theme.neonColor);
        }

        // --- 2. Ad board and logo (one material per theme) ---
        SwapMaterial(adBoardRenderer, theme.adBoardMaterial, ref adBoardMatInstance);
        SwapMaterial(logoRenderer, theme.logoMaterial, ref logoMatInstance);

        // Store the base intensity; goal reactions multiply on top of it
        adBaseIntensity = (adBoardMatInstance != null && adBoardMatInstance.HasProperty(AdIntensityId))
            ? adBoardMatInstance.GetFloat(AdIntensityId)
            : 0f;

        // --- 3. Goal ---
        ApplyGoalSkin();

        // --- 4. Crowd: back to idle, restart the animation ---
        SetCrowdTexture(CrowdState.Idle);
        ApplyGoalSkin();
    }

    private void SwapMaterial(Renderer target, Material source, ref Material instance)
    {
        if (target == null || source == null) return;

        // Destroy the previous instance so theme swaps don't leak memory
        if (instance != null) Destroy(instance);

        instance = new Material(source);
        target.sharedMaterial = instance;
    }
}