using UnityEngine;

public class Unit : MonoBehaviour
{
    public enum UnitType { Scout, Warrior, Settler, Builder }

    public UnitType unitType;
    public int ownerId; // 1 = player, 2+ = AI
    public Vector3Int gridPosition;
    public int movementPoints;
    public int maxMovementPoints;
    public int buildProgress;
    public int buildTime;
    public bool hasMovedThisTurn;

    [Header("Combat Properties")]
    public int maxHealth = 10;
    public int currentHealth;
    public int attackPower;
    public int defensePower;
    public bool hasAttackedThisTurn = false;

    [Header("Visuals")]
    public SpriteRenderer spriteRenderer;

    private void Start()
    {
        // Ensure sorting order is set correctly for existing units
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = 5; // Render below fog of war (fog is 10)
        }
    }

    public void Initialize(UnitType type, int owner, Vector3Int pos, Sprite sprite)
    {
        unitType = type;
        ownerId = owner;
        gridPosition = pos;
        hasMovedThisTurn = false;
        hasAttackedThisTurn = false;
        
        switch (type)
        {
            case UnitType.Scout:
                maxMovementPoints = 4;
                buildTime = 5;
                maxHealth = 8;
                attackPower = 3;
                defensePower = 2;
                break;
            case UnitType.Warrior:
                maxMovementPoints = 3;
                buildTime = 7;
                maxHealth = 12;
                attackPower = 6;
                defensePower = 4;
                break;
            case UnitType.Settler:
                maxMovementPoints = 2;
                buildTime = 10;
                maxHealth = 6;
                attackPower = 1;
                defensePower = 1;
                break;
            case UnitType.Builder:
                maxMovementPoints = 3;
                buildTime = 6;
                maxHealth = 8;
                attackPower = 2;
                defensePower = 2;
                break;
        }
        movementPoints = maxMovementPoints;
        currentHealth = maxHealth;
        buildProgress = 0;
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) {
            if (sprite != null) {
                spriteRenderer.sprite = sprite;
                Debug.Log($"[Unit] Assigned sprite {sprite.name} to {type}");
            }
            // Set sorting order to render below fog of war (fog is 10)
            spriteRenderer.sortingOrder = 5;
        } else {
            Debug.LogWarning($"[Unit] Sprite assignment failed: spriteRenderer={{spriteRenderer}}, sprite={{sprite}}, type={{type}}");
        }
    }

    public void StartTurn()
    {
        movementPoints = maxMovementPoints;
        hasMovedThisTurn = false;
        hasAttackedThisTurn = false;
    }

    public void EndTurn()
    {
        hasMovedThisTurn = true;
    }

    public bool CanAttack()
    {
        return !hasAttackedThisTurn && currentHealth > 0;
    }

    public bool IsAlive()
    {
        return currentHealth > 0;
    }

    public void TakeDamage(int damage)
    {
        currentHealth = Mathf.Max(0, currentHealth - damage);
        Debug.Log($"{unitType} (Owner {ownerId}) took {damage} damage. Health: {currentHealth}/{maxHealth}");
        
        if (currentHealth <= 0)
        {
            Die();
        }
    }

    public void Heal(int amount)
    {
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        Debug.Log($"{unitType} (Owner {ownerId}) healed {amount} health. Health: {currentHealth}/{maxHealth}");
    }

    private void Die()
    {
        Debug.Log($"{unitType} (Owner {ownerId}) has died!");
        UnitManager.Instance.RemoveUnit(this);
    }

    public int GetAttackPower()
    {
        return attackPower;
    }

    public int GetDefensePower()
    {
        return defensePower;
    }

    public float GetHealthPercentage()
    {
        return (float)currentHealth / maxHealth;
    }
} 