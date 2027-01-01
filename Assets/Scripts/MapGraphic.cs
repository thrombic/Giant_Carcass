using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class MapGraphic : MaskableGraphic, IDragHandler, IScrollHandler
{
    [System.NonSerialized] public ExplorationMap map;
    [System.NonSerialized] public bool small;
    Vector2 center;
    float zoom = 6;
    Rect clip;
    VertexHelper mesh;
    static readonly Color32 cyan = new(102,226,240,255);
    static readonly Color32 amber = new(255,211,76,255);
    static readonly Color32 pink = new(255,108,204,255);

    public void Center()
    {
        center = map.Position + map.Current.offset;
        zoom = 6;
        SetVerticesDirty();
    }

    public void OnDrag(PointerEventData e)
    {
        center -= e.delta / (canvas.scaleFactor * zoom);
        SetVerticesDirty();
    }

    public void OnScroll(PointerEventData e)
    {
        zoom = Mathf.Clamp(zoom * Mathf.Pow(1.2f, Mathf.Sign(e.scrollDelta.y)), 2, 24);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!map || map.Current == null) return;
        mesh = vh;
        clip = rectTransform.rect;
        if (small)
        {
            center = map.Position + map.Current.offset;
            zoom = clip.width / 80;
        }
        Box(clip, new Color32(5,10,26,small ? (byte)216 : (byte)255));
        foreach (var room in map.Rooms)
        {
            if (small && room != map.Current) continue;
            Vector2 origin = clip.center + (room.offset - center) * zoom;
            float side = ExplorationMap.Cell * zoom;
            foreach (var cell in room.explored)
                Box(new Rect(origin + (Vector2)cell * side,Vector2.one * side), new Color32(22,55,80,255));
            if (map.Downloaded(room) && room.outline.width > 0)
                Survey(room,origin);
            foreach (var run in room.terrain)
                Box(new Rect(origin + run.position * zoom,run.size * zoom),cyan);
            foreach (var p in room.exits)
                Frame(new Rect(origin + p*zoom - Vector2.one*6,Vector2.one*12), Color.white);
            foreach (var p in room.landmarks)
                Box(new Rect(origin + p*zoom - Vector2.one*5,Vector2.one*10),pink);
            foreach (var p in room.stations)
            {
                Vector2 q = origin + p*zoom;
                Box(new Rect(q.x-9,q.y-2,18,4),pink);
                Box(new Rect(q.x-2,q.y-9,4,18),pink);
            }
            if (map.DeathRoom == room.name)
            {
                Vector2 q = origin + map.DeathPosition*zoom;
                for (int i=-8;i<=8;i++)
                {
                    Box(new Rect(q.x+i-2,q.y+i-2,4,4),Color.red);
                    Box(new Rect(q.x+i-2,q.y-i-2,4,4),Color.red);
                }
            }
        }
        Vector2 player = clip.center + (map.Position + map.Current.offset - center)*zoom;
        for (int i=-4;i<=4;i++)
        {
            float w = (5-Mathf.Abs(i))*2;
            Box(new Rect(player.x-w,player.y+i*2-1,2*w,2),amber);
        }
        Frame(clip,new Color32(80,162,188,255));
        mesh = null;
    }

    // Public schematics only. Do not derive station data from undiscovered scene objects.
    void Survey(ExplorationMap.Room room, Vector2 origin)
    {
        Color ink = new Color32(91,137,182,255);
        Frame(new Rect(origin + room.outline.position * zoom,room.outline.size * zoom),ink);
        void Platform(float x,float y,float w,float h)
        {
            var size = new Vector2(w,h)*zoom;
            Box(new Rect(origin + new Vector2(x,y)*zoom-size/2,size),ink);
        }
        void Slope(float x,float y,float dx,float dy)
        {
            for (int i=0;i<32;i++) Platform(x+dx*i/32,y+dy*i/32,Mathf.Abs(dx)/32+0.1f,1.4f);
        }
        void Door(float x,float y) =>
            Frame(new Rect(origin+new Vector2(x,y)*zoom-Vector2.one*6,Vector2.one*12),Color.white);
        switch (room.name)
        {
            case "GymScene":
                Platform(51.76f,-8.84f,90,1.36f);
                Platform(81.32f,4.48f,24,1.36f);
                Platform(46.57f,-1.06f,18,1.36f);
                Slope(55.65f,-1.1f,13.9f,5.62f);
                Platform(5.32f,-0.8f,27,3);
                Slope(-22.5f,5.2f,14.85f,-6);
                Platform(-30.9f,5.1f,18,3);
                Platform(-41.46f,-11.66f,20,1.36f);
                Platform(-51.2f,-7.8f,1.36f,8);
                Platform(-58,-3.08f,15,1.36f);
                Slope(-83.06f,5.8f,17.9f,-9);
                Platform(-91.27f,5.73f,17,1.36f);
                Platform(-15.44f,-23.02f,66,1.36f);
                Platform(99.48f,20,2,20);
                Door(-101.64f,10.7f); Door(100.5f,-3); Door(18,-16.9f);
                Vector2 station = origin + new Vector2(84,-4.5f)*zoom;
                Box(new Rect(station.x-9,station.y-2,18,4),pink);
                Box(new Rect(station.x-2,station.y-9,4,18),pink);
                break;
            case "Obstacle":
                Platform(-28,-1,20,1); Platform(28,-1,20,1);
                Platform(-17,2.5f,2,8); Platform(17,2.5f,2,8);
                Platform(0,6,36,1);
                Door(-39.34f,3.36f); Door(38.31f,3.07f);
                break;
            case "FlukelordScene":
                Platform(0,22,100,1.36f);
                Platform(-50,0,1.36f,45); Platform(50,0,1.36f,45);
                for (int x=-40;x<=40;x+=20) Platform(x,x%40==0?-23.02f:-24,20,1.36f);
                Door(48,-18);
                break;
        }
    }

    void Frame(Rect r, Color color)
    {
        Box(new Rect(r.x,r.y,r.width,2),color);
        Box(new Rect(r.x,r.yMax-2,r.width,2),color);
        Box(new Rect(r.x,r.y,2,r.height),color);
        Box(new Rect(r.xMax-2,r.y,2,r.height),color);
    }

    void Box(Rect r, Color color)
    {
        if (!clip.Overlaps(r) || mesh.currentVertCount >= 64996) return;
        var min = Vector2.Max(clip.min,r.min);
        var max = Vector2.Min(clip.max,r.max);
        int n = mesh.currentVertCount;
        mesh.AddVert(min,color,Vector2.zero);
        mesh.AddVert(new Vector2(min.x,max.y),color,Vector2.zero);
        mesh.AddVert(max,color,Vector2.zero);
        mesh.AddVert(new Vector2(max.x,min.y),color,Vector2.zero);
        mesh.AddTriangle(n,n+1,n+2);
        mesh.AddTriangle(n,n+2,n+3);
    }
}
