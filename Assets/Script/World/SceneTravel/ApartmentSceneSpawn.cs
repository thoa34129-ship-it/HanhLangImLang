using UnityEngine;

[DisallowMultipleComponent]
public class ApartmentSceneSpawn : MonoBehaviour
{
    public string spawnId = "Hall_FromTown";
    public bool defaultOnStart;
    [Min(0.01f)] public float playerScaleRelativeToTown = 1f;
    public bool indoorLighting;

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.2f, 0.2f);
        Gizmos.DrawRay(transform.position + Vector3.up * 0.2f, transform.forward);
    }
}
