using UnityEngine;

public class EnergySystem : MonoBehaviour
{
    [Header("Енергія (Нектар)")]
    public float currentEnergy = 5f;
    public float maxEnergy = 10f;
    public float regenRate = 0.5f;

    public float WastedEnergy { get; private set; }

    GameManager game;

    void Start()
    {
        game = FindAnyObjectByType<GameManager>();
    }

    void Update()
    {
        float speed = game != null ? game.EnergyMultiplier : 1f;
        float total = currentEnergy + regenRate * speed * Time.deltaTime;
        if (total > maxEnergy)
        {
            WastedEnergy += total - maxEnergy;
            total = maxEnergy;
        }
        currentEnergy = total;
    }

    public bool TrySpendEnergy(int amount)
    {
        if (Mathf.FloorToInt(currentEnergy) >= amount)
        {
            currentEnergy -= amount;
            return true;
        }
        return false;
    }

    public int GetCurrentEnergyInt()
    {
        return Mathf.FloorToInt(currentEnergy);
    }
}
