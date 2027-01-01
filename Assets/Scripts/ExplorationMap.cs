using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(200)]
public class ExplorationMap : MonoBehaviour
{
    const string SaveKey = "Exploration.v2";
    public const int Cell = 2;
    public const float Step = 0.5f;

    [System.Serializable]
    public class Room
    {
        public string name, zone;
        public Vector2 offset;
        public Rect outline;
        public List<Vector2Int> explored = new();
        public List<Rect> terrain = new();
        public List<Vector2> exits = new(), stations = new(), landmarks = new();
        [System.NonSerialized] public HashSet<Vector2Int> seen = new();

        public Room(string name, Vector2 offset, Rect outline, string zone)
        {
            this.name = name;
            this.offset = offset;
            this.outline = outline;
            this.zone = zone;
        }
    }

    [System.Serializable]
    class Atlas
    {
        public List<string> downloads = new();
        public string deathRoom;
        public Vector2 deathPosition;
        public List<Room> rooms = new()
        {
            new Room("GymScene", Vector2.zero, new Rect(-104,-28,208,56), "Intestinal Depths"),
            new Room("Obstacle", new Vector2(152,-6), new Rect(-40,-12,80,24), "Intestinal Depths"),
            new Room("FlukelordScene", new Vector2(18,-60), new Rect(-52,-24,104,48), "Intestinal Depths")
        };
    }

    Atlas atlas = new();
    public string DeathRoom => atlas.deathRoom;
    public Vector2 DeathPosition => atlas.deathPosition;
    HealthSystem health;
    MapVisibility visibility;
    bool showMini = true;
    readonly RaycastHit2D[] hits = new RaycastHit2D[32];
    readonly Dictionary<Collider2D, Bounds> blocks = new();
    public List<Room> Rooms => atlas.rooms;
    public Room Current { get; private set; }
    public Vector2 Position { get; private set; }
    public bool Downloaded(Room room) => atlas.downloads.Contains(room.zone);
    readonly List<Collider2D> solids = new();
    readonly List<Vector2> doors = new(), stations = new(), landmarks = new();
    MapGraphic mini, menu;
    Text title;
    int sceneHandle = -1;
    bool paused;
    float nextScan;

    public void Build(RectTransform panel)
    {
        if (PlayerPrefs.HasKey(SaveKey))
        {
            var saved = JsonUtility.FromJson<Atlas>(PlayerPrefs.GetString(SaveKey));
            atlas.downloads = saved.downloads;
            atlas.deathRoom = saved.deathRoom;
            atlas.deathPosition = saved.deathPosition;
            foreach (var old in saved.rooms)
            {
                var room = atlas.rooms.Find(r => r.name == old.name);
                if (room == null)
                {
                    room = old;
                    atlas.rooms.Add(room);
                }
                room.explored = old.explored;
                room.seen = new HashSet<Vector2Int>(room.explored);
                room.terrain = old.terrain;
                room.exits = old.exits;
                room.stations = old.stations;
                room.landmarks = old.landmarks;
            }
        }

        var canvas = panel.GetComponentInParent<Canvas>();
        var holder = new GameObject("Survey HUD", typeof(Canvas), typeof(CanvasScaler));
        holder.transform.SetParent(transform, false);
        var hud = holder.GetComponent<Canvas>();
        hud.renderMode = RenderMode.ScreenSpaceOverlay;
        hud.sortingOrder = canvas.sortingOrder - 101;
        var scaler = holder.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.matchWidthOrHeight = 0.5f;
        mini = Create(holder.transform, true);
        var box = mini.rectTransform;
        box.anchorMin = box.anchorMax = box.pivot = Vector2.one;
        box.sizeDelta = new Vector2(336,189);
        box.anchoredPosition = new Vector2(-24,-24);
        mini.gameObject.SetActive(false);

        menu = Create(panel, false);
        menu.rectTransform.anchorMin = Vector2.zero;
        menu.rectTransform.anchorMax = Vector2.one;
        menu.rectTransform.offsetMin = menu.rectTransform.offsetMax = Vector2.zero;
        title = new GameObject("Zone", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        title.transform.SetParent(panel, false);
        title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        title.fontSize = 26;
        title.color = new Color32(164,240,255,255);
        title.raycastTarget = false;
        var t = title.rectTransform;
        t.anchorMin = new Vector2(0,1);
        t.anchorMax = Vector2.one;
        t.offsetMin = new Vector2(22,-54);
        t.offsetMax = new Vector2(-22,-10);
    }

    MapGraphic Create(Transform parent, bool small)
    {
        var view = new GameObject("Survey", typeof(RectTransform), typeof(MapGraphic)).GetComponent<MapGraphic>();
        view.transform.SetParent(parent, false);
        view.map = this;
        view.small = small;
        view.raycastTarget = !small;
        return view;
    }

    public void SetPaused(bool value)
    {
        paused = value;
        mini.gameObject.SetActive(showMini && !value && Current != null);
        if (!value || Current == null) return;
        title.text = Current.zone.ToUpperInvariant() + "   /   " + Current.name;
        menu.Center();
    }

    void LateUpdate()
    {
        var manager = GameSceneManager.Instance;
        if (!manager || manager.IsTransitioning || !manager.Player)
        {
            mini.gameObject.SetActive(false);
            return;
        }
        if (paused) return;
        var scene = SceneManager.GetActiveScene();
        if (sceneHandle != scene.handle || Current?.name != scene.name)
        {
            sceneHandle = scene.handle;
            Bind(scene);
        }
        if (Current == null) return;
        Position = manager.Player.transform.position;
        if (!health && manager.Player.TryGetComponent(out health))
            health.Died += RecordDeath;
        if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
            showMini = !showMini;
        mini.gameObject.SetActive(showMini);
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.1f;
            Scan(Camera.main);
        }
        if (showMini) mini.SetVerticesDirty();
    }

