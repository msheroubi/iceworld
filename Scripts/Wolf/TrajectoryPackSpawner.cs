using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using System.Linq;

[RequireComponent(typeof(LineRenderer))]
public class TrajectoryPackSpawner : MonoBehaviour
{
    public enum PackActivity { Idle, FollowingTrajectory, Flee }

    [Header("State Control")]
    public PackActivity currentActivity = PackActivity.FollowingTrajectory;
    public float idleDuration = 10f;
    private float stateTimer;

    [Header("Generation Settings")]
    public int pathStepCount = 10;      // How long the path is
    public float stepDistance = 8f;     // Distance between points
    public float meanderStrength = 30f; // How much the path curves (Amplitude)
    public float meanderFrequency = 0.5f;
    public LayerMask groundLayer;
    public LayerMask obstacleLayer;

    [Header("Pack Settings")]
    public GameObject wolfPrefab;
    public int packSize = 5;
    public Transform playerTransform;   // For Fleeing
    public float detectionRadius = 15f;

    [Header("Formation")]
    public float followSpeed = 3.5f;    // Speed of the pack along the line
    public float lineSpacing = 4.0f;
    public float idleRadius = 10f;

    // --- INTERNAL DATA ---
    private List<SimpleWolf> wolves = new List<SimpleWolf>();
    private List<SimpleWolf> sortedWolves;

    // Trajectory Data
    private List<Vector3> activeTrajectory = new List<Vector3>();
    private int currentPathIndex = 0;
    private LineRenderer pathVisualizer;
    private bool pathComplete = false;

    void Start()
    {
        // Setup Visuals
        pathVisualizer = GetComponent<LineRenderer>();
        pathVisualizer.widthMultiplier = 0.5f;
        pathVisualizer.positionCount = 0;

        // Auto-find player
        if (playerTransform == null && GameObject.FindGameObjectWithTag("Player"))
            playerTransform = GameObject.FindGameObjectWithTag("Player").transform;

        SpawnWolves();
        sortedWolves = wolves.OrderBy(w => w.WolfID).ToList();

        // Start by finding a path
        GenerateNewTrajectory();
    }

    void Update()
    {
        // 1. DANGER CHECK
        if (currentActivity != PackActivity.Flee && CheckForDanger())
        {
            TriggerFlee();
        }

        // 2. STATE LOGIC
        switch (currentActivity)
        {
            case PackActivity.FollowingTrajectory:
                HandleTrajectoryMovement();
                break;

            case PackActivity.Idle:
                HandleIdle();
                break;

            case PackActivity.Flee:
                HandleFlee();
                break;
        }
    }

    // =========================================================
    // 1. TRAJECTORY GENERATION (Adapted from Ski Script)
    // =========================================================

    void GenerateNewTrajectory()
    {
        activeTrajectory.Clear();
        currentPathIndex = 0;
        pathComplete = false;

        // A. Pick a random general direction (360 degrees)
        float randomAngle = Random.Range(0, 360f);
        Vector3 generalDirection = Quaternion.Euler(0, randomAngle, 0) * Vector3.forward;

        // B. Create the "Skeleton" (Jagged path with sine wave)
        List<Vector3> skeleton = new List<Vector3>();
        Vector3 currentPos = transform.position;
        skeleton.Add(currentPos);

        float phaseOffset = Random.Range(0f, 10f); // Randomize wave start

        for (int i = 0; i < pathStepCount; i++)
        {
            // 1. Calculate the Sine Wave offset
            float sine = Mathf.Sin((i * meanderFrequency) + phaseOffset);
            Quaternion turnRot = Quaternion.AngleAxis(sine * meanderStrength, Vector3.up);

            // 2. Apply rotation to our general direction
            Vector3 stepDir = turnRot * generalDirection;
            Vector3 targetPos = currentPos + (stepDir * stepDistance);

            // 3. Raycast to find ground height (Snap to terrain)
            NavMeshHit hit;
            // Use NavMesh raycast to ensure valid path
            if (NavMesh.SamplePosition(targetPos, out hit, 10f, NavMesh.AllAreas))
            {
                // Check for obstacles between points
                if (!Physics.Linecast(currentPos + Vector3.up, hit.position + Vector3.up, obstacleLayer))
                {
                    currentPos = hit.position;
                    skeleton.Add(currentPos);
                }
                else break; // Hit a wall, stop path here
            }
            else break; // Off map
        }

        // C. Smooth it (Catmull-Rom Spline)
        if (skeleton.Count > 2)
        {
            activeTrajectory = GenerateCatmullRomSpline(skeleton, 10); // 10 subdivisions for smoothness
            UpdateLineRenderer();
            currentActivity = PackActivity.FollowingTrajectory;
        }
        else
        {
            // Failed to generate valid path (maybe near wall), try again or Idle
            currentActivity = PackActivity.Idle;
            stateTimer = Time.time + 2f;
        }
    }

