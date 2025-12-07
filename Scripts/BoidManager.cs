using UnityEngine;
using System.Collections.Generic;

public class BoidManager : MonoBehaviour
{
    [Header("Settings")]
    public Boid boidPrefab;
    public int spawnCount = 50;
    public float spawnRadius = 10f;

    [Header("Boid Settings")]
    [Range(0f, 10f)] public float minSpeed = 2f;
    [Range(0f, 10f)] public float maxSpeed = 5f;
    [Range(0f, 10f)] public float perceptionRadius = 2.5f;

    [Header("Behavior Weights")]
    [Range(0f, 5f)] public float separationWeight = 1.5f;
    [Range(0f, 5f)] public float alignmentWeight = 1.0f;
    [Range(0f, 5f)] public float cohesionWeight = 1.0f;

    private List<Boid> boids = new List<Boid>();

    [Header("Bounds Settings")]
    public float boundsRadius = 15f;
    [Range(0f, 10f)] public float boundsWeight = 3f; // Keep this high to ensure they turn

    // Optional: Draw the bounds in the editor so you can see it
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, boundsRadius);
    }

    void Start()
    {
        for (int i = 0; i < spawnCount; i++)
        {
            SpawnBoid();
        }
    }

    void SpawnBoid()
    {
        Vector3 randomPos = transform.position + Random.insideUnitSphere * spawnRadius;
        Boid newBoid = Instantiate(boidPrefab, randomPos, Quaternion.identity);

        // Give a random starting velocity
        Vector3 randomVelocity = Random.insideUnitSphere * maxSpeed;
        newBoid.Initialize(this, randomVelocity);

        boids.Add(newBoid);
    }

    void Update()
    {
        // Update every boid
        foreach (Boid b in boids)
        {
            // In a real game, you might want to optimize neighbor finding here
            // rather than passing the whole list.
            b.UpdateBoid(boids);
        }
    }
}