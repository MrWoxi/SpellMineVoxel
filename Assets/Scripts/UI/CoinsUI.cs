using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

public class CoinsUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI sumCoinsText;
    
    void Start()
    {
        UpdateCoinsUI(0);
    }

    public void UpdateCoinsUI(int SumCoins)
    {
        sumCoinsText.text = SumCoins.ToString();
    }
}
