using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Lab 5: Enemy takes projectile damage, spawns a one-shot particle effect,
/// plays an optional sound, and is destroyed at 0 HP.
/// Attach to BT_Guard (the object with BehaviorGraphAgent and NavMeshAgent).
/// </summary>
public class Lab5EnemyHealth : MonoBehaviour
{
    [Header("Enemy Health")]
    [SerializeField, Min(1)] private int maxHealth = 3;

    [Header("Enemy Death Effects")]
    [SerializeField] private ParticleSystem deathParticlePrefab;
    [SerializeField] private Vector3 deathEffectOffset = Vector3.up;
    [SerializeField, Min(0.1f)] private float effectCleanupSeconds = 5f;
    [SerializeField] private AudioClip deathSound;

    private int currentHealth;
    private bool isDead;

    public int CurrentHealth => currentHealth;
    public bool IsDead => isDead;

    private void Awake()
    {
        currentHealth = Mathf.Max(1, maxHealth);
    }

    public void TakeDamage(int amount)
    {
        if (isDead || amount <= 0)
            return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        Debug.Log($"{name}: {currentHealth}/{maxHealth} HP remaining", this);

        if (currentHealth == 0)
            Die();
    }

    private void Die()
    {
        if (isDead)
            return;
        isDead = true;

        // The effect must NOT remain parented to this enemy: we destroy the enemy.
        Vector3 effectPosition = transform.position + deathEffectOffset;
        if (deathParticlePrefab != null)
        {
            ParticleSystem effect = Instantiate(
                deathParticlePrefab, effectPosition, Quaternion.identity);

            // Death effects should play once, not continuously.
            foreach (ParticleSystem ps in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.loop = false;
            }
            effect.Play(true);
            Destroy(effect.gameObject, effectCleanupSeconds);
        }

        if (deathSound != null)
            AudioSource.PlayClipAtPoint(deathSound, effectPosition);

        Debug.Log($"Enemy destroyed: {name}", this);
        Destroy(gameObject);
    }
}
