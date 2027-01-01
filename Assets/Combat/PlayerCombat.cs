using System;
using UnityEngine;

/// <summary>
/// 플레이어의 총알이 적에게 주는 피해와, 적을 물리친 보상. 피해는 당도가 높을수록 커진다.
/// </summary>
[RequireComponent(typeof(PlayerWeapon), typeof(PlayerStats))]
public class PlayerCombat : MonoBehaviour
{
    [Tooltip("당도가 0일 때 한 발의 피해")]
    [SerializeField, Min(0f)] float baseDamage = 20f;

    [Tooltip("당도 1마다 더해지는 피해")]
    [SerializeField, Min(0f)] float damagePerSweetness = 0.5f;

    PlayerWeapon hands;
    PlayerStats stats;
    PlayerHealth life;
    Revolver weapon;

    /// <summary>스탯이 올랐을 때: 스탯 이름과 실제로 오른 양.</summary>
    public event Action<string, float> Gained;

    /// <summary>지금 한 발의 피해.</summary>
    public float ShotDamage => baseDamage + damagePerSweetness * stats.Get(PlayerStats.Sweetness);

    void Awake()
    {
        hands = GetComponent<PlayerWeapon>();
        stats = GetComponent<PlayerStats>();
        life = GetComponent<PlayerHealth>();
    }

    void OnEnable() => Enemy.Died += OnEnemyDied;

    void OnDisable()
    {
        Enemy.Died -= OnEnemyDied;
        Hold(null);
    }

    // 무기를 바꿔 들면 새 무기의 총알을 듣는다
    void Update()
    {
        if (hands.Weapon != weapon) Hold(hands.Weapon);
    }

    void Hold(Revolver next)
    {
        if (weapon != null) weapon.Hit -= OnHit;
        weapon = next;
        if (weapon != null) weapon.Hit += OnHit;
    }

    void OnHit(RaycastHit hit)
    {
        Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
        if (enemy != null) enemy.TakeHit(ShotDamage * enemy.Weakness);
        Shootable thing = hit.collider.GetComponentInParent<Shootable>();
        if (thing != null) thing.Strike(ShotDamage, hit);
    }

    void OnEnemyDied(Enemy enemy)
    {
        if (life != null && life.IsDead) return;
        Gain(PlayerStats.Sweetness, enemy.SweetnessReward);
        Gain(PlayerStats.Freshness, enemy.FreshnessReward);
    }

    void Gain(string stat, float amount)
    {
        float before = stats.Get(stat);
        stats.AddStat(stat, amount);
        float gained = stats.Get(stat) - before;
        if (gained > 0f) Gained?.Invoke(stat, gained);
    }
}
