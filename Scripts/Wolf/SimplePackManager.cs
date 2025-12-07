using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using System.Linq;

public class SimplePackSpawner : MonoBehaviour
{
    // Added Flee to the Enum
    public enum PackActivity { Idle, Wander, Migrate, Flee }

    [Header("State Control")]
    public PackActivity currentActivity = PackActivity.Wander;
    public float stateDuration = 25f;
    private float nextStateChangeTime;

    [Header("References")]
    public Transform playerTransform; // DRAG YOUR PLAYER OBJECT HERE
    public GameObject wolfPrefab;

    [Header("Pack Settings")]
    public int packSize = 5;

    [Header("Spacing Settings")]
    public float wanderRadius = 30f;
    public float idleRadius = 12f;
    public float lineSpacing = 4.0f;

    [Header("Flee Settings")]
    public float detectionRadius = 15f; // How close player gets before they run
    public float scatterDistance = 25f; // How far they run away
    public float fleeDuration = 8f;     // How long they run before calming down

    private List<SimpleWolf> wolves = new List<SimpleWolf>();
    private List<SimpleWolf> sortedWolves;
    private Vector3 currentPackDestination;
    private float idleTimer = 0f;
    private float fleeEndTime = 0f; // Internal timer for the flee state

    void Start()
    {
        // Auto-find player if not assigned (Convenience)
        if (playerTransform == null && GameObject.FindGameObjectWithTag("Player"))
            playerTransform = GameObject.FindGameObjectWithTag("Player").transform;

        SpawnWolves();
        sortedWolves = wolves.OrderBy(w => w.WolfID).ToList();
        PickNewDestination();
        nextStateChangeTime = Time.time + stateDuration;
    }

    void Update()
    {
        // 1. GLOBAL DANGER CHECK
        // If we aren't already fleeing, check if player is too close
        if (currentActivity != PackActivity.Flee)
        {
            if (CheckForDanger())
            {
                TriggerFlee();
            }

            // Only do normal state transitions if NOT fleeing
            if (Time.time >= nextStateChangeTime)
            {
                TransitionToNextActivity();
            }
        }

        // 2. STATE LOGIC
        switch (currentActivity)
        {
            case PackActivity.Idle: HandleIdle(); break;
            case PackActivity.Wander: HandleWander(); break;
            case PackActivity.Migrate: HandleMigrate(); break;
            case PackActivity.Flee: HandleFlee(); break;
        }
    }

    // --- DANGER LOGIC ---

    bool CheckForDanger()
    {
        if (playerTransform == null) return false;

        // Check distance from the "Pack Center" (the spawner object)
        // You could also check individual wolves, but checking the center is cheaper
        float dist = Vector3.Distance(transform.position, playerTransform.position);

        // Also check if the player is close to any specific wolf (in case the pack is spread out)
        if (dist < detectionRadius) return true;

        foreach (var wolf in wolves)
        {
            if (Vector3.Distance(wolf.transform.position, playerTransform.position) < detectionRadius)
                return true;
        }

        return false;
    }

    void TriggerFlee()
    {
        Debug.Log("Wolf Pack Spooked! Scattering!");
        currentActivity = PackActivity.Flee;
        fleeEndTime = Time.time + fleeDuration;

        // IMPORTANT: Move the "Pack Center" far away immediately
        // This ensures that when they regroup, they regroup far away from the player
        PickNewDestinationAwayFromPlayer();
    }

    void HandleFlee()
    {
        // 1. Check if Flee is over
        if (Time.time > fleeEndTime)
        {
            // Calm down and return to wandering (which naturally regroups them)
            currentActivity = PackActivity.Wander;
            nextStateChangeTime = Time.time + stateDuration;
            return;
        }

        // 2. SCATTER LOGIC
        // Every wolf calculates its OWN vector away from the player
        foreach (var wolf in wolves)
        {
            // Vector from Player -> Wolf
            Vector3 runDirection = (wolf.transform.position - playerTransform.position).normalized;

            // Calculate a point far away in that direction
            Vector3 fleeTarget = wolf.transform.position + (runDirection * 10f); // Look 10m ahead

            // Use 2.0f speed multiplier for running
            wolf.GoTo(fleeTarget, 2.0f);
        }
    }

    // --- EXISTING STATE LOGIC (Unchanged mostly) ---

    void HandleIdle()
    {
        foreach (var wolf in wolves)
        {
            if (!wolf.IsSitting && wolf.GetRemainingDistance() < 1.5f)
                wolf.BeginSettlingSequence();
        }

        if (Time.time > idleTimer)
        {
            if (sortedWolves.Count > 0 && sortedWolves[0].IsSitting) sortedWolves[0].TriggerHowl();
            idleTimer = Time.time + Random.Range(8f, 15f);
        }
    }

