using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

// 임시 시험용(사본에서만): COOKED.exe -storytest <폴더> 로 켜면 레스토랑을 처음부터 끝까지 스스로 해 보고 그림과 결과를 남긴 뒤 끝난다
public class StoryTest : MonoBehaviour
{
    static string folder;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int at = System.Array.IndexOf(args, "-storytest");
        if (at < 0) return;
        folder = args[at + 1];
        Directory.CreateDirectory(folder);
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        UseOwnDevices();
        DontDestroyOnLoad(new GameObject("Story test").AddComponent<StoryTest>().gameObject);
    }

    // 실제 마우스와 키보드가 시험에 끼어들지 않게 끄고 가상 장치만 쓴다
    static void UseOwnDevices()
    {
        foreach (InputDevice device in InputSystem.devices.ToArray())
            if (device is Mouse || device is Keyboard) InputSystem.DisableDevice(device);
        InputSystem.AddDevice<Keyboard>("Test keyboard").MakeCurrent();
        InputSystem.AddDevice<Mouse>("Test mouse").MakeCurrent();
    }

    static void Say(string what) => Debug.Log($"STORYTEST {Time.unscaledTime:0.0} {what}");
    static void Check(string what, bool good) => Say((good ? "PASS " : "FAIL ") + what);
    static string Scene => SceneManager.GetActiveScene().name;
    static PlayerHealth Life => FindAnyObjectByType<PlayerHealth>();
    static Vector2 At { get { Vector3 p = Life.transform.position; return new Vector2(p.x, p.z); } }
    static string Foes() => string.Join("; ", Enemy.All.Select(e => $"{e.name} hp {e.Health:0} at {e.transform.position:F1}"));
    static string Clip(string who)
    {
        Animator a = FindObjectsByType<Animator>(FindObjectsSortMode.None).FirstOrDefault(x => x.name.StartsWith(who));
        if (a == null) return "missing";
        var info = a.GetCurrentAnimatorClipInfo(0);
        return info.Length > 0 ? info[0].clip.name : "none";
    }

    int shots;
    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{++shots:00}_{name}.png"));
        yield return null;
        yield return null;
    }

    static void Press(params Key[] keys) => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
    static void Point(Vector2 at, bool click) => InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at }.WithButton(MouseButton.Left, click));

    static IEnumerator Tap(Key key)
    {
        Press(key); yield return null; yield return null;
        Press(); yield return null; yield return null;
    }

    static IEnumerator Until(string scene)
    {
        for (float t = 0f; t < 40f && (Scene != scene || SceneTravel.Traveling); t += Time.unscaledDeltaTime) yield return null;
        yield return new WaitForSecondsRealtime(1f);
        Check($"in {scene} (now {Scene})", Scene == scene);
    }

    static void Step(Vector2 to)
    {
        Vector2 d = (to - At).normalized; var keys = new List<Key>();
        if (d.y > 0.38f) keys.Add(Key.W); if (d.y < -0.38f) keys.Add(Key.S); if (d.x > 0.38f) keys.Add(Key.D); if (d.x < -0.38f) keys.Add(Key.A);
        Press(keys.ToArray());
    }

    static IEnumerator GoTo(Vector2 to)
    {
        float t = 0f;
        for (; t < 20f && !StoryScene.Playing && !Life.IsDead && (to - At).magnitude > 0.35f; t += Time.deltaTime) { Step(to); yield return null; }
        Press();
        if (t >= 20f) Say($"FAIL stuck on the way to {to} at {Life.transform.position:F2}");
    }

    // 장면이 끝날 때까지 1.1초마다 찍고, 대사는 2.4초마다 넘긴다
    IEnumerator Watch(string name, System.Func<bool> going)
    {
        float next = 0f, press = Time.time + 2.4f, limit = Time.time + 90f;
        string line = "";
        while (going() && Time.time < limit)
        {
            if (Time.time >= next) { next = Time.time + 1.1f; yield return Shot(name); Say($"shot {shots} brother {Clip("Brother")} diner {Clip("Diner")} dialogue {Dialogue.Playing} {line}"); }
            if (Dialogue.Playing && Time.time > press) { press = Time.time + 1.2f; yield return Tap(Key.Space); }
            yield return null;
        }
        Check($"{name} ends by itself", Time.time < limit);
    }

    static readonly Vector2[] Way = { new Vector2(0f, 3.6f), new Vector2(0f, 8.5f), new Vector2(-1f, 10.2f), new Vector2(-2.1f, 11.8f), new Vector2(-2.4f, 13.4f), new Vector2(-1.6f, 15.4f), new Vector2(0f, 17f), new Vector2(0f, 23f), new Vector2(0f, 30f), new Vector2(0f, 34f) };

    static bool Sees(Enemy foe)
    {
        Vector3 from = Life.transform.position + Vector3.up, to = foe.transform.position + Vector3.up * 1.2f;
        return !Physics.Linecast(from, to, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<Enemy>() || hit.collider.GetComponentInParent<PlayerHealth>();
    }

    IEnumerator Fight()
    {
        int way = 1; float next = 0f, began = Time.time; bool taken = false;
        while (Time.time - began < 120f && !StoryScene.Playing && way < Way.Length && !Life.IsDead)
        {
            Enemy foe = Enemy.All.Where(e => (e.transform.position - Life.transform.position).magnitude < 11f && Sees(e)).OrderBy(e => (e.transform.position - Life.transform.position).sqrMagnitude).FirstOrDefault();
            if (foe != null)
            {
                if ((foe.transform.position - Life.transform.position).magnitude < 2.2f) Press(Key.LeftCtrl, Key.S); else Press(Key.LeftCtrl);
                bool click = Time.time > next; if (click) next = Time.time + 0.65f;
                Point(Camera.main.WorldToScreenPoint(foe.transform.position + Vector3.up * 1.2f), click);
                if (!taken && Time.time - began > 1.5f) { taken = true; yield return Shot("fight"); }
            }
            else { Step(Way[way]); if ((Way[way] - At).magnitude < 0.4f) { way++; if (way == 6) yield return Shot("past_table"); } }
            yield return null;
        }
        Press(); Point(Vector2.zero, false);
        Say($"fight {Time.time - began:0.0}s at {Life.transform.position:F2} dead {Life.IsDead} left {Foes()}");
    }

    IEnumerator Restart()
    {
        yield return new WaitForSeconds(2.6f);
        yield return Tap(Key.R);
        yield return new WaitForSeconds(2f);
    }

    IEnumerator Start()
    {
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
        if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
        yield return new WaitForSecondsRealtime(8f);
        SceneTravel.Go("Restaurant");
        yield return Until("Restaurant");
        Camera eye = Camera.main;
        float usual = eye.fieldOfView;

        // 1. 시작에서 배식구 문까지 걷기. 장면 전에는 요리사가 덤비지 않아야 한다
        Say($"start {Life.transform.position:F2} foes {Foes()}");
        yield return Shot("start");
        Vector3[] cooks = Enemy.All.Select(e => e.transform.position).ToArray();
        yield return GoTo(new Vector2(0f, -9f));
        for (float t = 0f; t < 25f && !StoryScene.Playing; t += Time.deltaTime) { Step(new Vector2(0f, 4.6f)); yield return null; }
        Press();
        Check($"scene starts at {Life.transform.position:F2}, control locked {PlayerControl.Locked}", StoryScene.Playing && PlayerControl.Locked);
        Check($"cooks left Tomatolio alone, freshness {Life.GetComponent<PlayerStats>().Get("Freshness")}", Enemy.Unaware && !Life.IsDead);
        float began = Time.time;
        yield return Watch("scene", () => StoryScene.Playing);
        Say($"scene took {Time.time - began:0.0}s");
        Check($"control back, enemies awake", !PlayerControl.Locked && !Enemy.Unaware);
        yield return new WaitForSeconds(1.2f);
        Check($"camera back, view {eye.fieldOfView:0.0} of {usual:0.0}", Mathf.Abs(eye.fieldOfView - usual) < 0.1f && eye.GetComponent<VillageCamera>().enabled);
        Check($"brother {Clip("Brother")} diner {Clip("Diner")}", Clip("Brother").Contains("Limp") && Clip("Diner").Contains("Cower"));
        yield return Shot("after_scene");

        // 2. 가만히 맞고 쓰러졌다가 다시 시작하면 문 앞이고 장면은 건너뛴다
        for (float t = 0f; t < 45f && !Life.IsDead; t += Time.deltaTime) yield return null;
        Check("cooks come and kill", Life.IsDead);
        yield return Restart();
        Check($"restart at {Life.transform.position:F2}, scene skipped", (At - new Vector2(0f, 3.6f)).magnitude < 0.8f && !StoryScene.Playing && !Life.IsDead);
        Check($"brother {Clip("Brother")} diner {Clip("Diner")} after restart", Clip("Brother").Contains("Limp") && Clip("Diner").Contains("Cower"));
        yield return Shot("restarted");

        // 3. 싸우며 정문까지
        for (int tries = 0; tries < 4 && !StoryScene.Playing; tries++) { if (Life.IsDead) yield return Restart(); yield return Fight(); }
        Check($"ending starts at {Life.transform.position:F2}", StoryScene.Playing);
        yield return Watch("ending", () => StoryScene.Playing && GameObject.Find("Ending card") == null);
        Check("ending card", GameObject.Find("Ending card") != null);
        yield return new WaitForSeconds(6.5f);
        yield return Shot("card");
        yield return Tap(Key.Escape);
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Shot("card_esc");
        Check($"Esc does not leave the card, time {Time.timeScale}", !SceneTravel.Traveling);
        if (Time.timeScale == 0f) yield return Tap(Key.Escape);
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Tap(Key.Space);
        yield return Until("MainMenu");
        yield return Shot("menu");

        // 4. 다시 들어가면 장면이 처음부터
        SceneTravel.Go("Restaurant");
        yield return Until("Restaurant");
        Check($"second game: cooks unaware {Enemy.Unaware}, start {Life.transform.position:F2}", Enemy.Unaware && At.y < -10f);
        yield return Shot("second_game");
        Say("done");
        Application.Quit();
    }
}
