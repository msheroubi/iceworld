using UnityEngine;
using UnityEngine.AI;
using System.Collections; // Needed for Coroutines

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Animator))]
public class SimpleWolf : MonoBehaviour
{
    private NavMeshAgent agent;
    private Animator animator;

    public int WolfID { get; private set; }

    // State Tracking
    public bool IsSitting { get; private set; } = false;
    private bool isSettling = false; // Prevents spamming the command

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        agent.speed = Random.Range(3.0f, 4.5f);
        WolfID = GetInstanceID();
    }

    void Update()
    {
        // Smooth animation blending
        float currentSpeed = agent.velocity.magnitude;
        animator.SetFloat("Speed", currentSpeed, 0.2f, Time.deltaTime);
    }

    public void GoTo(Vector3 targetPosition, float speedMultiplier = 1f)
    {
        if (!agent.isOnNavMesh) return;

        // RESET EVERYTHING when told to move
        StopAllCoroutines();
        isSettling = false;
        IsSitting = false;
        animator.SetBool("IsSitting", false); // Stand up

        agent.isStopped = false;
        agent.speed = 3.5f * speedMultiplier;
        agent.SetDestination(targetPosition);
    }

    // --- NEW: The Complex "Settle Down" Routine ---
    public void BeginSettlingSequence()
    {
        // If we are already sitting or currently trying to sit, ignore this
        if (IsSitting || isSettling) return;

        StartCoroutine(SettleDownRoutine());
    }

    private IEnumerator SettleDownRoutine()
    {
        isSettling = true;

        // Step 1: Just stand there for a moment (catch breath/look around)
        // Randomize this so they don't all act at once
        float initialWait = Random.Range(1.0f, 4.0f);
        yield return new WaitForSeconds(initialWait);

        // Step 2: "The Circle" - Move to a tiny offset (like a dog circling to lie down)
        Vector3 randomAdjustment = transform.position + (Random.insideUnitSphere * 1.5f);
        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomAdjustment, out hit, 2f, NavMesh.AllAreas))
        {
            agent.SetDestination(hit.position);
            // Wait until we reach that tiny offset
            while (agent.remainingDistance > 0.5f && !agent.pathPending)
            {
                yield return null;
            }
        }

        // Step 3: Wait another tiny moment
        yield return new WaitForSeconds(Random.Range(0.5f, 1.5f));

        // Step 4: Finally Sit
        SitDown();
        isSettling = false; // Sequence complete
    }

    private void SitDown()
    {
        if (agent.isOnNavMesh) agent.isStopped = true;
        IsSitting = true;
        animator.SetBool("IsSitting", true);
    }

    public void TriggerHowl()
    {
        // Only howl if we aren't moving fast
        if (agent.velocity.magnitude < 0.1f)
        {
            animator.SetTrigger("Howl");
        }
    }

    public float GetRemainingDistance()
    {
        if (agent.pathPending || !agent.enabled || agent.isStopped) return float.MaxValue;
        return agent.remainingDistance;
    }
}