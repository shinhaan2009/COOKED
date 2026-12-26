using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// 대사 한 줄. 대사 파일(Assets/Dialogue/Lines/*.txt)의 한 줄이 하나가 된다.
/// 형식: "Tomatolio (sad): words". 표정은 빼도 되고, 이름까지 빼면 해설이 된다.
/// "#"로 시작하는 줄은 메모, "---"는 다음번에 말을 걸었을 때의 대사로 나눈다.
/// "=== Korean" 아래에는 한국어 대사를 같은 형식으로 적는다. 비어 있으면 한국어로 할 때도 영어 대사가 나온다.
/// </summary>
public class DialogueLine
{
    /// <summary>말하는 인물. 어느 언어로 적었든 영어 이름이다.</summary>
    public readonly string Speaker;
    public readonly string Words;
    /// <summary>적어 둔 표정. 없으면 null이다.</summary>
    public readonly TomatoFace.Expression? Mood;
    /// <summary>글자가 다 나올 때까지의 시간 (초).</summary>
    public float Seconds => Words.Length / LettersPerSecond;

    // 한글은 한 글자가 한 음절이라 천천히 나와야 읽는 속도가 비슷하다
    public static float LettersPerSecond => Language.Korean ? 22f : 42f;

    static readonly Regex Form = new Regex(@"^(?<name>[^:：()]{1,40}?)\s*(\((?<mood>\w+)\)\s*)?[:：]\s*(?<words>.+)$");

    public DialogueLine(string speaker, string words, TomatoFace.Expression? mood = null)
    {
        Speaker = Language.ToEnglish(speaker ?? "");
        Words = words ?? "";
        Mood = mood;
    }

    /// <summary>주인공의 대사인가. 대사 파일에는 이름의 일부(Tomatolio)만 적어도 된다.</summary>
    public bool SaidBy(PlayerStats player) =>
        player != null && Speaker != "" && player.PlayerName.IndexOf(Speaker, System.StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>대사 파일에서 지금 언어의 대사를 "---"로 나뉜 부분들로 읽는다. 빈 부분은 뺀다.</summary>
    public static List<List<DialogueLine>> Read(TextAsset file)
    {
        string[] rows = file.text.Split('\n');
        int korean = System.Array.FindIndex(rows, row => row.StartsWith("==="));
        if (korean < 0) return ReadRows(rows, 0, rows.Length, file);
        if (Language.Korean)
        {
            List<List<DialogueLine>> parts = ReadRows(rows, korean + 1, rows.Length, file);
            if (parts.Count > 0) return parts;
        }
        return ReadRows(rows, 0, korean, file);
    }

    static List<List<DialogueLine>> ReadRows(string[] rows, int start, int end, TextAsset file)
    {
        var parts = new List<List<DialogueLine>> { new List<DialogueLine>() };
        for (int i = start; i < end; i++)
        {
            string row = rows[i].Trim('\uFEFF', ' ', '\t', '\r');
            if (row == "" || row.StartsWith("#")) continue;
            if (row.StartsWith("---"))
            {
                parts.Add(new List<DialogueLine>());
                continue;
            }
            parts[parts.Count - 1].Add(ReadRow(row, $"{file.name}.txt {i + 1}번째 줄", file));
        }
        parts.RemoveAll(part => part.Count == 0);
        return parts;
    }

    static DialogueLine ReadRow(string row, string where, Object file)
    {
        Match match = Form.Match(row);
        if (!match.Success) return new DialogueLine("", row);
        TomatoFace.Expression? mood = null;
        if (match.Groups["mood"].Success)
        {
            string written = match.Groups["mood"].Value, known = string.Join(", ", System.Enum.GetNames(typeof(TomatoFace.Expression)));
            if (System.Enum.TryParse(written, true, out TomatoFace.Expression found)) mood = found;
            else Debug.LogWarning($"{where}: 모르는 표정 ({written}). 쓸 수 있는 표정: {known}", file);
        }
        return new DialogueLine(match.Groups["name"].Value.Trim(), match.Groups["words"].Value, mood);
    }
}