    void OnDestroy()
    {
        if (health) health.Died -= RecordDeath;
    }

    void RecordDeath()
    {
        if (Current == null || !health) return;
        atlas.deathRoom = Current.name;
        atlas.deathPosition = health.transform.position;
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(atlas));
        PlayerPrefs.Save();
    }

    void Bind(Scene scene)
    {
        Current = atlas.rooms.Find(r => r.name == scene.name);
        if (Current == null)
        {
            Current = new Room(scene.name, new Vector2(0, atlas.rooms.Count * 100), default, scene.name);
            atlas.rooms.Add(Current);
        }
        solids.Clear();
        blocks.Clear();
        visibility = null;
        doors.Clear();
        stations.Clear();
        landmarks.Clear();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!visibility) visibility = root.GetComponentInChildren<MapVisibility>();
            foreach (var c in root.GetComponentsInChildren<Collider2D>())
                if (c.enabled && (!c.attachedRigidbody || c.attachedRigidbody.bodyType == RigidbodyType2D.Static)
                    && ((!c.isTrigger && (c.gameObject.layer == LayerMask.NameToLayer("Ground") || c.transform.root.name == "Platforms"))
                        || c.GetComponent<MapBarrier>()))
                {
                    solids.Add(c);
                    blocks[c] = c.bounds;
                }
            foreach (var door in root.GetComponentsInChildren<SceneTransitionTrigger>())
                doors.Add(door.transform.position);
            foreach (var point in root.GetComponentsInChildren<MapPoint>())
                (point.station ? stations : landmarks).Add(point.transform.position);
        }
        RebuildTerrain();
        nextScan = 0;
    }

    void RebuildTerrain()
    {
        Current.terrain.Clear();
        foreach (var cell in Current.explored) DrawCell(cell);
    }

    void Scan(Camera cam)
    {
        if (!cam || !cam.orthographic) return;
        bool changed = false;
        for (int i = solids.Count - 1; i >= 0; i--)
        {
            var c = solids[i];
            if (!c || !c.isActiveAndEnabled)
            {
                blocks.Remove(c);
                solids.RemoveAt(i);
                changed = true;
            }
            else if (blocks[c] != c.bounds)
            {
                blocks[c] = c.bounds;
                changed = true;
            }
        }
        if (changed) RebuildTerrain();
        Vector2 center = cam.transform.position;
        var half = new Vector2(cam.aspect,1) * cam.orthographicSize;
        var min = Vector2Int.CeilToInt((center - half) / Cell);
        var max = Vector2Int.FloorToInt((center + half) / Cell);
        for (int y = min.y; y < max.y; y++)
        for (int x = min.x; x < max.x; x++)
        {
            var cell = new Vector2Int(x,y);
            if (Current.seen.Contains(cell)) continue;
            Vector2 target = (Vector2)cell * Cell + Vector2.one * (Cell / 2f);
            if (!Visible(target,true) || !Current.seen.Add(cell)) continue;
            Current.explored.Add(cell);
            DrawCell(cell);
        }
        Discover(doors,Current.exits,center,half);
        Discover(stations,Current.stations,center,half);
        Discover(landmarks,Current.landmarks,center,half);
    }

    bool Visible(Vector2 target, bool surface = false)
    {
        if (visibility && Vector2.Distance(Position,target) > visibility.SightRange) return false;
        var filter = new ContactFilter2D { useTriggers = true };
        int count = Physics2D.Linecast(Position,target,filter,hits);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (!blocks.ContainsKey(hit.collider)) continue;
            // Include the first solid surface, never a marker behind it.
            return surface && !hit.collider.isTrigger && hit.collider.OverlapPoint(target)
                && Vector2.Distance(hit.point,target) <= Cell / 2f;
        }
        return count < hits.Length;
    }

    void Discover(List<Vector2> points, List<Vector2> known, Vector2 center, Vector2 half)
    {
        foreach (var p in points)
            if (!known.Contains(p) && Mathf.Abs(p.x-center.x) <= half.x &&
                Mathf.Abs(p.y-center.y) <= half.y && Visible(p)) known.Add(p);
    }

    // Store horizontal runs, not individual pixels, so long floors stay inexpensive to draw.
    void DrawCell(Vector2Int cell)
    {
        var area = new Rect((Vector2)cell * Cell, Vector2.one * Cell);
        foreach (var c in solids)
        {
            if (!c || c.isTrigger) continue;
            var bounds = blocks[c];
            if (!area.Overlaps(Rect.MinMaxRect(bounds.min.x,bounds.min.y,bounds.max.x,bounds.max.y))) continue;
            for (float y = area.y; y < area.yMax; y += Step)
            {
                float start = area.x;
                for (float x = area.x; x <= area.xMax; x += Step)
                {
                    if (x < area.xMax && c.OverlapPoint(new Vector2(x+Step/2,y+Step/2))) continue;
                    if (x > start) Current.terrain.Add(new Rect(start,y,x-start,Step));
                    start = x + Step;
                }
            }
        }
    }

    public bool SaveStation(SpawnPoint spawn)
    {
        if (Current == null || paused || !health || spawn.gameObject.scene.name != Current.name) return false;
        if (!Downloaded(Current)) atlas.downloads.Add(Current.zone);
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(atlas));
        GameSceneManager.Instance.SetCheckpoint(spawn.Id);
        GameSceneManager.Instance.Save();
        health.Heal(health.maxHealth);
        return true;
    }
}
