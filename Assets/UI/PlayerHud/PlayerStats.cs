using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어의 이름, 착용 무기, 스탯. 값이 바뀌면 Changed를 알려 화면의 스탯 바가 따라 바뀐다.
/// 적을 물리쳤을 때는 AddStat("Sweetness", 5f)처럼 부른다.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    [Serializable]
    public class Stat
    {
        public string name;
        [Min(0f)] public float value;
        [Min(1f)] public float max = 100f;
    }

    public const string Freshness = "Freshness", Sweetness = "Sweetness";

    [SerializeField] string playerName = "San Marzano Tomatolio";

    [Tooltip("착용 무기 그림. 비워 두면 슬롯이 빈다")]
    [SerializeField] Sprite weapon;

    [SerializeField] List<Stat> stats = new List<Stat>
    {
        new Stat { name = "Freshness", value = 100f },
        new Stat { name = "Sweetness", value = 20f },
    };

    public event Action Changed;

    public string PlayerName => playerName;
    public Sprite Weapon => weapon;
    public IReadOnlyList<Stat> Stats => stats;

    /// <summary>스탯의 지금 값. 없는 스탯이면 0이다.</summary>
    public float Get(string statName) => stats.Find(s => s.name == statName)?.value ?? 0f;

    /// <summary>무기를 바꾼다. null이면 맨손이다.</summary>
    public void EquipWeapon(Sprite icon)
    {
        weapon = icon;
        Changed?.Invoke();
    }

    /// <summary>스탯을 올리거나(양수) 내린다(음수). 0과 최댓값 사이를 벗어나지 않는다.</summary>
    public void AddStat(string statName, float amount)
    {
        Stat stat = stats.Find(s => s.name == statName);
        if (stat == null)
        {
            Debug.LogWarning($"PlayerStats: '{statName}' 스탯이 없습니다.", this);
            return;
        }
        stat.value = Mathf.Clamp(stat.value + amount, 0f, stat.max);
        Changed?.Invoke();
    }

    /// <summary>스탯의 최댓값과 지금 값을 함께 올린다. 레벨과 특성이 쓴다.</summary>
    public void Raise(string statName, float amount)
    {
        Stat stat = stats.Find(s => s.name == statName);
        if (stat == null) return;
        stat.max = Mathf.Max(1f, stat.max + amount);
        AddStat(statName, amount);
    }

    // 플레이 중에 Inspector에서 고친 값도 화면에 바로 보이게 한다
    void OnValidate()
    {
        if (Application.isPlaying) Changed?.Invoke();
    }
}
