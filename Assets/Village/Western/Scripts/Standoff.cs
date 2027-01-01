using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 대치. 밖에서 떨어진 주민을 겨눈 채 쏘지 않고 버티면 시작된다. 주민도 멈춰 서서 마주 보고,
/// 넓은 화면에서 부츠, 손, 눈으로 컷이 점점 짧아지다가 음악이 끊기고 침묵만 남는다.
/// 언제든 클릭하면 쏘고, Ctrl을 놓거나 움직이면 물러난다. 총을 겨누기만 해도 가까운 주민들은 멈춰서 쳐다본다.
/// </summary>
public class Standoff : MonoBehaviour
{
    [SerializeField] AudioClip music;

    [Tooltip("이만큼 겨누고 있으면 시작한다 (초)")]
    [SerializeField, Min(0.2f)] float patience = 1.1f;

    [Tooltip("상대와의 거리 (m)")]
    [SerializeField] Vector2 range = new Vector2(3.5f, 16f);

    [Tooltip("다음 대치까지의 시간 (초)")]
    [SerializeField, Min(0f)] float rest = 25f;

    enum Look { Wide, PastMine, PastTheirs, TheirFace, MyFace, MyGun, TheirEyes, MyEyes, Witness }

    // 컷의 순서와 길이 (초). 합이 25초이고, 곡의 마지막 타격과 함께 끝난다. 25초 안에서 길이가 3.6초부터 0.25초까지 줄어든다
    static readonly (Look look, float seconds, float close)[] Cuts =
    {
        (Look.Wide, 3.6f, 1f), (Look.PastMine, 2.9f, 1f), (Look.TheirFace, 2.5f, 1f), (Look.PastTheirs, 2.25f, 1f), (Look.MyFace, 2f, 1f),
        (Look.MyGun, 1.75f, 1f), (Look.Witness, 1.5f, 1f), (Look.TheirEyes, 1.4f, 0.8f), (Look.MyEyes, 1.25f, 0.8f), (Look.MyGun, 1f, 1.3f),
        (Look.TheirEyes, 0.9f, 1f), (Look.MyEyes, 0.8f, 1f), (Look.Witness, 0.65f, 1.4f), (Look.TheirEyes, 0.55f, 1.2f), (Look.MyGun, 0.45f, 1.7f),
        (Look.MyEyes, 0.4f, 1.2f), (Look.TheirEyes, 0.35f, 1.35f), (Look.MyEyes, 0.25f, 1.35f), (Look.TheirEyes, 0.25f, 1.5f), (Look.MyEyes, 0.25f, 1.5f),
    };
    const float Wait = 8f;                                   // 침묵 속에서 기다려 주는 시간 (초)
    const float ShotHold = 1.7f;                             // 쏜 뒤 넓은 화면에 머무는 시간 (초)
    const float PickRadius = 0.075f;                         // 커서에서 이만큼 안쪽의 주민을 겨눈 것으로 본다 (화면 높이에 대한 비율)
    const float StareRange = 13f, StareAfter = 0.45f, StareStays = 1.6f;

    WesternFilm film;
    WesternScore score;
    WesternSound sound;
    PlayerWeapon weapon;
    TomatoMovement movement;
    readonly Dictionary<Villager, FilmActor> actors = new Dictionary<Villager, FilmActor>();
    readonly List<Villager> staring = new List<Villager>();
    Villager marked;
    float held, raisedFor, staresUntil, ready;
    bool running, fired, mustLower;

    /// <summary>대치가 벌어지고 있는가.</summary>
    public bool Running => running;

    void Awake()
    {
        film = GetComponent<WesternFilm>();
        score = GetComponent<WesternScore>();
        sound = GetComponent<WesternSound>();
    }

    void OnEnable() => Revolver.Shot += OnShot;

    void OnDisable()
    {
        Revolver.Shot -= OnShot;
        if (running) Finish();
        StopStares();
    }

    void OnShot(Vector3 from, Vector3 to)
    {
        fired = true;
        held = 0f;
        StopStares();                                        // 이제부터는 저마다 놀라거나 달아난다
        raisedFor = 0f;
    }

