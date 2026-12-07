using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent (typeof(PlayerStats))]
public class PlayerUI : MonoBehaviour
{
    PlayerStats playerStats;
    [SerializeField] private CoinsUI coinsUI;
    [SerializeField] private Image HpBar;

    void Awake()
    {
        playerStats = GetComponent<PlayerStats>();
    }

    private void OnEnable()
    {
        playerStats.CountCoinsUpdate += UpdateCoins;
        playerStats.HpUpdate += UpdateHpBar;

    }

    private void OnDisable()
    {
        playerStats.CountCoinsUpdate -= UpdateCoins;
        playerStats.HpUpdate -= UpdateHpBar;

    }

    private void UpdateCoins(int  SumCoins)
    {
        if (coinsUI == null) return;

        coinsUI.UpdateCoinsUI(SumCoins);
    }
    private void UpdateHpBar(float Hp, float MaxHp)
    {
        if (HpBar == null) return;

        if(MaxHp == 0)
        {
            HpBar.fillAmount = 0;
        }
        else
        {
            HpBar.fillAmount = Hp / MaxHp;
        }
    }
}