    // Standard Catmull-Rom Math (From your snippet)
    private List<Vector3> GenerateCatmullRomSpline(List<Vector3> controlPoints, int subdivisions)
    {
        List<Vector3> splinePoints = new List<Vector3>();
        List<Vector3> paddedPoints = new List<Vector3>(controlPoints);

        if (controlPoints.Count < 2) return controlPoints;

        // Pad start and end for continuity
        paddedPoints.Insert(0, controlPoints[0] - (controlPoints[1] - controlPoints[0]));
        paddedPoints.Add(controlPoints[controlPoints.Count - 1] + (controlPoints[controlPoints.Count - 1] - controlPoints[controlPoints.Count - 2]));

        for (int i = 0; i < paddedPoints.Count - 3; i++)
        {
            for (int step = 0; step < subdivisions; step++)
            {
                float t = step / (float)subdivisions;
                splinePoints.Add(GetCatmullRomPosition(t, paddedPoints[i], paddedPoints[i + 1], paddedPoints[i + 2], paddedPoints[i + 3]));
            }
        }
        splinePoints.Add(controlPoints[controlPoints.Count - 1]);
        return splinePoints;
    }

    private Vector3 GetCatmullRomPosition(float t, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
    {
        return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
    }

    void UpdateLineRenderer()
    {
        if (pathVisualizer != null)
        {
            pathVisualizer.positionCount = activeTrajectory.Count;
            // Lift line slightly so it's visible
            Vector3[] liftedPoints = activeTrajectory.Select(p => p + Vector3.up * 1.0f).ToArray();
            pathVisualizer.SetPositions(liftedPoints);
        }
    }

    // =========================================================
    // 2. MOVEMENT LOGIC
    // =========================================================

    [Header("Natural Movement Settings")]
    public float formationWidth = 8f;      // How wide the pack spreads left/right
    public float noiseFrequency = 0.2f;    // How fast they drift side-to-side (lower = slower drift)
    public float catchUpSpeed = 2.0f;      // Multiplier when they fall behind
    public float slowDownThreshold = 1.5f; // Distance at which they slow down

    // =========================================================
    // REPLACEMENT MOVEMENT LOGIC
    // =========================================================

    void HandleTrajectoryMovement()
    {
        if (activeTrajectory.Count == 0 || pathComplete)
        {
            currentActivity = PackActivity.Idle;
            stateTimer = Time.time + idleDuration;
            pathVisualizer.positionCount = 0;
            return;
        }

        // 1. Move the Ghost Leader (The invisible anchor)
        Vector3 targetWaypoint = activeTrajectory[currentPathIndex];
        transform.position = Vector3.MoveTowards(transform.position, targetWaypoint, followSpeed * Time.deltaTime);

        // Smooth rotation for the leader so the formation doesn't swing wildly
        Vector3 dirToWaypoint = (targetWaypoint - transform.position).normalized;
        if (dirToWaypoint != Vector3.zero)
        {
            Quaternion lookRot = Quaternion.LookRotation(dirToWaypoint);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 2f * Time.deltaTime);
        }

        if (Vector3.Distance(transform.position, targetWaypoint) < 1.0f)
        {
            currentPathIndex++;
            if (currentPathIndex >= activeTrajectory.Count) pathComplete = true;
        }

        // 2. Move Wolves Relative to Ghost Leader (No more Conga Line!)
        for (int i = 0; i < sortedWolves.Count; i++)
        {
            SimpleWolf wolf = sortedWolves[i];

            // A. Calculate "Ideal" Slot
            // Wolf 0 is at the front, others are spaced out behind the leader
            // We use a "Wedge" or "Blob" pattern roughly
            float rowDepth = i * lineSpacing;

            // B. Add Perlin Noise Drift
            // We use Time.time and the WolfID to generate unique, smooth noise
            float uniqueSeed = wolf.WolfID * 100f;
            float noise = Mathf.PerlinNoise(Time.time * noiseFrequency, uniqueSeed);
            // Map noise (0 to 1) to range (-1 to 1)
            float driftFactor = (noise - 0.5f) * 2f;

            // Calculate lateral offset (Left/Right drift)
            float lateralOffset = driftFactor * formationWidth;

            // C. Determine Target Position
            // Start at Leader position -> Move Back -> Move Left/Right
            Vector3 targetPos = transform.position - (transform.forward * rowDepth) + (transform.right * lateralOffset);

            // D. Elastic Speed (The "Accordion" Effect)
            float distToTarget = Vector3.Distance(wolf.transform.position, targetPos);
            float speedMult = 1.0f;

            if (distToTarget > 6.0f) speedMult = catchUpSpeed; // Sprint to catch up
            else if (distToTarget < slowDownThreshold) speedMult = 0.5f; // Slow down if too close

            // Send command
            wolf.GoTo(targetPos, speedMult);
        }
    }

