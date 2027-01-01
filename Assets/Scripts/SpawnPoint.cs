using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks where the player appears in a room. Place one at each door/entrance
/// and give it an id that matches the SceneTransitionTrigger that leads here.
/// </summary>
public class SpawnPoint : MonoBehaviour
{
    private static readonly List<SpawnPoint> All = new List<SpawnPoint>();

    [Tooltip("Must be unique among SpawnPoints in this loaded room.")]
    [SerializeField] private string id = "Default";
    [Tooltip("1 = face right, -1 = face left, 0 = leave as is")]
    [SerializeField] private int faceDirection = 0;

    public string Id => id;
    public int FaceDirection => faceDirection;

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    public static SpawnPoint Find(string id)
    {
        foreach (SpawnPoint sp in All)
            if (sp.id == id) return sp;
        return null;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.3f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.right * 0.6f * Mathf.Sign(faceDirection == 0 ? 1 : faceDirection));
    }
}