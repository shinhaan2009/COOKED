using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 시작 메뉴. 접시 위의 토마토가 고른 줄에 따라 표정을 바꾼다.
/// </summary>
public class MainMenu : MenuPages
{
    [Tooltip("시작을 누르면 여는 씬")]
    [SerializeField] string firstScene = "WesternVillage";

    [SerializeField] TomatoFace tomato;
    [SerializeField] MenuLine startItem;
    [SerializeField] MenuLine quitItem;

    void Start()
    {
        LocalText.ShowAll(gameObject);
        if (Growth.Started) OfferContinue();
        PlayerHealth.ForgetRestart();                       // 새 게임은 처음 자리에서 시작한다
        Objectives.Clear();                                 // 하던 게임의 목표가 메뉴에 남지 않게
        ShowFirst();
    }

    void Update()
    {
        if (SceneTravel.Traveling) return;
        if (OnControls && EscapePressed) HideControls();
        KeepSelection();
        if (tomato != null)
            tomato.Resting = OnControls ? TomatoFace.Expression.Neutral
                : startItem.Selected ? TomatoFace.Expression.Angry
                : quitItem.Selected ? TomatoFace.Expression.Sad
                : TomatoFace.Expression.Neutral;
    }

    // 키운 토마토가 있으면 맨 위에 "이어하기"를 두고, 그 아래에 처음부터 하는 줄을 더한다
    void OfferContinue()
    {
        const float LineHeight = 92f;
        MenuLine again = Instantiate(startItem, startItem.transform.parent);
        again.name = "New game";
        again.transform.SetSiblingIndex(startItem.transform.GetSiblingIndex() + 1);
        ((RectTransform)startItem.transform).anchoredPosition += Vector2.up * LineHeight;
        LocalText.Show(startItem.GetComponentInChildren<Text>(), "Continue");
        Text words = again.GetComponentInChildren<Text>();
        LocalText.Show(words, "New game");

        bool sure = false;
        var button = again.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            if (sure)
            {
                Growth.Forget();
                StartGame();
                return;
            }
            sure = true;                                    // 레벨과 돈이 사라지므로 한 번 더 묻는다
            LocalText.Show(words, "Erase progress?");
        });
    }

    public void StartGame() => SceneTravel.Go(firstScene);
}
