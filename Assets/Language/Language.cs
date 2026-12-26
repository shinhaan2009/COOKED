using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임의 언어 (영어, 한국어). 고른 언어는 컴퓨터에 저장되어 다음에 켤 때도 이어진다.
/// 화면에 쓰는 글은 코드와 씬에 영어로 적고 Language.Of("영어")로 꺼낸다. 한국어는 Resources/Korean.txt에서 고친다.
/// 대사는 대사 파일마다 "=== Korean" 아래에 한국어를 적는다 (DialogueLine).
/// </summary>
public static class Language
{
    const string SaveKey = "Language", Table = "Korean";

    static bool? korean;
    static Dictionary<string, string> toKorean, toEnglish;

    /// <summary>언어가 바뀌었을 때.</summary>
    public static event Action Changed;

    public static bool Korean
    {
        get => korean ??= PlayerPrefs.GetString(SaveKey, "en") == "ko";
        set
        {
            if (Korean == value) return;
            korean = value;
            PlayerPrefs.SetString(SaveKey, value ? "ko" : "en");
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    /// <summary>영어 문구를 지금 언어로 바꾼다. Korean.txt에 없으면 영어 그대로다.</summary>
    public static string Of(string english) => Korean ? Find(ref toKorean, english) : english;

    /// <summary>한국어로 적은 이름을 영어로 되돌린다. 인물을 찾는 코드는 언어와 상관없이 영어 이름을 쓴다.</summary>
    public static string ToEnglish(string words) => Find(ref toEnglish, words);

    static string Find(ref Dictionary<string, string> table, string words)
    {
        if (string.IsNullOrEmpty(words)) return words;
        if (table == null) Load();
        return table.TryGetValue(words, out string found) ? found : words;
    }

    static void Load()
    {
        toKorean = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        toEnglish = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var file = Resources.Load<TextAsset>(Table);
        if (file == null)
        {
            Debug.LogWarning($"Language: Resources/{Table}.txt가 없습니다.");
            return;
        }
        foreach (string line in file.text.Split('\n'))
        {
            string row = line.Trim('\uFEFF', ' ', '\t', '\r');
            int middle = row.IndexOf('=');
            if (row.StartsWith("#") || middle < 1) continue;
            string english = row.Substring(0, middle).Trim(), words = row.Substring(middle + 1).Trim();
            if (words == "") continue;
            toKorean[english] = words;
            toEnglish.TryAdd(words, english);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        Changed = null;
        korean = null;
        toKorean = toEnglish = null;
    }
}
