using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 토마톨리오의 성장: 레벨, 경험치, 돈, 고른 특성, 의뢰의 기록. 씬이 바뀌거나 쓰러져도, 게임을 껐다 켜도 남는다.
/// 얻을 때는 Growth.Earn(경험치, 돈), 쓸 때는 Growth.Pay(값)을 부른다. 특성을 몸에 적용하는 것은 PlayerGrowth이다.
/// </summary>
public static class Growth
{
    /// <summary>레벨이 오를 때 하나씩 고르는 것.</summary>
    public enum Perk { Skin, Sugar, Hands, Roots, Price }

    [Serializable]
    class Record
    {
        public string id;
        public int best, stage;
    }

    [Serializable]
    class Save
    {
        public int level = 1, xp, money;
        public int[] perks = new int[Enum.GetValues(typeof(Perk)).Length];
        public List<Record> records = new List<Record>();
        public List<string> found = new List<string>();
    }

    const string SaveKey = "Growth";
    const int FirstLevel = 60, NextLevel = 40;               // 2레벨까지 60, 그 뒤로 40씩 더 든다
    const float PricePerPerk = 0.25f;

    static Save save;

    static Save Now
    {
        get
        {
            if (save != null) return save;
            string text = PlayerPrefs.GetString(SaveKey, "");
            save = text == "" ? new Save() : JsonUtility.FromJson<Save>(text);
            Array.Resize(ref save.perks, Enum.GetValues(typeof(Perk)).Length);      // 특성이 늘어나기 전에 저장한 것
            return save;
        }
    }

    /// <summary>레벨, 경험치, 돈, 특성이 바뀌었을 때.</summary>
    public static event Action Changed;
    /// <summary>얻었을 때: 경험치와 돈.</summary>
    public static event Action<int, int> Earned;

    public static bool Started => PlayerPrefs.HasKey(SaveKey);
    public static int Level => Now.level;
    public static int Xp => Now.xp;
    public static int XpToNext => FirstLevel + NextLevel * (Now.level - 1);
    public static int Money => Now.money;

    /// <summary>레벨이 올랐지만 아직 고르지 않은 특성의 수.</summary>
    public static int Choices
    {
        get
        {
            int chosen = 0;
            foreach (int count in Now.perks) chosen += count;
            return Now.level - 1 - chosen;
        }
    }

    public static int Count(Perk perk) => Now.perks[(int)perk];

    public static void Earn(int xp, int money)
    {
        money = Mathf.RoundToInt(money * (1f + PricePerPerk * Count(Perk.Price)));
        Now.xp += xp;
        Now.money += money;
        while (Now.xp >= XpToNext)
        {
            Now.xp -= XpToNext;
            Now.level++;
        }
        Store();
        Earned?.Invoke(xp, money);
    }

    /// <summary>돈이 모자라면 아무 일도 없고 거짓을 돌려준다.</summary>
    public static bool Pay(int price)
    {
        if (Now.money < price) return false;
        Now.money -= price;
        Store();
        return true;
    }

    public static void Choose(Perk perk)
    {
        if (Choices <= 0) return;
        Now.perks[(int)perk]++;
        Store();
    }

    // ---- 의뢰 ----
    public static int Best(string job) => RecordOf(job).best;

    /// <summary>의뢰의 난이도. 0에서 시작해 금 등급을 받을 때마다 오른다.</summary>
    public static int Stage(string job) => RecordOf(job).stage;

    public static void SetBest(string job, int score)
    {
        RecordOf(job).best = score;
        Store();
    }

    public static void NextStage(string job)
    {
        RecordOf(job).stage++;
        Store();
    }

    static Record RecordOf(string job)
    {
        Record record = Now.records.Find(r => r.id == job);
        if (record == null) Now.records.Add(record = new Record { id = job });
        return record;
    }

    // ---- 찾은 것 ----
    public static bool Found(string thing) => Now.found.Contains(thing);

    public static void Find(string thing)
    {
        if (Found(thing)) return;
        Now.found.Add(thing);
        Store();
    }

    /// <summary>처음부터 다시 시작한다. 되돌릴 수 없다.</summary>
    public static void Forget()
    {
        save = new Save();
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    static void Store()
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Now));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        save = null;
        Changed = null;
        Earned = null;
    }
}
