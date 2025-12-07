using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.AI;

// REQUIREMENT: The Pack Manager now needs a NavMeshAgent to stick to the terrain
[RequireComponent(typeof(NavMeshAgent))]
public class PackManager : MonoBehaviour
{
    public enum PackState { Resting, Patrolling, Scouting, Hunting, Feeding }
    public enum HuntPhase { Isolation, Pursuit, FinalAttack }

    [Header("Pack Composition")]
    public GameObject wolfPrefab;
    public int packSize = 5;
    public List<WolfAgent> wolves = new List<WolfAgent>();

    [Header("State Control")]
    public PackState currentState = PackState.Resting;
    public HuntPhase currentHuntPhase = HuntPhase.Isolation;

    [Header("Senses & Targets")]
    public LayerMask preyLayer;
    public Transform targetPrey;
    public float detectionRadius = 30f;

    [Header("Formations")]
    public float safeDistance = 5f;

    // Internal
    private NavMeshAgent leaderAgent; // The "Ghost" agent for the manager
    private float roleUpdateTimer = 0f;

    void Start()
    {
        leaderAgent = GetComponent<NavMeshAgent>();

        // --- FIX: Force the Manager to snap to the valid NavMesh immediately ---
        NavMeshHit hit;
        // Check within 10 units for valid ground
        if (NavMesh.SamplePosition(transform.position, out hit, 10f, NavMesh.AllAreas))
        {
            transform.position = hit.position; // Move the object
            leaderAgent.Warp(hit.position);    // meaningful placement for the Agent
            leaderAgent.enabled = true;        // Ensure it's on
     Debug.Log($"PackManager: Successfully placed on NavMesh at {hit.position}");
}
      else
    {
   Debug.LogError("PackManager: Could not find NavMesh near the Manager object! Is it baked?");
        leaderAgent.enabled = false; // Disable to prevent crashing
        }
        // -----------------------------------------------------------------------

        leaderAgent.speed = 3.5f;
        leaderAgent.radius = 0.5f;
        leaderAgent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

        // Only spawn if we successfully placed the manager
    if (leaderAgent.isOnNavMesh)
        {
  SpawnPack();
            SetNewPatrolPoint();
   }
    }

    void Update()
    {
     switch (currentState)
        {
            case PackState.Resting:
          HandleResting();
 break;
            case PackState.Patrolling:
  HandlePatrolling();
    CheckForPrey();
   break;
            case PackState.Scouting:
             HandleScouting();
  break;
            case PackState.Hunting:
        HandleHunting();
                break;
  }
    }

    // --- 1. FIXED SPAWNING LOGIC ---
    // --- DEBUG SPAWNING LOGIC ---
    void SpawnPack()
    {
  Debug.Log("PackManager: Attempting to spawn pack...");

     wolves = new List<WolfAgent>();

      // 1. Check if Prefab exists
        if (wolfPrefab == null)
    {
         Debug.LogError("PackManager Error: 'Wolf Prefab' is empty! Assign it in the Inspector.");
            return;
    }

  for (int i = 0; i < packSize; i++)
        {
            // Get random 2D circle point
 Vector2 randomCircle = Random.insideUnitCircle * 5f;
       Vector3 spawnOffset = new Vector3(randomCircle.x, 0, randomCircle.y);

  // Calculate starting search point
        Vector3 attemptPos = transform.position + spawnOffset;

            // 2. NavMesh Sampling
       NavMeshHit hit;

     // INCREASED RANGE: Changed from 10f to 50f to find ground even if Manager is floating high
    if (NavMesh.SamplePosition(attemptPos, out hit, 50f, NavMesh.AllAreas))
       {
   GameObject obj = Instantiate(wolfPrefab, hit.position, Quaternion.identity);

                WolfAgent agent = obj.GetComponent<WolfAgent>();
                if (agent != null)
     {
 // 4. CRITICAL: Ensure the wolf's NavMeshAgent is also properly initialized
    NavMeshAgent wolfNavAgent = obj.GetComponent<NavMeshAgent>();
        if (wolfNavAgent != null)
      {
          wolfNavAgent.Warp(hit.position);
      Debug.Log($"PackManager: Spawned Wolf {i} successfully at {hit.position}");
}
      else
  {
        Debug.LogError($"PackManager Error: Spawned wolf '{obj.name}' does not have a NavMeshAgent component!");
           }
     
         wolves.Add(agent);
      }
    else
         {
      Debug.LogError($"PackManager Error: Spawned object '{obj.name}' does not have the 'WolfAgent' script attached!");
               Destroy(obj); // Clean up failed spawn
      }
            }
       else
 {
      Debug.LogError($"PackManager Error: Could not find NavMesh at {attemptPos}. Is the NavMesh baked? Is the Manager too far from the valid ground?");
            }
 }

        Debug.Log($"PackManager: Successfully spawned {wolves.Count} out of {packSize} wolves.");
    }

    // --- STATE HANDLERS ---

