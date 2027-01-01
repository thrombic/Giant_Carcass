using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene manager for a 2D metroidvania using a PERSISTENT SCENE + ADDITIVE ROOMS.
///
/// Persistent scene (never unloaded) contains: this manager, the main camera,
/// the player, the fade canvas, the EventSystem, audio listener, UI, etc.
/// Room scenes contain ONLY level content (tilemaps, enemies, pickups, SpawnPoints, triggers).
///
/// No DontDestroyOnLoad is needed: the persistent scene is simply never unloaded.
/// </summary>
public class GameSceneManager : MonoBehaviour
{
    public static GameSceneManager Instance { get; private set; }

    [Header("References (all live in the Persistent scene)")]
    [SerializeField] private CanvasGroup fadeGroup;
    [SerializeField] private GameObject player;
    [SerializeField] private string playerTag = "Player"; // fallback if player isn't assigned

    [Header("Settings")]
    [SerializeField] private string firstRoom = "GymScene";
    [SerializeField] private string defaultSpawnId = "Default";
    [SerializeField] private float fadeDuration = 0.35f;

    // Hook these for camera snapping, input locking, music, etc.
    public static event Action<string> OnTransitionStarted;      // target room name
    public static event Action<string> OnRoomLoaded;             // room loaded + player placed, screen still black
    public static event Action<GameObject> OnPlayerRepositioned; // player warped (snap/warp your camera here)
    public static event Action OnTransitionFinished;
    public static event Action<string, string> OnCheckpointChanged;

    public bool IsTransitioning { get; private set; }
    public GameObject Player => player;
    public string CurrentRoomName => currentRoom.IsValid() ? currentRoom.name : null;

    private Scene currentRoom;
    private readonly HashSet<string> visitedRooms = new HashSet<string>();
    private string checkpointRoom;
    private string checkpointSpawnId;

    private const string SaveKey = "SceneManagerSave";

    // ---------------------------------------------------------------- Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[GameSceneManager] Duplicate manager found, destroying it.");
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (player == null)
            player = GameObject.FindGameObjectWithTag(playerTag);

