using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

// 임시 시험용(사본에서만): COOKED.exe -menutest <폴더> 로 켜면 메뉴와 일시정지를 스스로 눌러 보고 그림과 결과를 남긴 뒤 끝난다
public class MenuTest : MonoBehaviour
{
    static string folder;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int at = System.Array.IndexOf(args, "-menutest");
        if (at < 0) return;
        folder = args[at + 1];
        Directory.CreateDirectory(folder);
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        UseOwnDevices();
        DontDestroyOnLoad(new GameObject("Menu test").AddComponent<MenuTest>().gameObject);
    }

    // 실제 마우스와 키보드가 시험에 끼어들지 않게 끄고 가상 장치만 쓴다
    static void UseOwnDevices()
    {
        foreach (InputDevice device in InputSystem.devices.ToArray())
            if (device is Mouse || device is Keyboard) InputSystem.DisableDevice(device);
        InputSystem.AddDevice<Keyboard>("Test keyboard").MakeCurrent();
        InputSystem.AddDevice<Mouse>("Test mouse").MakeCurrent();
    }

    static void Say(string what) => Debug.Log($"MENUTEST {Time.unscaledTime:0.0} {what}");
    static void Check(string what, bool good) => Say((good ? "PASS " : "FAIL ") + what);
    static string Chosen => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null ? EventSystem.current.currentSelectedGameObject.name : "none";
    static string Scene => SceneManager.GetActiveScene().name;
    static TomatoMovement Player => FindAnyObjectByType<TomatoMovement>();

    static IEnumerator Shot(string name)
    {
        yield return new WaitForSecondsRealtime(0.4f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        yield return null;
        yield return null;
    }

    static IEnumerator Tap(Key key)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        yield return null; yield return null; yield return null;
    }

    static IEnumerator Click(string item)
    {
        GameObject target = GameObject.Find(item);
        Vector3[] c = new Vector3[4];
        ((RectTransform)target.transform).GetWorldCorners(c);
        Vector2 at = (c[0] + c[2]) / 2f;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
        yield return null; yield return null;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at }.WithButton(MouseButton.Left));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
        yield return null; yield return null; yield return null;
    }

    static IEnumerator Until(string scene)
    {
        for (float t = 0f; t < 40f && (Scene != scene || SceneTravel.Traveling); t += Time.unscaledDeltaTime) yield return null;
        yield return new WaitForSecondsRealtime(2f);
        Check($"in {scene} (now {Scene})", Scene == scene);
    }

    static IEnumerator Walk(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W)); yield return null; }
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        yield return null;
    }

    // 주민 앞으로 옮겨 가 말을 걸고, 대화 중에 일시정지해 본다
    IEnumerator Talk()
    {
        VillagerTalk who = FindAnyObjectByType<VillagerTalk>();
        if (who == null) { Say("FAIL no villager to talk to"); yield break; }
        var body = Player.GetComponent<CharacterController>();
        Vector3 home = Player.transform.position;
        Vector3 at = who.transform.position + who.transform.forward * 1.1f;
        body.enabled = false;
        Player.transform.SetPositionAndRotation(at + Vector3.up * 0.05f, Quaternion.LookRotation(-who.transform.forward));
        yield return null;
        body.enabled = true;
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("7_talk_prompt");
        yield return Tap(Key.E);
        yield return new WaitForSecondsRealtime(2f);
        Check($"dialogue opens with {who.name}", Dialogue.Playing);
        yield return Shot("8_talk");
        yield return Tap(Key.Escape);
        yield return Tap(Key.Enter);
        yield return new WaitForSecondsRealtime(0.3f);
        Check("Enter on Resume closes pause, dialogue still open", !PauseMenu.Paused && Dialogue.Playing);
        for (int i = 0; i < 40 && Dialogue.Playing; i++) { yield return Tap(Key.E); yield return new WaitForSecondsRealtime(0.4f); }
        Check($"dialogue ends, control locked {PlayerControl.Locked}", !Dialogue.Playing && !PlayerControl.Locked);
        body.enabled = false;
        Player.transform.position = home;
        yield return null;
        body.enabled = true;
        yield return new WaitForSecondsRealtime(1.5f);
    }

    IEnumerator Start()
    {
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
        if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
        yield return new WaitForSecondsRealtime(8f);        // Unity 로고가 지나간 뒤
        Check($"starts in menu ({Scene})", Scene == "MainMenu");
        Check($"Start chosen first ({Chosen})", Chosen == "Start");
        yield return Shot("1_menu");
        yield return Tap(Key.Escape);
        Check("no pause in menu", !PauseMenu.Paused);
        yield return Tap(Key.DownArrow);
        Check($"down -> Controls ({Chosen})", Chosen == "Controls");
        yield return Tap(Key.Enter);
        Check($"controls page ({Chosen})", Chosen == "Back");
        yield return Shot("2_controls");
        yield return Tap(Key.Escape);
        Check($"Esc back ({Chosen})", Chosen == "Controls");
        yield return Tap(Key.S);
        Check($"S -> Quit ({Chosen})", Chosen == "Quit");
        yield return Shot("3_quit");
        yield return Click("Start");
        yield return Until("WesternVillage");
        yield return new WaitForSecondsRealtime(3f);

        yield return Talk();

        foreach (string place in new[] { "WesternVillage", "Restaurant" })
        {
            if (place == "Restaurant") { SceneTravel.Go(place); yield return Until(place); yield return new WaitForSecondsRealtime(3f); }
            Vector3 from = Player.transform.position;
            yield return Walk(1.5f);
            Check($"{place}: walks {(Player.transform.position - from).magnitude:0.00} m", (Player.transform.position - from).magnitude > 1f);
            yield return Shot($"4_{place}");
            yield return Tap(Key.Escape);
            Check($"{place}: paused, time {Time.timeScale}, chosen {Chosen}", PauseMenu.Paused && Time.timeScale == 0f && Chosen == "Resume");
            yield return Shot($"5_{place}_paused");
            Vector3 still = Player.transform.position;
            yield return Walk(1f);
            Check($"{place}: does not move while paused", (Player.transform.position - still).magnitude < 0.001f);
            yield return Tap(Key.Escape);
            Check($"{place}: Esc resumes, time {Time.timeScale}", !PauseMenu.Paused && Time.timeScale == 1f && !AudioListener.pause);
            from = Player.transform.position;
            yield return Walk(1f);
            Check($"{place}: walks again {(Player.transform.position - from).magnitude:0.00} m", (Player.transform.position - from).magnitude > 0.5f);
            yield return Tap(Key.Escape);
            yield return Click("Resume");
            Check($"{place}: click resumes", !PauseMenu.Paused && Time.timeScale == 1f);
        }
        yield return null;
        float worst = 0f, sum = 0f; int frames = 0;
        for (float t = 0f; t < 4f; t += Time.unscaledDeltaTime) { worst = Mathf.Max(worst, Time.unscaledDeltaTime); sum += Time.unscaledDeltaTime; frames++; yield return null; }
        Say($"restaurant {frames / sum:0} fps, worst frame {worst * 1000f:0} ms");

        yield return Tap(Key.Escape);
        yield return Click("Main menu");
        yield return Until("MainMenu");
        Check($"menu again: paused {PauseMenu.Paused}, time {Time.timeScale}, chosen {Chosen}", !PauseMenu.Paused && Time.timeScale == 1f && !AudioListener.pause);
        yield return Shot("6_menu_again");
        yield return Click("Quit");
        yield return new WaitForSecondsRealtime(2f);
        Say("FAIL still running after Quit");
        Application.Quit();
    }
}