    void HandleResting()
  {
     leaderAgent.isStopped = true; // Stop the ghost leader

    float avgStamina = 0f;
        foreach (var w in wolves) { w.Rest(); avgStamina += w.StaminaPercentage; }
        if (wolves.Count > 0) avgStamina /= wolves.Count;

   if (avgStamina > 0.9f)
      {
     currentState = PackState.Patrolling;
            leaderAgent.isStopped = false; // Resume moving
  SetNewPatrolPoint();
        }
    }

    void HandlePatrolling()
    {
        // FIX: Use NavMeshAgent for the Manager instead of Vector3.MoveTowards
        if (!leaderAgent.pathPending && leaderAgent.remainingDistance < 5f)
        {
            SetNewPatrolPoint();
        }

        // Wolves follow the Ghost Leader
        for (int i = 0; i < wolves.Count; i++)
     {
   if (wolves[i] == null) continue;

     // Create a formation relative to the Manager's rotation
            Vector3 formationOffset = new Vector3(Mathf.Sin(i) * 3f, 0, -Mathf.Cos(i) * 3f);

            // Transform that offset to World Space based on where the Manager is facing
            Vector3 targetPos = transform.TransformPoint(formationOffset);

    wolves[i].MoveToLocation(targetPos, false);
        }
    }

    void HandleScouting()
    {
        if (targetPrey == null) { currentState = PackState.Patrolling; return; }

        float distanceToPrey = Vector3.Distance(transform.position, targetPrey.position);

        // Move Ghost Leader towards prey using NavMesh
        leaderAgent.SetDestination(targetPrey.position);
        leaderAgent.speed = 2.0f; // Slow stalk

        foreach (var w in wolves)
        {
            // Fan out behind
Vector3 spread = transform.position - (transform.forward * 5f) + (Random.insideUnitSphere * 3f);
    w.MoveToLocation(spread, false);
        }

        if (distanceToPrey < 15f)
  {
            currentState = PackState.Hunting;
        currentHuntPhase = HuntPhase.Isolation;
     }
    }

    void HandleHunting()
    {
 if (targetPrey == null) 
        { 
  currentState = PackState.Patrolling;
      // FIX: Re-enable the agent when exiting hunt mode
    if (!leaderAgent.enabled)
     {
     leaderAgent.enabled = true;
            }
            return; 
}

        if (Time.time > roleUpdateTimer)
        {
            AssignRoles();
            roleUpdateTimer = Time.time + 2.0f;
        }

        // FIX: Instead of disabling the agent, just move it manually while keeping it enabled
        // This prevents the agent from being permanently disabled
        if (leaderAgent.enabled)
        {
            leaderAgent.isStopped = true; // Stop automatic pathfinding
        }
    
        transform.position = targetPrey.position;

        // Execute Role Logic (Same as previous script)
    MoveWolvesToFormation();
    }

    // --- HELPERS ---

    void AssignRoles()
    {
        var sortedWolves = wolves.OrderByDescending(w => w.StaminaPercentage).ToList();
        for (int i = 0; i < sortedWolves.Count; i++)
        {
      if (i == 0) sortedWolves[i].currentRole = WolfRole.Chaser;
  else if (i <= 2) sortedWolves[i].currentRole = WolfRole.Flanker;
            else if (i <= 4) sortedWolves[i].currentRole = WolfRole.Ambusher;
    else sortedWolves[i].currentRole = WolfRole.Reserve;
        }
    }

    void MoveWolvesToFormation()
 {
        Vector3 preyPos = targetPrey.position;
     Vector3 preyVel = targetPrey.forward;

   foreach (var wolf in wolves)
        {
   Vector3 targetPos = preyPos;
          bool sprint = true;

   switch (wolf.currentRole)
     {
      case WolfRole.Chaser: targetPos = preyPos - (preyVel * safeDistance); break;
             case WolfRole.Flanker:
        Vector3 sideDir = (wolves.IndexOf(wolf) % 2 == 0) ? Vector3.right : Vector3.left;
   targetPos = preyPos + (targetPrey.TransformDirection(sideDir) * safeDistance * 1.5f);
               break;
       case WolfRole.Ambusher: targetPos = preyPos + (preyVel * safeDistance * 3f); break;
        case WolfRole.Reserve:
           targetPos = preyPos - (preyVel * safeDistance * 4f);
 sprint = false;
               break;
 }
wolf.MoveToLocation(targetPos, sprint);
        }
    }

    void CheckForPrey()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, detectionRadius, preyLayer);
        if (hits.Length > 0)
        {
            targetPrey = hits[0].transform;
   currentState = PackState.Scouting;
        }
  }

    void SetNewPatrolPoint()
    {
   // Get random point on NavMesh
        Vector3 randomDir = Random.insideUnitSphere * 40f;
   randomDir += transform.position;
        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomDir, out hit, 40f, NavMesh.AllAreas))
        {
  leaderAgent.SetDestination(hit.position);
      leaderAgent.speed = 3.5f;
            leaderAgent.isStopped = false; // Ensure it's moving
        }
}
}