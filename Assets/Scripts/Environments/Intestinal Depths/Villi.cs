using UnityEngine;

public class Villi : MonoBehaviour
{
    float damageRate = 5f; // damage per second
    float damageTimer = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        // check if player is in range of villi, if so, apply damage to player and slow their movements
        if (damageTimer <= 0)
        {
            Collider2D[] colliders = Physics2D.OverlapCircleAll(transform.position, 1f);
            foreach (Collider2D collider in colliders)
            {
                if (collider.CompareTag("Player"))
                {
                    PlayerController player = collider.GetComponent<PlayerController>();
                    HealthSystem playerHealth = collider.GetComponent<HealthSystem>();
                    if (player != null)
                    {
                        playerHealth.TakeDamage(1);
                        //player.ApplySlow(0.5f, 1f); // slow player by 50% for 1 second
                        damageTimer = 1f / damageRate; // reset damage timer
                    }
                }
            }
        }
        if (damageTimer > 0)
            damageTimer -= Time.fixedDeltaTime;
    }
}
