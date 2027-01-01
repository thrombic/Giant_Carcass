using UnityEngine;
using UnityEngine.InputSystem;

public sealed class MapPoint : MonoBehaviour
{
    public bool station;
    public Sprite stationArt;
    public Sprite savedArt;
    SpriteRenderer art;
    public float radius = 6;
    float feedback;
    TextMesh prompt;

    void Start()
    {
        if (!station) return;
        prompt = new GameObject("Station signal").AddComponent<TextMesh>();
        prompt.transform.SetParent(transform, false);
        prompt.transform.localPosition = Vector3.up * 6;
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.fontSize = 64;
        prompt.characterSize = 0.22f;
        prompt.color = new Color32(255,135,225,255);
        prompt.GetComponent<MeshRenderer>().sortingOrder = 100;
        if (stationArt)
        {
            art = gameObject.AddComponent<SpriteRenderer>();
            art.sprite = stationArt;
            art.sortingOrder = 10;
        }
    }

    void Update()
    {
        var manager = GameSceneManager.Instance;
        if (!station || !manager || !manager.Player || manager.IsTransitioning || Time.timeScale == 0) return;
        bool near = Vector2.Distance(transform.position,manager.Player.transform.position) <= radius;
        if (near && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            var map = FindFirstObjectByType<ExplorationMap>();
            if (map && TryGetComponent(out SpawnPoint spawn) && map.SaveStation(spawn))
            {
                if (art && savedArt) art.sprite = savedArt;
                feedback = Time.time + 2;
            }
        }
        prompt.text = Time.time < feedback ? "SAVED" : near ? "E  SAVE + MAP" : stationArt ? "" : "+";
    }
}
