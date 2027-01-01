using System.Collections;
using UnityEngine;

/// <summary>
/// 대화를 영화처럼 나눠 찍는다. 처음 만난 주민은 화면을 멈춰 이름을 보여 주고,
/// 대사마다 두 사람이 함께 나오는 화면, 말하는 얼굴, 듣는 사람의 눈을 오간다. 벽에 가리는 구도는 쓰지 않는다.
/// </summary>
public class FilmTalk : MonoBehaviour
{
    const float BeforeCard = 0.55f, CardTime = 1.7f;
    const float LongLine = 2.6f;                             // 이보다 오래 말하면 중간에 듣는 쪽을 보여 준다 (초)
    const float FaceLow = 0.16f, EyesLow = 0.035f;           // 대화창에 가리지 않게 얼굴을 위로 보내는 정도 (m)
    static readonly float[] Sides = { 26f, 44f, 60f, -26f, -44f };

    WesternFilm film;
    FilmCard card;
    FilmActor other;
    PlayerStats stats;
    int count;
    float reactAt;
    FilmActor listener;

    void Awake()
    {
        film = GetComponent<WesternFilm>();
        card = GetComponent<FilmCard>();
    }

    void OnEnable()
    {
        VillagerTalk.Introduction = Introduce;
        VillagerTalk.Started += Begin;
        VillagerTalk.Finished += End;
        Dialogue.LineStarted += OnLine;
    }

    void OnDisable()
    {
        VillagerTalk.Introduction = null;
        VillagerTalk.Started -= Begin;
        VillagerTalk.Finished -= End;
        Dialogue.LineStarted -= OnLine;
    }

    void Begin(VillagerTalk who)
    {
        other = new FilmActor(who.transform);
        if (!other.Whole || !film.Outdoors) other = null;
        stats = film.Player.Root.GetComponent<PlayerStats>();
        count = 0;
        listener = null;
    }

    void End(VillagerTalk who)
    {
        other = null;
        listener = null;
        film.Release(this);
    }

    IEnumerator Introduce(VillagerTalk who, string name)
    {
        if (other == null || name == "") yield break;
        FilmShot shot = Face(other, 0.08f, 2.4f);
        if (shot == null || !film.Cut(this, WesternFilm.Rank.Card, shot)) yield break;
        // 말을 걸면 주인공이 옆으로 비켜서므로, 그 몸에 가리면 자리를 옮긴다
        for (float left = BeforeCard; left > 0f; left -= Time.deltaTime)
        {
            if (!Sees(shot, other) && (shot = Face(other, 0.08f, 2.4f)) != null) film.Cut(this, WesternFilm.Rank.Card, shot);
            if (shot == null) break;
            yield return null;
        }
        if (shot == null)
        {
            film.Release(this);
            yield break;
        }
        yield return card.StartCoroutine(card.Show(name, CardTime));
        film.Release(this);
    }

    void OnLine(DialogueLine line)
    {
        if (other == null) return;
        FilmActor speaker = line.Speaker == "" ? null : line.SaidBy(stats) ? film.Player : other;
        listener = null;
        // 첫 줄과 세 줄마다 두 사람을 함께 보여 줘, 서로 어디에 서 있는지 잊지 않게 한다
        bool together = speaker == null || count++ % 3 == 0;
        FilmShot shot = together ? speaker == null ? null : FilmShot.Wide(film.Player, other, 0.3f) : line.Mood == TomatoFace.Expression.Angry || line.Mood == TomatoFace.Expression.Surprised ? Eyes(speaker) : Face(speaker, FaceLow, 2.5f);
        if (shot == null) film.Release(this);
        else film.Cut(this, WesternFilm.Rank.Talk, shot);
        if (speaker == null || line.Seconds < LongLine) return;
        listener = speaker == other ? film.Player : other;
        reactAt = Time.time + line.Seconds * 0.6f;
    }

    void Update()
    {
        if (listener == null || Time.time < reactAt) return;
        FilmShot shot = Eyes(listener);
        listener = null;
        if (shot != null) film.Cut(this, WesternFilm.Rank.Talk, shot);
    }

    FilmShot Face(FilmActor who, float low, float distance)
    {
        // 늘 게임 카메라가 있는 쪽에서 찍는다. 두 사람을 잇는 선을 넘어가면 왼쪽과 오른쪽이 뒤바뀐다
        float near = Vector3.SignedAngle(who.Forward, film.UsualEye - who.Root.position, Vector3.up) < 0f ? -1f : 1f;
        foreach (float from in new[] { distance, distance * 0.75f })
            foreach (float side in Sides)
            {
                FilmShot shot = FilmShot.Face(who, side * near, low, from);
                if (Sees(shot, who)) return shot;
            }
        return null;
    }

    static bool Sees(FilmShot shot, FilmActor who) => FilmActor.InView(shot.Place(0f).eye, who.Eyes, who.Root);

    static FilmShot Eyes(FilmActor who)
    {
        FilmShot shot = FilmShot.Eyes(who, 0.85f, 6f, EyesLow);
        return Sees(shot, who) ? shot : null;
    }
}
