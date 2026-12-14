using UnityEngine;

// Attach to an object with a trigger collider (2D or 3D).
public class Checkpoint : MonoBehaviour
{
    [SerializeField] private Transform spawnPoint; // optional; defaults to this object

    private bool activated;

    private void OnTriggerEnter(Collider other) => TryActivate(other.gameObject);

    private void OnTriggerEnter2D(Collider2D other) => TryActivate(other.gameObject);

    private void TryActivate(GameObject other)
    {
        if (activated) return;

        PlayerSaveable player = other.GetComponentInParent<PlayerSaveable>();
        if (player == null) return;

        Transform point = spawnPoint != null ? spawnPoint : transform;
        // Keep the player's own rotation so a rotated icon doesn't tilt the character.
        activated = player.SaveAt(point.position, player.transform.rotation);
    }
}
