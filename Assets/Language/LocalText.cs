using UnityEngine;
using UnityEngine.UI;

/// <summary>글자를 지금 언어로 보여 주고, 언어가 바뀌면 따라 바뀐다. 코드에서 LocalText.Show(글자, "영어 문구")로 쓴다.</summary>
[RequireComponent(typeof(Text))]
public class LocalText : MonoBehaviour
{
    Text label;
    string english = "";

    public static void Show(Text label, string english)
    {
        if (!label.TryGetComponent(out LocalText text)) text = label.gameObject.AddComponent<LocalText>();
        text.label = label;
        text.english = english;
        text.Refresh();
    }

    /// <summary>root 아래의 모든 글자가 언어를 따르게 한다. 지금 적혀 있는 글을 영어 문구로 삼는다.</summary>
    public static void ShowAll(GameObject root)
    {
        foreach (Text label in root.GetComponentsInChildren<Text>(true))
            if (!label.TryGetComponent(out LocalText _)) Show(label, label.text);
    }

    void OnEnable()
    {
        Language.Changed += Refresh;
        Refresh();
    }

    void OnDisable() => Language.Changed -= Refresh;

    void Refresh()
    {
        if (label != null) label.text = Language.Of(english);
    }
}