    void Update()
    {
        if (Time.deltaTime <= 0f || film.Player == null) return;
        if (weapon == null)
        {
            weapon = film.Player.Root.GetComponent<PlayerWeapon>();
            movement = film.Player.Root.GetComponent<TomatoMovement>();
            if (weapon == null) return;
        }
        if (!weapon.Aiming) mustLower = false;
        if (VillageJob.Current != null)                     // 의뢰로 쏘는 동안에는 대치하지 않는다
        {
            held = raisedFor = 0f;
            return;
        }
        MakeThemStare();
        if (running) return;

        Villager target = weapon.Aiming && !mustLower && film.Outdoors && Time.time > ready && !Moving() ? Target() : null;
        held = target != null && target == marked ? held + Time.deltaTime : 0f;
        marked = target;
        if (held >= patience) StartCoroutine(Face(target));
    }

    bool Moving() => movement.Velocity.sqrMagnitude > 0.04f;

    FilmActor Actor(Villager who)
    {
        if (!actors.TryGetValue(who, out FilmActor actor)) actors[who] = actor = new FilmActor(who.transform);
        return actor;
    }

    // 커서가 가리키는 주민
    Villager Target()
    {
        if (Mouse.current == null) return null;
        Vector2 cursor = Mouse.current.position.ReadValue();
        Villager best = null;
        float nearest = PickRadius * Screen.height;
        foreach (Villager who in Villager.All)
        {
            float distance = Vector3.Distance(who.transform.position, film.Player.Root.position);
            FilmActor actor = Actor(who);
            if (distance < range.x || distance > range.y || !actor.Whole || IsUpset(who)) continue;
            Vector3 seen = film.View.WorldToScreenPoint(actor.Middle);
            if (seen.z <= 0f) continue;
            // 가까이 있는 주민은 화면에서 크므로 그만큼 넉넉하게 잡는다
            float size = 0.55f * who.transform.lossyScale.y / (seen.z * Mathf.Tan(film.View.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Screen.height * 0.5f;
            float off = Vector2.Distance(cursor, seen) - size;
            if (off > nearest || !FilmActor.InView(film.Player.Eyes, actor.Eyes, who.transform, film.Player.Root)) continue;
            best = who;
            nearest = off;
        }
        return best;
    }

    static bool IsUpset(Villager who) => who.TryGetComponent(out VillagerWalk walk) && walk.Upset;

    // ---- 겨눈 총을 본 주민들 ----
    void MakeThemStare()
    {
        raisedFor = weapon.Aiming ? raisedFor + Time.deltaTime : 0f;
        if (raisedFor > StareAfter)
        {
            staresUntil = Time.time + StareStays;
            foreach (Villager who in Villager.All)
            {
                if (staring.Contains(who) || IsUpset(who)) continue;
                if ((who.transform.position - film.Player.Root.position).sqrMagnitude > StareRange * StareRange) continue;
                if (!who.TryGetComponent(out VillagerWalk walk) || !FilmActor.Clear(film.Player.Eyes, Actor(who).Eyes, who.transform, film.Player.Root)) continue;
                walk.StareAt(film.Player.Root);
                staring.Add(who);
            }
        }
        else if (staring.Count > 0 && Time.time > staresUntil && !running) StopStares();
    }

    void StopStares()
    {
        foreach (Villager who in staring)
            if (who != null && who.TryGetComponent(out VillagerWalk walk)) walk.StareAt(null);
        staring.Clear();
    }

    // ---- 대치 ----
    IEnumerator Face(Villager who)
    {
        FilmActor me = film.Player, foe = Actor(who), witness = Witness(who);
        FilmShot wide = FilmShot.Wide(me, foe);
        running = true;
        fired = false;
        weapon.Mark = foe.Root;
        if (who.TryGetComponent(out VillagerWalk walk))
        {
            walk.StareAt(me.Root);
            if (!staring.Contains(who)) staring.Add(who);
        }
        who.Show(Villager.Expression.Neutral, 60f);
        score.Play(music);
        sound.Hold(0.45f);

        // 컷은 음악의 시각에 맞춘다. 한 컷이 조금 늦어도 다음 컷이 밀리지 않는다
        float began = Time.time, end = 0f;
        foreach ((Look look, float seconds, float close) in Cuts)
        {
            end += seconds;
            film.Cut(this, WesternFilm.Rank.Standoff, Compose(look, close, me, foe, witness, wide) ?? FilmShot.Eyes(look == Look.MyEyes ? foe : me));
            while (Time.time - began < end && Holding()) yield return null;
            if (!Holding()) break;
        }
        if (Holding())
        {
            // 타격과 함께 음악이 끊기고, 바람도 없이 눈만 남는다
            sound.Hold(0f);
            film.Cut(this, WesternFilm.Rank.Standoff, FilmShot.Eyes(foe, 1.15f));
            for (float left = Wait; left > 0f && Holding(); left -= Time.deltaTime) yield return null;
        }

        if (fired)
        {
            film.Cut(this, WesternFilm.Rank.Standoff, wide ?? FilmShot.PastBoots(me, foe));
            for (float left = ShotHold; left > 0f && !Moving(); left -= Time.deltaTime) yield return null;
        }
        else score.Stop(0.9f);
        Finish();
    }

    // 쏘지도 물러서지도 않고 버티고 있는가
    bool Holding() => !fired && weapon.Aiming && !Moving() && film.Outdoors && marked != null && !IsUpset(marked);

    void Finish()
    {
        running = false;
        mustLower = true;                                    // 총을 내렸다가 다시 겨눠야 또 시작한다
        held = 0f;
        ready = Time.time + rest;
        if (weapon != null) weapon.Mark = null;
        if (marked != null) marked.Show(Villager.Expression.Neutral, 0f);
        sound.Hold(1f);
        film.Release(this);
    }

    // 곁에서 지켜보는 셋째 인물. 없으면 null
    FilmActor Witness(Villager foe)
    {
        FilmActor best = null;
        float nearest = 14f;
        Vector3 middle = (foe.transform.position + film.Player.Root.position) * 0.5f;
        foreach (Villager who in Villager.All)
        {
            float distance = Vector3.Distance(who.transform.position, middle);
            if (who == foe || distance > nearest || !Actor(who).Whole || IsUpset(who)) continue;
            best = Actor(who);
            nearest = distance;
        }
        return best;
    }

    /// <summary>벽에 가리지 않는 구도를 고른다. 없으면 null.</summary>
    static FilmShot Compose(Look look, float close, FilmActor me, FilmActor foe, FilmActor witness, FilmShot wide)
    {
        switch (look)
        {
            case Look.Wide: return wide ?? Open(FilmShot.PastBoots(me, foe), me, foe);
            case Look.PastMine: return Open(FilmShot.PastBoots(me, foe), me, foe);
            case Look.PastTheirs: return Open(FilmShot.PastBoots(foe, me), foe, me);
            case Look.TheirFace: return Open(FilmShot.Face(foe, 16f), foe) ?? Open(FilmShot.Face(foe, -16f), foe);
            case Look.MyFace: return Open(FilmShot.Face(me, -16f), me) ?? Open(FilmShot.Face(me, 16f), me);
            case Look.MyGun: return FilmShot.Gun(me, close > 1.2f ? 65f : 80f);
            case Look.TheirEyes: return Open(FilmShot.Eyes(foe, close), foe);
            case Look.MyEyes: return Open(FilmShot.Eyes(me, close, -7f), me);
            default: return witness == null ? null : close > 1f ? Open(FilmShot.Eyes(witness, close), witness) : Open(FilmShot.Face(witness, 12f), witness);
        }
    }

    static FilmShot Open(FilmShot shot, FilmActor who, FilmActor other = null) =>
        FilmActor.InView(shot.Place(0f).eye, other != null ? other.Eyes : who.Eyes, who.Root, other?.Root) ? shot : null;
}
