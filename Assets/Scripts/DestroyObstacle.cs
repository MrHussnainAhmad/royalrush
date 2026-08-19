using UnityEngine;

public class DestroyObstacle : MonoBehaviour
{
    void OnTriggerEnter(Collider col)
    {
        if (col.attachedRigidbody != null && !col.CompareTag("Player"))
        {
            RuntimeObjectPool.Release(col.attachedRigidbody.gameObject);
        }
    }
}
