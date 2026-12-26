using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Esc 키로 여닫는 일시정지 메뉴. 씬에 놓지 않아도 게임이 시작될 때 Resources의 프리팹에서 저절로 생긴다.
/// </summary>
public class PauseMenu : MenuPages
{
    const string Prefab = "PauseMenu", MenuScene = "MainMenu";

    [SerializeField] GameObject screen;
    [SerializeField] EventSystem events;                    // 게임 씬에는 EventSystem이 없으므로 열려 있는 동안만 켠다

    float timeScale = 1f;
    bool closing;

    /// <summary>일시정지 중인가.</summary>
    public static bool Paused { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        Paused = false;
        DontDestroyOnLoad(Instantiate(Resources.Load<GameObject>(Prefab)));
    }

    void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        LocalText.ShowAll(gameObject);
        SetOpen(false);
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Paused || mode != LoadSceneMode.Single) return;
        timeScale = 1f;                                     // 앞 씬의 느린 장면이 새 씬까지 이어지지 않게
        StopAllCoroutines();
        Release();
    }

    void Update()
    {
        if (!Paused)
        {
            if (EscapePressed && !SceneTravel.Traveling && SceneManager.GetActiveScene().name != MenuScene) Pause();
            return;
        }
        if (closing || SceneTravel.Traveling) return;
        KeepSelection();
        if (!EscapePressed) return;
        if (OnControls) HideControls();
        else Resume();
    }

    void Pause()
    {
        Paused = true;
        timeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        PlayerControl.Lock(this);
        SetOpen(true);
        ShowFirst();
    }

    public void Resume()
    {
        if (closing) return;
        closing = true;
        SetOpen(false);
        StartCoroutine(ReleaseNextFrame());
    }

    // 메뉴를 닫은 키나 클릭이 같은 프레임에 대화를 넘기거나 총을 쏘지 않게 한 프레임 늦게 푼다
    IEnumerator ReleaseNextFrame()
    {
        yield return null;
        Release();
    }

    void Release()
    {
        Paused = closing = false;
        SetOpen(false);
        Time.timeScale = timeScale;
        AudioListener.pause = false;
        PlayerControl.Unlock(this);
    }

    // 어두워지는 동안에는 멈춘 채로 있다가 새 씬이 열리면 풀린다
    public void ToMainMenu()
    {
        if (!SceneTravel.Traveling) SceneTravel.Go(MenuScene);
    }

    void SetOpen(bool open)
    {
        events.gameObject.SetActive(open);
        screen.SetActive(open);
    }
}
