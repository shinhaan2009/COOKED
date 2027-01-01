using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 화면 왼쪽 위의 스탯 바. PlayerStats의 이름, 무기, 스탯을 그린다.
/// PlayerStats에 스탯을 추가하면 마지막 줄을 복제해 아래에 붙인다.
/// </summary>
public class PlayerHud : MonoBehaviour
{
    [Serializable]
    public class StatStyle
    {
        public string statName;
        public Color color = Color.white;
    }

    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] PlayerStats player;

    [SerializeField] UnityEngine.UI.Text nameText;
    [SerializeField] UnityEngine.UI.Image weaponImage;
    [SerializeField] List<PlayerHudRow> rows = new List<PlayerHudRow>();

    [Tooltip("줄 사이의 간격")]
    [SerializeField] float rowSpacing = 30f;

    [Tooltip("스탯 이름별 바 색")]
    [SerializeField] List<StatStyle> styles = new List<StatStyle>();

    void Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerStats>();
        if (player == null)
        {
            Debug.LogWarning("PlayerHud: 씬에 PlayerStats가 없습니다. 플레이어에 붙여 주세요.", this);
            return;
        }
        player.Changed += Refresh;
        Draw(true);
    }

    void OnDestroy()
    {
        if (player != null) player.Changed -= Refresh;
    }

    void Refresh() => Draw(false);

    void Draw(bool instant)
    {
        nameText.text = Language.Of(player.PlayerName);
        weaponImage.sprite = player.Weapon;
        weaponImage.enabled = player.Weapon != null;

        while (rows.Count < player.Stats.Count) AddRow();

        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < player.Stats.Count;
            rows[i].gameObject.SetActive(used);
            if (!used) continue;

            PlayerStats.Stat stat = player.Stats[i];
            StatStyle style = styles.Find(s => s.statName == stat.name);
            rows[i].Show(stat, style?.color ?? Color.white, instant);
        }
    }

    /// <summary>이름과 스탯이 놓인 판.</summary>
    public Transform Panel => nameText.transform.parent;

    /// <summary>스탯 아래 below번째 자리에, PlayerStats와 상관없는 줄을 하나 만든다. 값은 돌려받은 줄의 Show로 정한다.</summary>
    public PlayerHudRow AddLine(int below)
    {
        PlayerHudRow last = rows[rows.Count - 1];
        PlayerHudRow row = Instantiate(last, last.transform.parent);
        ((RectTransform)row.transform).anchoredPosition += Vector2.down * (rowSpacing * below);
        return row;
    }

    void AddRow()
    {
        PlayerHudRow last = rows[rows.Count - 1];
        PlayerHudRow row = Instantiate(last, last.transform.parent);
        ((RectTransform)row.transform).anchoredPosition += Vector2.down * rowSpacing;
        rows.Add(row);
    }
}
