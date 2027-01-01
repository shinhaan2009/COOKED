using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 기다림. 밖에서 한동안 아무것도 누르지 않으면 풍차, 까마귀, 부츠, 눈, 텅 빈 거리를 길게 보여 준다. 무엇이든 누르거나 마우스를 움직이면 바로 돌아온다.
/// 가만히 서서 시가에 불을 붙일 때는 얼굴로 다가간다.
/// </summary>
public class FilmIdle : MonoBehaviour
{
    [Tooltip("이만큼 아무것도 누르지 않으면 시작한다 (초)")]
    [SerializeField, Min(1f)] float patience = 9f;

    [SerializeField] Vector2 cutTime = new Vector2(5f, 8f);

    [Tooltip("돌아가는 풍차의 날개")]
    [SerializeField] Transform windPump;

    [Tooltip("까마귀들 (Crows)")]
    [SerializeField] Transform crows;

    [Tooltip("거리를 길게 바라보는 카메라의 자리")]
    [SerializeField] Vector3[] streetEyes = { new Vector3(-1.6f, 0.45f, 17f), new Vector3(2.2f, 0.5f, -9f) };

    const float MouseSlop = 6f;                              // 이보다 적게 움직인 마우스는 건드리지 않은 것으로 본다 (픽셀/프레임)
    const float SmokeStays = 1.4f;

    WesternFilm film;
    PlayerCigar cigar;
    PlayerWeapon weapon;
    TomatoMovement movement;
    readonly List<int> order = new List<int>();
    float still, nextCut, smokeUntil;
    bool playing, smoking;

    void Awake() => film = GetComponent<WesternFilm>();

    void OnDisable() => Stop();

    void Update()
    {
        if (Time.deltaTime <= 0f || film.Player == null) return;
        if (movement == null)
        {
            movement = film.Player.Root.GetComponent<TomatoMovement>();
            cigar = movement.GetComponent<PlayerCigar>();
            weapon = movement.GetComponent<PlayerWeapon>();
        }
        bool free = VillageJob.Current == null && film.Outdoors && !PlayerControl.Locked && (weapon == null || !weapon.Aiming) && movement.Velocity.sqrMagnitude < 0.01f;
        still = free && !Touched() ? still + Time.deltaTime : 0f;
        if (still <= 0f) Stop();
        WatchCigar(free);
        if (smoking || still < patience) return;

        if (playing && Time.time < nextCut && !Crowded()) return;
        FilmShot shot = Next();
        if (shot == null) return;
        if (playing = film.Cut(this, WesternFilm.Rank.Idle, shot)) nextCut = Time.time + Random.Range(cutTime.x, cutTime.y);
    }

    void Stop()
    {
        if (!playing && !smoking) return;
        playing = smoking = false;
        film.Release(this);
    }

    // 시가를 물었지만 아직 불이 붙지 않았을 때부터 첫 연기까지
    void WatchCigar(bool free)
    {
        if (cigar == null || !free) return;
        if (cigar.Phase != PlayerCigar.SmokePhase.None && !cigar.Smoking) smokeUntil = Time.time + SmokeStays;
        if (Time.time > smokeUntil)
        {
            if (smoking) Stop();
            return;
        }
        if (smoking) return;
        // 토마토가 카메라를 향해 돌아서므로, 얼굴을 따라 돌지 않고 게임 카메라 쪽의 한자리에 놓는다
        FilmActor hero = film.Player;
        Vector3 way = Vector3.ProjectOnPlane(film.UsualEye - hero.Root.position, Vector3.up).normalized;
        Vector3 eye = hero.Eyes + way * 2.3f + Vector3.down * 0.1f;
        if (!FilmActor.InView(eye, hero.Eyes, hero.Root)) return;
        smoking = film.Cut(this, WesternFilm.Rank.Smoke, FilmShot.From(eye, () => hero.Eyes + Vector3.down * 0.06f, 22f, -way * 0.03f));
        playing = false;
    }

    // 지나가던 주민이 카메라에 몸을 들이밀었는가
    bool Crowded()
    {
        Vector3 eye = film.View.transform.position;
        return !FilmActor.InView(eye, eye + film.View.transform.forward * 0.8f, film.Player.Root);
    }

