using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [SerializeField] EnergySystem energySystem;
    [SerializeField] TextMeshProUGUI energyText;
    [SerializeField] Image energyBar;

    public TextMeshProUGUI EnergyText { get { return energyText; } }
    public Image EnergyBar { get { return energyBar; } }

    void Update()
    {
        if (energySystem == null) return;

        if (energyText != null)
        {
            energyText.text = energySystem.GetCurrentEnergyInt().ToString();
        }

        if (energyBar != null)
        {
            energyBar.fillAmount = energySystem.currentEnergy / energySystem.maxEnergy;
        }
    }
}
