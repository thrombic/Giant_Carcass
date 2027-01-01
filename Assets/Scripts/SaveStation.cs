using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(SpawnPoint))]
public sealed class SaveStation : MonoBehaviour
{
    [Header("Visuals")]
    [Tooltip("Assign station artwork here. Use the SpriteRenderer's Material for a custom shader.")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("Optional alternate image shown after this station saves.")]
    [SerializeField] private Sprite savedSprite;
    [SerializeField] private Color savedTint = new Color(0.35f, 1f, 0.45f, 1f);
    [Tooltip("Optional Animator. Its controller can use the Saved trigger for the save animation.")]
    [SerializeField] private Animator animator;
    [SerializeField] private string savedTrigger = "Saved";

    private readonly HashSet<Collider2D> playerColliders = new HashSet<Collider2D>();
    private PlayerController nearbyPlayer;
    private SpawnPoint spawnPoint;
    private Sprite initialSprite;
    private Color initialColor;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (animator == null) animator = GetComponent<Animator>();
        spawnPoint = GetComponent<SpawnPoint>();
        initialSprite = spriteRenderer.sprite;
        initialColor = spriteRenderer.color;
    }

    private void OnEnable()
    {
        GameSceneManager.OnRoomLoaded += HandleRoomLoaded;
    }

    private void Start()
    {
        ShowInitialVisual();
    }

    private void OnDisable()
    {
        GameSceneManager.OnRoomLoaded -= HandleRoomLoaded;

        if (nearbyPlayer != null)
            nearbyPlayer.ClearNearbySaveStation(this);

        nearbyPlayer = null;
        playerColliders.Clear();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null) return;

        if (nearbyPlayer != null && nearbyPlayer != player) return;

        bool firstContact = playerColliders.Count == 0;
        nearbyPlayer = player;
        playerColliders.Add(other);
        player.SetNearbySaveStation(this);

        if (firstContact)
            Debug.Log("[SaveStation] Player collided with " + name + ".", this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null || player != nearbyPlayer) return;

        playerColliders.Remove(other);
        if (playerColliders.Count != 0) return;

        player.ClearNearbySaveStation(this);
        nearbyPlayer = null;
    }

    public void Interact(PlayerController player)
    {
        if (player != nearbyPlayer) return;

        GameSceneManager manager = GameSceneManager.Instance;
        if (manager == null)
        {
            Debug.LogError("[SaveStation] No GameSceneManager is active; checkpoint was not saved.");
            return;
        }

        if (manager.SaveCheckpoint(spawnPoint.Id))
        {
            ShowSavedVisual();
            Debug.Log("[SaveStation] Save successful.", this);
        }
    }

    private void HandleRoomLoaded(string roomName)
    {
        if (roomName == gameObject.scene.name)
            ShowInitialVisual();
    }

    private void ShowSavedVisual()
    {
        spriteRenderer.color = savedTint;

        if (animator == null || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null)
        {
            if (savedSprite != null)
                spriteRenderer.sprite = savedSprite;
            return;
        }

        if (HasSavedTrigger())
        {
            animator.ResetTrigger(savedTrigger);
            animator.SetTrigger(savedTrigger);
        }
        else
        {
            Debug.LogWarning($"[SaveStation] Animator controller needs a '{savedTrigger}' trigger parameter.");
            if (savedSprite != null)
                spriteRenderer.sprite = savedSprite;
        }
    }

    private void ShowInitialVisual()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            if (HasSavedTrigger())
                animator.ResetTrigger(savedTrigger);
            animator.Rebind();
        }

        spriteRenderer.sprite = initialSprite;
        spriteRenderer.color = initialColor;
    }

    private bool HasSavedTrigger()
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger &&
                parameter.name == savedTrigger)
                return true;

        return false;
    }
}