    void HandleIdle()
    {
        // Wolves settle down and sit
        foreach (var wolf in wolves)
        {
            if (!wolf.IsSitting && wolf.GetRemainingDistance() < 1.5f)
                wolf.BeginSettlingSequence();
        }

        if (Time.time > stateTimer)
        {
            GenerateNewTrajectory(); // Time to move again!
        }
    }

    // =========================================================
    // 3. FLEE & UTILITY (Kept from previous)
    // =========================================================

    void HandleFlee()
    {
        if (Time.time > stateTimer)
        {
            currentActivity = PackActivity.Idle;
            stateTimer = Time.time + 2f; // Quick breath before pathfinding again
            return;
        }

        foreach (var wolf in wolves)
        {
            Vector3 runDir = (wolf.transform.position - playerTransform.position).normalized;
            wolf.GoTo(wolf.transform.position + (runDir * 10f), 2.0f);
        }
        // Move ghost leader too so they rejoin far away
        transform.position = wolves[0].transform.position;
    }

    bool CheckForDanger()
    {
        if (playerTransform == null) return false;
        return Vector3.Distance(transform.position, playerTransform.position) < detectionRadius;
    }

    void TriggerFlee()
    {
        currentActivity = PackActivity.Flee;
        stateTimer = Time.time + 8f; // Flee duration
        pathVisualizer.positionCount = 0; // Hide path
    }

    void SpawnWolves()
    {
        if (wolfPrefab == null) return;
        for (int i = 0; i < packSize; i++)
        {
            Vector3 spawnPos = transform.position + Random.insideUnitSphere * 2f;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(spawnPos, out hit, 10f, NavMesh.AllAreas))
            {
                GameObject newWolf = Instantiate(wolfPrefab, hit.position, Quaternion.identity);
                SimpleWolf w = newWolf.GetComponent<SimpleWolf>();
                if (w) wolves.Add(w);
            }
        }
    }
}