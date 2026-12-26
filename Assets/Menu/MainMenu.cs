using UnityEngine;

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

    public void StartGame() => SceneTravel.Go(firstScene);
}
