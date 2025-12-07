using UnityEngine;
using System.Collections.Generic;

public class Boid : MonoBehaviour
{
    // State
    Vector3 velocity;

    // We cache the manager to access settings
    BoidManager manager;

    public void Initialize(BoidManager manager, Vector3 initialVelocity)
    {
        this.manager = manager;
        this.velocity = initialVelocity;
    }

    public void UpdateBoid(List<Boid> allBoids)
    {
        Vector3 separation = Vector3.zero;
        Vector3 alignment = Vector3.zero;
        Vector3 cohesion = Vector3.zero;
        Vector3 boundsForce = Vector3.zero; // <--- NEW VARIABLE

        int neighbors = 0;

        foreach (Boid b in allBoids)
        {
            if (b == this) continue;
            float distance = Vector3.Distance(transform.position, b.transform.position);

            if (distance < manager.perceptionRadius)
            {
                separation += (transform.position - b.transform.position) / distance;
                alignment += b.velocity;
                cohesion += b.transform.position;
                neighbors++;
            }
        }

        // --- NEW: CALCULATE BOUNDS FORCE ---
        Vector3 offsetToCenter = manager.transform.position - transform.position;
        // If we are further out than the radius...
        if (offsetToCenter.magnitude >= manager.boundsRadius)
        {
            // Create a force pointing back to the center
            boundsForce = offsetToCenter.normalized * manager.boundsWeight;
        }
        // -----------------------------------

        Vector3 acceleration = Vector3.zero;

        if (neighbors > 0)
        {
            separation /= neighbors;
            alignment /= neighbors;
            cohesion /= neighbors;

            cohesion = (cohesion - transform.position);

            separation = separation.normalized * manager.separationWeight;
            alignment = alignment.normalized * manager.alignmentWeight;
            cohesion = cohesion.normalized * manager.cohesionWeight;
        }

        // Add the bounds force to the total acceleration
        acceleration = separation + alignment + cohesion + boundsForce;

        velocity += acceleration * Time.deltaTime;

        float speed = velocity.magnitude;
        Vector3 dir = velocity / speed;
        speed = Mathf.Clamp(speed, manager.minSpeed, manager.maxSpeed);
        velocity = dir * speed;

        transform.position += velocity * Time.deltaTime;
        transform.forward = dir;
    }
}