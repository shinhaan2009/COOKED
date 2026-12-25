using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>화면이 어두워진 뒤 다른 씬을 열고 다시 밝아진다. 시간이 멈춰 있어도(일시정지) 움직인다.</summary>
public static class SceneTravel
{
    const float FadeOut = 0.7f, FadeIn = 0.9f;

    /// <summary>씬을 옮기는 중인가. 새 씬이 다 밝아질 때까지 참이다.</summary>
    public static bool Traveling { get; private set; }

    public static void Go(string scene)
    {
        if (Traveling) return;
        Traveling = true;
        StoryScreen.Instance.StartCoroutine(Travel(scene));
    }

    static IEnumerator Travel(string scene)
    {
        PlayerControl.Lock(StoryScreen.Instance);
        yield return ScreenFade.Out(FadeOut);
        PlayerControl.UnlockAll();                          // 앞 씬에서 풀지 못한 잠금을 새 씬으로 가져가지 않는다
        PlayerControl.Lock(StoryScreen.Instance);
        Time.timeScale = 1f;
        AsyncOperation loading = Load(scene);
        if (loading != null)
        {
            yield return loading;
            yield return null;                              // 새 씬의 첫 프레임은 검은 화면 뒤에서 지나가게 한다
            yield return null;
        }
        PlayerControl.Unlock(StoryScreen.Instance);
        yield return ScreenFade.In(FadeIn);
        Traveling = false;
    }

    static AsyncOperation Load(string scene)
    {
#if UNITY_EDITOR
        // 에디터에서는 빌드 목록에 없는 씬도 열 수 있어야 한다
        foreach (string guid in AssetDatabase.FindAssets($"t:Scene {scene}"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == scene)
                return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        }
#else
        if (Application.CanStreamedLevelBeLoaded(scene)) return SceneManager.LoadSceneAsync(scene);
#endif
        Debug.LogError($"SceneTravel: '{scene}' 씬을 찾지 못했습니다. 이름과 빌드 목록을 확인하세요.");
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => Traveling = false;
}
