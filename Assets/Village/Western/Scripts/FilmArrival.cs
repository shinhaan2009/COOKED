using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 집에서 처음 나왔을 때의 도착 장면. 빈 거리 끝에서 걸어오는 작은 모습, 부츠, 눈, 그리고 이름.
/// 컷의 시각은 곡(Arrival.ogg)에 맞춘다. 아무 키나 누르면 바로 끝난다.
/// </summary>
public class FilmArrival : MonoBehaviour
{
    [SerializeField] AudioClip music;

    [Tooltip("거리 반대쪽 끝에서 망원으로 바라보는 카메라의 자리")]
    [SerializeField] Vector3 farEye = new Vector3(0f, 0.5f, 15f);

    [SerializeField, Range(4f, 40f)] float farView = 11f;

    [Tooltip("걸어 나오는 거리 (m)")]
    [SerializeField, Min(0f)] float walk = 7f;

    const float BootsAt = 4.6f, EyesAt = 7.1f, NameAt = 9.6f, NameTime = 2.7f;      // 곡의 첫 음부터 잰 시각 (초)
    const float BootsAhead = 5.4f;                           // 부츠를 찍는 카메라까지 남겨 두는 거리. 컷이 끝날 때까지 지나치지 않게 (m)
    const float Deaf = 0.6f;                                 // 문을 나서며 누르고 있던 키로 바로 넘어가지 않게

    WesternFilm film;
    WesternScore score;
    FilmCard card;
    TomatoMovement movement;
    bool done;

    void Awake()
    {
        film = GetComponent<WesternFilm>();
        score = GetComponent<WesternScore>();
        card = GetComponent<FilmCard>();
    }

    void Update()
    {
        if (done || film.Player == null || !film.Outdoors || PlayerControl.Locked) return;
        done = true;
        movement = film.Player.Root.GetComponent<TomatoMovement>();
        StartCoroutine(Arrive());
    }

    IEnumerator Arrive()
    {
        PlayerControl.Lock(this);
        Coroutine play = StartCoroutine(Scene());
        float clock = 0f;
        while (!finished && !(clock > Deaf && AnyPressed()))
        {
            clock += Time.deltaTime;
            yield return null;
        }
        if (!finished)
        {
            StopCoroutine(play);
            card.StopAllCoroutines();
            card.Hide();
            score.Stop(0.6f);
        }
        movement.StopStepping();
        movement.StopFacing();
        Hush(null);
        film.Release(this);
        PlayerControl.Unlock(this);
    }

    bool finished;

    IEnumerator Scene()
    {
        FilmActor hero = film.Player;
        Vector3 start = hero.Root.position;
        Hush(hero.Root);
        score.Play(music);
        film.Cut(this, WesternFilm.Rank.Arrival, FilmShot.From(FarEye(hero), () => hero.Root.position + Vector3.up * 1.1f, farView));
        movement.Face(0f);
        movement.StepTo(new Vector3(Mathf.Clamp(start.x, -0.6f, 0.6f), start.y, start.z + walk));

        yield return At(BootsAt);
        film.Cut(this, WesternFilm.Rank.Arrival, FilmShot.Boots(hero, 9f, BootsAhead, 16f));
        yield return At(EyesAt);
        movement.StopStepping();
        film.Cut(this, WesternFilm.Rank.Arrival, Pick(hero, side => FilmShot.Eyes(hero, 1f, side), 7f, -7f, 18f, -18f));
        yield return At(NameAt - 0.5f);
        film.Cut(this, WesternFilm.Rank.Arrival, Pick(hero, side => FilmShot.Face(hero, side, 0.1f, 2.9f), -18f, 18f, -34f, 34f, 0f));
        yield return At(NameAt);
        string name = hero.Root.TryGetComponent(out PlayerStats stats) ? stats.PlayerName : "";
        yield return card.StartCoroutine(card.Show(name, NameTime, silent: true));
        finished = true;
    }

    // 낯선 사람이 들어서면 마을이 멈추고 쳐다본다. null이면 다시 제 할 일을 한다
    static void Hush(Transform stranger)
    {
        foreach (Villager who in Villager.All)
            if (who.TryGetComponent(out VillagerWalk walk)) walk.StareAt(stranger);
    }

    Vector3 FarEye(FilmActor hero)
    {
        foreach (float aside in new[] { 0f, -0.7f, 0.7f, -1.4f, 1.4f })
        {
            Vector3 eye = farEye + Vector3.right * aside;
            if (FilmActor.InView(eye, hero.Middle, hero.Root)) return eye;
        }
        return farEye;
    }

    // 다른 주민에게 가리지 않는 쪽을 고른다
    static FilmShot Pick(FilmActor hero, System.Func<float, FilmShot> shot, params float[] sides)
    {
        foreach (float side in sides)
            if (FilmActor.InView(shot(side).Place(0f).eye, hero.Eyes, hero.Root)) return shot(side);
        return shot(sides[0]);
    }

    float began = -1f;

    // 곡이 재생되지 않는 환경에서도 장면이 멈추지 않게 게임의 시간으로 잰다
    WaitUntil At(float time)
    {
        if (began < 0f) began = Time.time;
        return new WaitUntil(() => Time.time - began >= time);
    }

    static bool AnyPressed() => Time.timeScale > 0f
        && (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame && !Keyboard.current.escapeKey.wasPressedThisFrame
            || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
}
