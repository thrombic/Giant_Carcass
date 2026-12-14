using UnityEngine;
using UnityEngine.SceneManagement;

// Attach to your player's root object.
public class PlayerSaveable : MonoBehaviour
{
    [SerializeField] private bool loadOnStart = true;

    private void Start()
    {
        if (loadOnStart) Load();
    }

    // Saves where the player is right now.
    public bool Save()
    {
        return SaveAt(transform.position, transform.rotation);
    }

    // Saves a specific spawn point (used by checkpoints).
    public bool SaveAt(Vector3 position, Quaternion rotation)
    {
        return SaveSystem.Save(new SaveData
        {
            sceneName = SceneManager.GetActiveScene().name,
            playerPosition = position,
            playerRotation = rotation
        });
    }

    // Moves the player to the saved spot. Also usable for respawning after death.
    public bool Load()
    {
        SaveData data = SaveSystem.Load();
        if (data == null || data.sceneName != SceneManager.GetActiveScene().name) return false;

        // A CharacterController would override the teleport, so switch it off briefly.
        CharacterController controller = GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (wasEnabled) controller.enabled = false;

        transform.SetPositionAndRotation(data.playerPosition, data.playerRotation);

        // Stop any leftover momentum.
        if (TryGetComponent(out Rigidbody body) && !body.isKinematic)
        {
            body.position = data.playerPosition;
            body.rotation = data.playerRotation;
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = Vector3.zero;
#else
            body.velocity = Vector3.zero;
#endif
            body.angularVelocity = Vector3.zero;
        }

        if (TryGetComponent(out Rigidbody2D body2D))
        {
            body2D.position = data.playerPosition;
            body2D.rotation = data.playerRotation.eulerAngles.z;
#if UNITY_6000_0_OR_NEWER
            body2D.linearVelocity = Vector2.zero;
#else
            body2D.velocity = Vector2.zero;
#endif
            body2D.angularVelocity = 0f;
        }

        if (wasEnabled) controller.enabled = true;
        return true;
    }
}