    static bool Touched()
    {
        Keyboard keys = Keyboard.current;
        Mouse mouse = Mouse.current;
        return keys != null && keys.anyKey.isPressed
            || mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.scroll.ReadValue() != Vector2.zero || mouse.delta.ReadValue().sqrMagnitude > MouseSlop * MouseSlop);
    }

    // 여섯 가지를 섞어 한 번씩 돌린다. 지금 자리에서 찍을 수 없는 것은 건너뛴다
    FilmShot Next()
    {
        for (int tries = 0; tries < 8; tries++)
        {
            if (order.Count == 0)
            {
                for (int i = 0; i < 6; i++) order.Insert(Random.Range(0, order.Count + 1), i);
                if (!playing) { order.Remove(0); order.Insert(0, 0); }      // 처음은 언제나 텅 빈 거리의 작은 모습
            }
            int kind = order[0];
            order.RemoveAt(0);
            FilmShot shot = Compose(kind);
            if (shot != null) return shot;
        }
        return null;
    }

    FilmShot Compose(int kind)
    {
        FilmActor hero = film.Player;
        FilmShot shot;
        switch (kind)
        {
            case 0:
                Vector3 eye = streetEyes[0];
                foreach (Vector3 other in streetEyes)
                    if ((other - hero.Root.position).sqrMagnitude > (eye - hero.Root.position).sqrMagnitude) eye = other;
                float far = Vector3.Distance(eye, hero.Root.position);
                if (far < 7f || !hero.SeenFrom(eye)) return null;
                // 인물은 화면 높이의 4분의 1쯤, 한쪽으로 치우치게
                Vector3 aside = Vector3.Cross(Vector3.up, (hero.Root.position - eye).normalized) * (far * 0.07f);
                return FilmShot.From(eye, () => hero.Root.position + Vector3.up * 1.5f + aside, Mathf.Clamp(2f * Mathf.Atan(2.8f / far) * Mathf.Rad2Deg, 8f, 34f));
            case 1:
                if (windPump == null) return null;
                Vector3 pump = windPump.position;
                return FilmShot.From(new Vector3(pump.x - 5.5f, 1.1f, pump.z - 15f), () => pump + Vector3.down * 0.5f, 15f);
            case 2:
                Transform crow = SittingCrow();
                if (crow == null) return null;
                Vector3 bird = crow.position + Vector3.up * 0.14f;
                foreach (float turn in new[] { 40f, -40f, 130f, -130f })
                {
                    Vector3 from = bird + Quaternion.AngleAxis(turn, Vector3.up) * crow.forward * 2.2f + Vector3.down * 0.05f;
                    if (from.y > 0.1f && FilmActor.InView(from, bird, crow)) return FilmShot.From(from, () => crow != null ? crow.position + Vector3.up * 0.14f : bird, 13f);
                }
                return null;
            case 3:
                shot = FilmShot.Boots(hero, 22f);
                return FilmActor.InView(shot.Place(0f).eye, hero.Boots + Vector3.up * 0.15f, hero.Root) ? shot : null;
            case 4:
                shot = FilmShot.Eyes(hero);
                return FilmActor.InView(shot.Place(0f).eye, hero.Eyes, hero.Root) ? shot : null;
            default:
                Villager watcher = null;
                foreach (Villager who in Villager.All)
                    if (watcher == null || (who.transform.position - hero.Root.position).sqrMagnitude < (watcher.transform.position - hero.Root.position).sqrMagnitude) watcher = who;
                if (watcher == null) return null;
                var actor = new FilmActor(watcher.transform);
                if (!actor.Whole) return null;
                shot = FilmShot.Eyes(actor, 0.8f, 10f);
                return FilmActor.InView(shot.Place(0f).eye, actor.Eyes, actor.Root) ? shot : null;
        }
    }

    Transform SittingCrow()
    {
        if (crows == null) return null;
        Transform best = null;
        foreach (Transform crow in crows)
            if (crow.childCount > 0 && crow.GetChild(0).gameObject.activeSelf && (best == null || (crow.position - film.Player.Root.position).sqrMagnitude < (best.position - film.Player.Root.position).sqrMagnitude)) best = crow;
        return best;
    }
}
