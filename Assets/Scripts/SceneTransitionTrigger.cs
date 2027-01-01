using UnityEngine;

/// <summary>
/// Door / room-edge trigger. Needs a Collider2D with "Is Trigger" enabled.
/// Set targetScene and the id of the SpawnPoint in that scene where the player should appear.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class SceneTransitionTrigger : MonoBehaviour
{
    [SerializeField] private string targetScene;
    [SerializeField] private string targetSpawnId = "Default";
    [SerializeField] private string playerTag = "Player";

    [Tooltip("If true, the player must press the interact key instead of just touching the trigger (doors vs. room edges).")]
    [SerializeField] private bool requireInteract = false;
    [SerializeField] private KeyCode interactKey = KeyCode.W;

    private bool playerInside;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag)) return;
        playerInside = true;
        if (!requireInteract) Go();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag(playerTag)) playerInside = false;
    }

    private void Update()
    {
        if (requireInteract && playerInside && Input.GetKeyDown(interactKey)) Go();
    }

    private void Go()
    {
        var manager = GameSceneManager.Instance;
        if (!manager || manager.IsTransitioning || !Application.CanStreamedLevelBeLoaded(targetScene)) return;
        if (manager.Player && manager.Player.TryGetComponent(out PlayerController player))
            player.PlayWalkedExit();
        manager.LoadRoom(targetScene, targetSpawnId);
    }
}
