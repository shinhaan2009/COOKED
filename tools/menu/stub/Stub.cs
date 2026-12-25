// 시험용 임시 대역. 대화창 스레드의 SceneTravel, PlayerControl이 오면 지운다
using UnityEngine;
public static class SceneTravel { public static bool Traveling; public static void Go(string s) { Time.timeScale = 1f; UnityEngine.SceneManagement.SceneManager.LoadScene(s); } }
public static class PlayerControl { public static void Lock(Object o) {} public static void Unlock(Object o) {} }
