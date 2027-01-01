using UnityEngine;

public class GasBubble : MonoBehaviour
{
    private float lifetime = 10;
    [SerializeField] private AudioClip popClip;
    [SerializeField, Range(0,1)] private float popVolume = 0.12f;
    private bool popped;
    private Rigidbody2D rb;
    private bool objAbove = false;

    [SerializeField] private float rayDistance = .01f;
    private Collider2D[] playerColliders;
    private Collider2D feetCollider;
    private Collider2D col;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        col = GetComponent<Collider2D>();
        rb = GetComponent<Rigidbody2D>();
        playerColliders = GameObject.FindGameObjectWithTag("Player").GetComponents<Collider2D>();
        foreach (Collider2D col in playerColliders)
        {
            if (col.isTrigger)
            {
                feetCollider = col;
                break;
            }
        }
    }

    public bool HasPlayerOnTop()
    {
        Bounds b = col.bounds;
        Vector2 origin = new Vector2(b.center.x, b.max.y);
        Vector2 size = new Vector2(b.size.x * 0.9f, 0.05f);

        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(origin, size, 0f, Vector2.up, 0.25f))
        {
            if (hit.collider == feetCollider)
                return true;
        }
        return false;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.enabled)
            objAbove = true;

        if (collision.gameObject.CompareTag("Bullet"))
        {
            Destroy(collision.gameObject);
            Pop();
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        objAbove = false;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (HasPlayerOnTop())
            rb.linearVelocityY = -1;
        else
            rb.linearVelocityY = 2;

        // TODO: when player lands on bubble, wobble slightly (descend, ascend, descend)
        // if player is standing on it, descend slowly
        
        lifetime -= Time.deltaTime;
        if (lifetime <= 0)
            Pop();
    }

    private void Pop()
    {
        if (popped) return;
        popped = true;
        if (popClip)
        {
            var emitter = new GameObject("Bubble Pop");
            emitter.transform.position = transform.position;
            var source = emitter.AddComponent<AudioSource>();
            source.PlayOneShot(popClip, popVolume);
            Destroy(emitter, popClip.length + 0.1f);
        }
        Destroy(gameObject);
    }
}
