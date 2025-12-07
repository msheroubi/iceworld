using UnityEngine;
using UnityEngine.AI;

public enum WolfRole { Unassigned, Chaser, Flanker, Ambusher, Reserve }

[RequireComponent(typeof(NavMeshAgent))]
public class WolfAgent : MonoBehaviour
{
    [Header("Biological Stats")]
    public float maxFatigue = 100f;
    public float currentFatigue = 0f;
    public float recoveryRate = 5f;
    public float fatigueRate = 10f; // How fast they tire when sprinting

    [Header("Movement Stats")]
    // 8 km/h ~ 2.2 m/s | 60 km/h ~ 16.6 m/s
    public float trotSpeed = 3.5f; // Scaled down slightly for Game Feel
    public float sprintSpeed = 12.0f;

    [Header("Current Status")]
    public WolfRole currentRole = WolfRole.Unassigned;
    public bool isExhausted = false;

    private NavMeshAgent agent;
    private Animator animator; // Assumed you have one

    public float StaminaPercentage => 1f - (currentFatigue / maxFatigue);

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        // Randomize slight variance so they don't act like clones
        sprintSpeed += Random.Range(-1f, 1f);
        maxFatigue += Random.Range(-10f, 10f);
    }

    void Update()
    {
        // Update Animator speed for blending
        if (animator != null)
            animator.SetFloat("Speed", agent.velocity.magnitude);
    }

    public void MoveToLocation(Vector3 target, bool isSprinting)
    {
        // 1. Terrain Modifier (Simulated)
        // In a full implementation, we'd raycast down to check if we are on a "Road" or "Forest"
        // and apply a speed multiplier. For now, we use baseline.

        float desiredSpeed = isSprinting ? sprintSpeed : trotSpeed;

        // 2. Fatigue Logic
        if (isSprinting && !isExhausted)
        {
            currentFatigue += fatigueRate * Time.deltaTime;
            if (currentFatigue >= maxFatigue)
            {
                isExhausted = true;
                currentRole = WolfRole.Reserve; // Auto-demote self if logic fails
            }
        }
        else
        {
            // Recover while trotting or resting
            currentFatigue -= recoveryRate * Time.deltaTime;
            if (currentFatigue <= 0)
            {
                currentFatigue = 0;
                isExhausted = false;
            }

            // If exhausted, force slow speed
            if (isExhausted) desiredSpeed = trotSpeed * 0.5f;
        }

        agent.speed = Mathf.Lerp(agent.speed, desiredSpeed, Time.deltaTime * 2f);
        agent.SetDestination(target);
    }

    public void Rest()
    {
        agent.isStopped = true;
        currentFatigue -= recoveryRate * 2f * Time.deltaTime; // Rest faster when stopped
        if (currentFatigue < 0) currentFatigue = 0;
    }
}