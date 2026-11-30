using UnityEngine;

public class GoalSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [SerializeField] private GameObject goalPrefab;
    [SerializeField] private Transform spawnAreaMin;
    [SerializeField] private Transform spawnAreaMax;

    [Header("Difficulty Curve")]
    [SerializeField] private int goalsToMaxDifficulty = 40;
    [Tooltip("X: progress (0-1), Y: difficulty (0-1). Steep early, flat late")]
    [SerializeField] private AnimationCurve difficultyCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 2f, 2f),
        new Keyframe(1f, 1f, 0f, 0f));

    [Header("Speed")]
    [SerializeField] private float minSpeed = 0.9f;
    [SerializeField] private float maxSpeed = 4.5f;

    [Header("Sway Width")]
    [SerializeField] private float minMoveDistance = 1.2f;
    [SerializeField] private float maxMoveDistance = 3.5f;

    [Header("Distance")]
    [Tooltip("Farthest Z a goal can spawn at when difficulty is 0")]
    [SerializeField] private float easyMaxZ = 11f;

    [Header("Breather")]
    [Tooltip("Every Nth goal is static and close")]
    [SerializeField] private int breatherEvery = 7;

    public float Difficulty { get; private set; }

    [SerializeField] private GoalPathIndicator pathIndicator;

    [Header("Extra Life")]
    [SerializeField] private GameObject lifePrefab;
    [SerializeField] private float lifeZOffset = -2f;   // Units in front of the goal
    [SerializeField] private float lifeY = 0f;          // Fixed height
    
    [Header("Screen Bounds")]
    [SerializeField] private float nearZ = 4f;
    [SerializeField] private float nearMaxX = 3.3f;
    [SerializeField] private float farZ = 22f;
    [SerializeField] private float farMaxX = 8.8f;
    [SerializeField] private float goalHalfWidth = 1.2f;   // Half width of the goal

    public float CurrentGoalZ => currentGoal != null ? currentGoal.transform.position.z : 0f;
    public bool HasGoal => currentGoal != null;
    public Vector3 CurrentGoalPosition => currentGoal != null ? currentGoal.transform.position : Vector3.zero;

    private GameObject currentGoal;
    private GoalBehavior goalBehavior;
    private GameObject currentLife;
    private int spawnedGoalCount = 0;

    void Start()
    {
        SpawnNewGoal();
    }

    // Max X the goal center can reach at a given Z depth
    private float GetMaxX(float z)
    {
        float t = Mathf.InverseLerp(nearZ, farZ, z);
        return Mathf.Lerp(nearMaxX, farMaxX, t) - goalHalfWidth;
    }

    public void SpawnNewGoal()
    {
        spawnedGoalCount++;

        // --- Difficulty ---
        float progress = Mathf.Clamp01((spawnedGoalCount - 1) / (float)goalsToMaxDifficulty);
        Difficulty = difficultyCurve.Evaluate(progress);

        bool isFirst = spawnedGoalCount == 1;
        bool isBreather = !isFirst && breatherEvery > 0 && spawnedGoalCount % breatherEvery == 0;

        // --- Distance: close when easy, whole field as it gets harder ---
        float minZ = spawnAreaMin.position.z;
        float maxZ = Mathf.Lerp(easyMaxZ, spawnAreaMax.position.z, Difficulty);
        if (isBreather) maxZ = Mathf.Lerp(minZ, maxZ, 0.4f);   // Breather: near side
        float randomZ = Random.Range(minZ, maxZ);

        // --- Sway width grows with difficulty but never leaves the screen ---
        float limit = Mathf.Max(GetMaxX(randomZ), 0f);
        float wantedDistance = Mathf.Lerp(minMoveDistance, maxMoveDistance, Difficulty);
        float usableDistance = Mathf.Min(wantedDistance, limit);

        float centerRange = Mathf.Max(limit - usableDistance, 0f);
        float randomX = Random.Range(-centerRange, centerRange);
        Vector3 spawnPosition = new Vector3(randomX, spawnAreaMin.position.y, randomZ);

        // --- Create or move the goal (reused, never re-instantiated) ---
        if (currentGoal == null)
        {
            currentGoal = Instantiate(goalPrefab, spawnPosition, goalPrefab.transform.rotation);
            goalBehavior = currentGoal.GetComponent<GoalBehavior>();
            if (goalBehavior == null) goalBehavior = currentGoal.AddComponent<GoalBehavior>();
        }
        else
        {
            currentGoal.transform.position = spawnPosition;
        }

        // --- Movement ---
        if (isFirst || isBreather)
        {
            goalBehavior.enabled = false;   // Static goal
            if (pathIndicator != null) pathIndicator.Hide();
        }
        else
        {
            float speed = Mathf.Lerp(minSpeed, maxSpeed, Difficulty);
            int startSide = Random.value > 0.5f ? 1 : -1;

            goalBehavior.enabled = true;
            goalBehavior.Initialize(speed, usableDistance, startSide);

            if (pathIndicator != null)
                pathIndicator.Bind(currentGoal.transform, goalBehavior.StartX, goalBehavior.Distance);
        }

        // --- Move an uncollected life pickup in line with the new goal ---
        if (currentLife != null) RepositionLife();
    }

    public void SpawnLifeOnPath()
    {
        // Don't spawn another while one is uncollected
        if (currentLife != null) return;
        if (lifePrefab == null) return;

        currentLife = Instantiate(lifePrefab, GetLifePosition(), Quaternion.identity);

        // Inject the dependency so the pickup can notify us when collected
        ExtraLife life = currentLife.GetComponent<ExtraLife>();
        if (life != null) life.SetSpawner(this);
    }

    // Called by ExtraLife when the pickup is collected
    public void NotifyLifeCollected()
    {
        currentLife = null;
    }

    private void RepositionLife()
    {
        currentLife.transform.position = GetLifePosition();
    }

    private Vector3 GetLifePosition()
    {
        if (currentGoal == null)
            return new Vector3(0f, lifeY, transform.position.z + lifeZOffset);
    
        float goalZ = currentGoal.transform.position.z;
    
        // Moving goal: the middle of its path is the sway center (StartX)
        // Static goal: its current X already is the center
        float centerX = (goalBehavior != null && goalBehavior.enabled)
                      ? goalBehavior.StartX
                      : currentGoal.transform.position.x;
    
        return new Vector3(centerX, lifeY, goalZ + lifeZOffset);
    }
}