        checkpointSpawnId = defaultSpawnId;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // Use an already-loaded room, such as when the game is launched from one.
        bool startMenuLoaded = false;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s == gameObject.scene) continue;
            if (s.name == "StartMenu")
            {
                startMenuLoaded = true;
                continue;
            }

            currentRoom = s;
            SceneManager.SetActiveScene(s);
            SetFade(1f);
            if (LoadGame()) return;

            visitedRooms.Add(s.name);
            checkpointRoom = s.name;
            checkpointSpawnId = defaultSpawnId;
            PlacePlayer(defaultSpawnId);
            OnRoomLoaded?.Invoke(s.name);
            SetFade(0f);
            return;
        }

        if (startMenuLoaded)
        {
            SetFade(0f);
            return;
        }

        SetFade(1f);
        if (LoadGame()) return;

        checkpointRoom = firstRoom;
        checkpointSpawnId = defaultSpawnId;
        LoadRoom(firstRoom, defaultSpawnId);
    }

    // ---------------------------------------------------------------- Public API

    /// <summary>Go to a room and place the player at the SpawnPoint with the given id.</summary>
    public void LoadRoom(string roomName, string spawnId = null)
    {
        if (IsTransitioning) return;

        if (!Application.CanStreamedLevelBeLoaded(roomName))
        {
            Debug.LogError($"[GameSceneManager] Room '{roomName}' is not in Build Settings.");
            return;
        }

        StartCoroutine(TransitionRoutine(roomName, string.IsNullOrEmpty(spawnId) ? defaultSpawnId : spawnId));
    }

    /// <summary>Call from benches / save statues.</summary>
    public void SetCheckpoint(string spawnId)
    {
        checkpointRoom = CurrentRoomName;
        checkpointSpawnId = spawnId;
    }

    public bool SaveCheckpoint(string spawnId)
    {
        if (string.IsNullOrWhiteSpace(CurrentRoomName))
        {
            Debug.LogError("[GameSceneManager] Cannot save a checkpoint before a room is loaded.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(spawnId))
        {
            Debug.LogError("[GameSceneManager] Cannot save a checkpoint without a spawn point id.");
            return false;
        }

        SetCheckpoint(spawnId);
        visitedRooms.Add(checkpointRoom);
        Save();
        OnCheckpointChanged?.Invoke(checkpointRoom, checkpointSpawnId);
        return true;
    }

    public bool IsSavedCheckpoint(string roomName, string spawnId)
    {
        return checkpointRoom == roomName && checkpointSpawnId == spawnId;
    }

    /// <summary>Call after the player dies. Reloads the checkpoint room (which also resets it).</summary>
    public void RespawnAtCheckpoint() => LoadRoom(checkpointRoom, checkpointSpawnId);

    public bool HasVisited(string roomName) => visitedRooms.Contains(roomName);
    public IReadOnlyCollection<string> VisitedRooms => visitedRooms;

    // ---------------------------------------------------------------- Transition

    private IEnumerator TransitionRoutine(string roomName, string spawnId)
    {
        IsTransitioning = true;
        OnTransitionStarted?.Invoke(roomName);

        SetPlayerFrozen(true);
        yield return Fade(1f);

        // 1) Unload the old room first so its SpawnPoints/colliders are gone.
        if (currentRoom.IsValid() && currentRoom.isLoaded)
        {
            AsyncOperation unload = SceneManager.UnloadSceneAsync(currentRoom);
            while (unload != null && !unload.isDone) yield return null;
        }

        // 2) Load the new room additively.
        AsyncOperation load = SceneManager.LoadSceneAsync(roomName, LoadSceneMode.Additive);
        while (!load.isDone) yield return null;

        currentRoom = SceneManager.GetSceneByName(roomName);
        SceneManager.SetActiveScene(currentRoom); // so lighting + Instantiate() go to the room
        visitedRooms.Add(roomName);

        // Let the new room's Awake/OnEnable run (SpawnPoints register in OnEnable).
        yield return null;

        PlacePlayer(spawnId);
        OnRoomLoaded?.Invoke(roomName);

        SetPlayerFrozen(false);
        yield return Fade(0f);

        IsTransitioning = false;
        OnTransitionFinished?.Invoke();
    }

    private void PlacePlayer(string spawnId)
    {
        if (player == null)
        {
            Debug.LogError("[GameSceneManager] No player assigned or tagged '" + playerTag + "' in the Persistent scene.");
            return;
        }

        SpawnPoint spawn = SpawnPoint.Find(spawnId) ?? SpawnPoint.Find(defaultSpawnId);
        if (spawn == null)
        {
            Debug.LogWarning($"[GameSceneManager] No SpawnPoint '{spawnId}' or '{defaultSpawnId}' in '{CurrentRoomName}'. Player not moved.");
            return;
        }

        player.transform.position = spawn.transform.position;

        if (spawn.FaceDirection != 0)
        {
            Vector3 s = player.transform.localScale;
            s.x = Mathf.Abs(s.x) * Mathf.Sign(spawn.FaceDirection);
            player.transform.localScale = s;
        }

        OnPlayerRepositioned?.Invoke(player);

        CameraFollow cameraFollow = FindFirstObjectByType<CameraFollow>();
        if (cameraFollow != null)
            cameraFollow.SnapToTarget();
    }

    private void SetPlayerFrozen(bool frozen)
    {
        if (player == null) return;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb == null) return;

        if (frozen) rb.linearVelocity = Vector2.zero; // use rb.velocity on Unity 2022 and older
        rb.simulated = !frozen;
    }

    // ---------------------------------------------------------------- Fade

    private void SetFade(float alpha)
    {
        if (fadeGroup == null) return;
        fadeGroup.alpha = alpha;
        fadeGroup.blocksRaycasts = alpha > 0f;
    }

    private IEnumerator Fade(float target)
    {
        if (fadeGroup == null) yield break;

        fadeGroup.blocksRaycasts = true;
        float start = fadeGroup.alpha;
        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            fadeGroup.alpha = Mathf.Lerp(start, target, t / fadeDuration);
            yield return null;
        }

        SetFade(target);
    }

    // ---------------------------------------------------------------- Save / Load

    [Serializable]
    private class SaveData
    {
        public List<string> visited = new List<string>();
        public string checkpointRoom;
        public string checkpointSpawnId;
    }

    public void Save()
    {
        var data = new SaveData
        {
            visited = new List<string>(visitedRooms),
            checkpointRoom = checkpointRoom,
            checkpointSpawnId = checkpointSpawnId
        };
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    public bool LoadGame()
    {
        if (!PlayerPrefs.HasKey(SaveKey)) return false;

        var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
        if (data == null || string.IsNullOrWhiteSpace(data.checkpointRoom) ||
            !Application.CanStreamedLevelBeLoaded(data.checkpointRoom))
        {
            Debug.LogWarning("[GameSceneManager] Saved game is invalid or its checkpoint room is not in Build Settings.");
            return false;
        }

        visitedRooms.Clear();
        if (data.visited != null)
            foreach (string r in data.visited)
                if (!string.IsNullOrWhiteSpace(r)) visitedRooms.Add(r);

        checkpointRoom = data.checkpointRoom;
        checkpointSpawnId = string.IsNullOrWhiteSpace(data.checkpointSpawnId)
            ? defaultSpawnId
            : data.checkpointSpawnId;

        OnCheckpointChanged?.Invoke(checkpointRoom, checkpointSpawnId);
        LoadRoom(checkpointRoom, checkpointSpawnId);
        return true;
    }
}
