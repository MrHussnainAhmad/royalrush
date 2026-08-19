using UnityEngine;

public class ObstacleMover : MonoBehaviour
{
    LevelGenerator levelGenerator;
    Rigidbody rb;

    void Start()
    {
        levelGenerator = FindAnyObjectByType<LevelGenerator>();
        
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.useGravity = true;
        rb.isKinematic = false;

        Destroy(gameObject, 15f);
    }

    void FixedUpdate()
    {
        if (levelGenerator != null)
        {
            float speed = levelGenerator.MoveSpeed;
            Vector3 vel = rb.linearVelocity;
            vel.z = -Mathf.Abs(speed);
            rb.linearVelocity = vel;
        }

        if (transform.position.z < -3f || transform.position.y < -10f)
        {
            Destroy(gameObject);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            enabled = false;
        }
    }
}