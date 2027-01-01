using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 성장(Growth)을 플레이어의 몸에 적용한다: 최대 신선도, 당도, 쏘는 빠르기, 달리는 빠르기.
/// 플레이어가 있는 씬이면 저절로 붙으므로 프리팹이나 씬에 놓지 않아도 된다. 화면 표시는 GrowthScreen이 맡는다.
/// </summary>
[RequireComponent(typeof(PlayerStats), typeof(PlayerWeapon), typeof(TomatoMovement))]
public class PlayerGrowth : MonoBehaviour
{
    // 레벨마다, 그리고 특성 하나마다 오르는 양
    const float SkinPerLevel = 5f, SkinPerPerk = 25f, SugarPerLevel = 2f, SugarPerPerk = 12f;
    const float HandsPerPerk = 0.18f, RootsPerPerk = 0.08f;
    const int CookXp = 30, CookMoney = 10;

    PlayerStats stats;
    PlayerWeapon hands;
    TomatoMovement movement;
    float skin, sugar;                                       // 지금까지 더한 양

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
    }

    // 에디터에서 Play한 첫 씬은 sceneLoaded가 오지 않을 수 있다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachFirst() => Attach(SceneManager.GetActiveScene(), LoadSceneMode.Single);

    // 새 씬의 Awake보다 뒤, Start보다 앞이라 스탯 바는 처음부터 오른 값을 그린다
    static void Attach(Scene scene, LoadSceneMode mode)
    {
        var player = FindAnyObjectByType<PlayerStats>();
        if (player != null && !player.TryGetComponent(out PlayerGrowth _)) player.gameObject.AddComponent<PlayerGrowth>();
    }

    void Awake()
    {
        stats = GetComponent<PlayerStats>();
        hands = GetComponent<PlayerWeapon>();
        movement = GetComponent<TomatoMovement>();
        Apply();
        new GameObject("Growth screen").AddComponent<GrowthScreen>();
    }

    void OnEnable()
    {
        Growth.Changed += Apply;
        Enemy.Died += OnEnemyDied;
    }

    void OnDisable()
    {
        Growth.Changed -= Apply;
        Enemy.Died -= OnEnemyDied;
    }

    void Apply()
    {
        Raise(PlayerStats.Freshness, SkinPerLevel * (Growth.Level - 1) + SkinPerPerk * Growth.Count(Growth.Perk.Skin), ref skin);
        Raise(PlayerStats.Sweetness, SugarPerLevel * (Growth.Level - 1) + SugarPerPerk * Growth.Count(Growth.Perk.Sugar), ref sugar);
        hands.Haste = 1f + HandsPerPerk * Growth.Count(Growth.Perk.Hands);
        movement.Pace = 1f + RootsPerPerk * Growth.Count(Growth.Perk.Roots);
    }

    void Raise(string stat, float total, ref float added)
    {
        stats.Raise(stat, total - added);
        added = total;
    }

    void OnEnemyDied(Enemy enemy) => Growth.Earn(CookXp, CookMoney);
}
