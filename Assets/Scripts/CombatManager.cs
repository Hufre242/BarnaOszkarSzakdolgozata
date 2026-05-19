using UnityEngine;
using System.Collections;

public class CombatManager : MonoBehaviour
{
    public static CombatManager Instance { get; private set; }

    [Header("Combat Settings")]
    [SerializeField] private float combatDelay = 0.5f;
    [SerializeField] private bool enableRandomness = true;
    [SerializeField] private float criticalHitChance = 0.1f;
    [SerializeField] private float criticalHitMultiplier = 1.5f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void InitiateCombat(Unit attacker, Unit defender)
    {
        if (attacker == null || defender == null)
        {
            Debug.LogError("Cannot initiate combat: attacker or defender is null");
            return;
        }

        if (attacker.ownerId == defender.ownerId)
        {
            Debug.Log("Cannot attack friendly units");
            return;
        }

        if (!attacker.CanAttack())
        {
            Debug.Log("Attacker cannot attack this turn");
            return;
        }

        if (!defender.IsAlive())
        {
            Debug.Log("Defender is already dead");
            return;
        }

        Debug.Log($"Combat initiated: {attacker.unitType} (Owner {attacker.ownerId}) vs {defender.unitType} (Owner {defender.ownerId})");
        StartCoroutine(ResolveCombat(attacker, defender));
    }

    private IEnumerator ResolveCombat(Unit attacker, Unit defender)
    {
        // Combat delay for visual feedback (only for player units)
        if (attacker.ownerId == 1 || defender.ownerId == 1)
        {
            yield return new WaitForSeconds(combatDelay);
        }
        else
        {
            // For AI vs AI combat, resolve instantly
            yield return null;
        }

        // Calculate damage
        int damage = CalculateDamage(attacker, defender);
        
        // Apply damage
        defender.TakeDamage(damage);
        
        // Mark attacker as having attacked this turn
        attacker.hasAttackedThisTurn = true;
        
        // Check if defender can counter-attack
        if (defender.IsAlive() && defender.CanAttack())
        {
            if (attacker.ownerId == 1 || defender.ownerId == 1)
            {
                yield return new WaitForSeconds(combatDelay);
            }
            else
            {
                yield return null;
            }
            
            int counterDamage = CalculateDamage(defender, attacker);
            attacker.TakeDamage(counterDamage);
            defender.hasAttackedThisTurn = true;
        }

        Debug.Log($"Combat resolved. {attacker.unitType} (Owner {attacker.ownerId}) health: {attacker.currentHealth}/{attacker.maxHealth}, {defender.unitType} (Owner {defender.ownerId}) health: {defender.currentHealth}/{defender.maxHealth}");
    }

    private int CalculateDamage(Unit attacker, Unit defender)
    {
        int baseDamage = attacker.GetAttackPower();
        int defense = defender.GetDefensePower();
        
        // Basic damage calculation: attack - defense, minimum 1 damage
        int damage = Mathf.Max(1, baseDamage - defense);
        
        // Add randomness if enabled
        if (enableRandomness)
        {
            float randomFactor = Random.Range(0.8f, 1.2f);
            damage = Mathf.RoundToInt(damage * randomFactor);
        }
        
        // Critical hit chance
        if (enableRandomness && Random.Range(0f, 1f) < criticalHitChance)
        {
            damage = Mathf.RoundToInt(damage * criticalHitMultiplier);
            Debug.Log($"Critical hit! Damage increased to {damage}");
        }
        
        return Mathf.Max(1, damage); // Ensure minimum 1 damage
    }

    public bool CanUnitsFight(Unit unit1, Unit unit2)
    {
        if (unit1 == null || unit2 == null) return false;
        if (unit1.ownerId == unit2.ownerId) return false; // Same owner
        if (!unit1.IsAlive() || !unit2.IsAlive()) return false; // Dead units
        if (!unit1.CanAttack() && !unit2.CanAttack()) return false; // Neither can attack
        
        return true;
    }

    public void AutoResolveCombat(Unit unit1, Unit unit2)
    {
        if (!CanUnitsFight(unit1, unit2)) return;
        
        // Determine who attacks first (higher attack power goes first, or random if equal)
        Unit firstAttacker;
        Unit firstDefender;
        
        if (unit1.GetAttackPower() > unit2.GetAttackPower())
        {
            firstAttacker = unit1;
            firstDefender = unit2;
        }
        else if (unit2.GetAttackPower() > unit1.GetAttackPower())
        {
            firstAttacker = unit2;
            firstDefender = unit1;
        }
        else
        {
            // Equal attack power - random choice
            firstAttacker = Random.value < 0.5f ? unit1 : unit2;
            firstDefender = firstAttacker == unit1 ? unit2 : unit1;
        }
        
        InitiateCombat(firstAttacker, firstDefender);
    }

    /// <summary>
    /// Synchronous combat resolution for AI (no coroutine delay)
    /// </summary>
    public void ResolveCombatSync(Unit attacker, Unit defender)
    {
        if (attacker == null || defender == null) return;
        if (attacker.ownerId == defender.ownerId) return;
        if (!attacker.CanAttack() || !defender.IsAlive()) return;

        // Calculate and apply damage
        int damage = CalculateDamage(attacker, defender);
        defender.TakeDamage(damage);
        attacker.hasAttackedThisTurn = true;

        // Counter-attack if defender survives
        if (defender.IsAlive() && defender.CanAttack())
        {
            int counterDamage = CalculateDamage(defender, attacker);
            attacker.TakeDamage(counterDamage);
            defender.hasAttackedThisTurn = true;
        }

        Debug.Log($"Combat resolved (sync). {attacker.unitType} (Owner {attacker.ownerId}) health: {attacker.currentHealth}/{attacker.maxHealth}, {defender.unitType} (Owner {defender.ownerId}) health: {defender.currentHealth}/{defender.maxHealth}");
    }
} 