    void HandleWander()
    {
        // Move the Pack Manager object smoothly to destination
        transform.position = Vector3.MoveTowards(transform.position, currentPackDestination, 3.5f * Time.deltaTime);

        if (HasPackArrived()) PickNewDestination();

        foreach (var wolf in wolves)
        {
            Vector3 pseudoRandomOffset = new Vector3(Mathf.Sin(wolf.WolfID), 0, Mathf.Cos(wolf.WolfID)) * 6.0f;
            wolf.GoTo(transform.position + pseudoRandomOffset);
        }
    }

    void HandleMigrate()
    {
        transform.position = Vector3.MoveTowards(transform.position, currentPackDestination, 4.0f * Time.deltaTime);

        if (HasPackArrived()) PickNewDestination();
        if (sortedWolves.Count == 0) return;

        sortedWolves[0].GoTo(currentPackDestination, 1.3f);
        Vector3 prevPos = sortedWolves[0].transform.position;
        Vector3 prevForward = sortedWolves[0].transform.forward;

        for (int i = 1; i < sortedWolves.Count; i++)
        {
            Vector3 target = prevPos - (prevForward * lineSpacing);
            sortedWolves[i].GoTo(target, 1.3f);
            prevPos = sortedWolves[i].transform.position;
            prevForward = sortedWolves[i].transform.forward;
        }
    }

    // --- TRANSITIONS & UTILITY ---

    void TransitionToNextActivity()
    {
        if (currentActivity == PackActivity.Wander) currentActivity = PackActivity.Migrate;
        else if (currentActivity == PackActivity.Migrate) currentActivity = PackActivity.Idle;
        else currentActivity = PackActivity.Wander;

        nextStateChangeTime = Time.time + stateDuration;

        if (currentActivity == PackActivity.Idle) PickNewIdlePositions();
        else PickNewDestination();
    }

    void PickNewIdlePositions()
    {
        Vector3 packRestCenter = transform.position + (Random.insideUnitSphere * wanderRadius);
        NavMeshHit centerHit;
        if (NavMesh.SamplePosition(packRestCenter, out centerHit, 20f, NavMesh.AllAreas))
        {
            packRestCenter = centerHit.position;
            transform.position = packRestCenter; // Sync manager
        }

        for (int i = 0; i < wolves.Count; i++)
        {
            Vector3 randomOffset = Random.insideUnitSphere * idleRadius;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(packRestCenter + randomOffset, out hit, 10f, NavMesh.AllAreas))
            {
                wolves[i].GoTo(hit.position, 0.8f);
            }
        }
    }

    // NEW: Pick a destination specifically away from the danger
    void PickNewDestinationAwayFromPlayer()
    {
        // Direction from Player -> Pack
        Vector3 awayDir = (transform.position - playerTransform.position).normalized;

        // Pick a spot 40-50 units away in that direction
        Vector3 targetPos = transform.position + (awayDir * 50f);

        // Add a little randomness so it's not a perfect straight line
        targetPos += Random.insideUnitSphere * 10f;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(targetPos, out hit, 30f, NavMesh.AllAreas))
        {
            currentPackDestination = hit.position;
        }
        else
        {
            // Fallback if that spot is off the map
            PickNewDestination();
        }
    }

    // (KEEP SpawnWolves, PickNewDestination, HasPackArrived, OnDrawGizmos from previous script)
    // Included generic ones here for compilation safety if copying full file
    void SpawnWolves()
    {
        if (wolfPrefab == null) return;
        for (int i = 0; i < packSize; i++)
        {
            Vector3 spawnPos = transform.position + Random.insideUnitSphere * 5f;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(spawnPos, out hit, 10f, NavMesh.AllAreas))
            {
                GameObject newWolf = Instantiate(wolfPrefab, hit.position, Quaternion.identity);
                SimpleWolf wolfScript = newWolf.GetComponent<SimpleWolf>();
                if (wolfScript != null) wolves.Add(wolfScript);
            }
        }
    }
    void PickNewDestination()
    {
        Vector3 randomDir = Random.insideUnitSphere * wanderRadius;
        randomDir += transform.position;
        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomDir, out hit, wanderRadius, NavMesh.AllAreas))
            currentPackDestination = hit.position;
    }
    bool HasPackArrived()
    {
        int arrivedCount = 0;
        foreach (var wolf in wolves) if (wolf.GetRemainingDistance() < 3f) arrivedCount++;
        return arrivedCount >= (wolves.Count / 2);
    }
    void OnDrawGizmos()
    {
        Gizmos.color = (currentActivity == PackActivity.Flee) ? Color.red : Color.green;
        Gizmos.DrawWireSphere(currentPackDestination, 1f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}