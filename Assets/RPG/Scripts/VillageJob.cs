using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 주민의 의뢰. 맡긴 주민과 대화를 마치면 의뢰 카드가 나오고, 받으면 Play가 돌아간다. 끝나면 점수로 등급과 보상을 정하고 바로 다시 할 수 있다.
/// 금 등급을 받을 때마다 난이도(Stage)와 보상이 오른다. 새 의뢰는 이 클래스를 상속해 Play만 만들면 된다.
/// </summary>
public abstract class VillageJob : MonoBehaviour
{
    public enum Rank { None, Bronze, Silver, Gold }

    [Tooltip("기록을 저장하는 이름. 바꾸면 기록이 사라진다")]
    [SerializeField] string id = "job";

    [Tooltip("일을 맡기는 주민. 대화를 마치면 의뢰를 꺼낸다")]
    [SerializeField] protected VillagerTalk giver;

    [Tooltip("의뢰 카드의 제목과 설명 (영어. 한국어는 Korean.txt)")]
    [SerializeField] string title = "Job";
    [SerializeField, TextArea] string brief = "";

    [Tooltip("이 레벨부터 맡을 수 있다")]
    [SerializeField, Min(1)] int openLevel = 1;

    [Tooltip("동, 은, 금 등급의 점수")]
    [SerializeField] Vector3Int ranks = new Vector3Int(500, 1000, 1500);

    [Tooltip("금 등급의 경험치와 돈. 은은 3분의 2, 동은 3분의 1이다")]
    [SerializeField] Vector2Int reward = new Vector2Int(45, 18);

    const float StageReward = 0.2f;                          // 난이도마다 더해지는 보상
    const float ToughRanks = 0.12f;                          // 난이도마다 오르는 등급의 점수
    const int MaxStage = 8;
    // 구경꾼이 서는 자리. 플레이어에서 옆과 앞으로 떨어진 거리 (m)
    static readonly Vector2[] Crowd = { new Vector2(-3.3f, 1.4f), new Vector2(3.3f, 1.6f), new Vector2(-3.6f, 3f), new Vector2(3.6f, 3.2f), new Vector2(-3.8f, 4.6f), new Vector2(3.8f, 4.8f) };

    /// <summary>지금 하고 있는 의뢰. 카드와 결과를 보는 동안도 들어간다. 없으면 null이다.</summary>
    public static VillageJob Current { get; private set; }
    /// <summary>의뢰의 놀이가 진행되는 중인가. 이때 주민들은 빗나간 총소리에 놀라지 않는다.</summary>
    public static bool Running { get; private set; }

    protected Transform Player { get; private set; }
    protected int Score { get; private set; }
    protected int Combo { get; set; }
    protected float TimeLeft { get; set; } = -1f;            // 0보다 작으면 시간을 재지 않는다
    protected int Stage => Mathf.Min(Growth.Stage(id), MaxStage);
    protected JobScreen Screen => JobScreen.Instance;
    /// <summary>연달아 맞힌 만큼 커지는 점수의 배수. 셋마다 오르고 5까지다.</summary>
    protected int Multiplier => Mathf.Min(1 + Combo / 3, 5);

    public Transform Giver => giver != null ? giver.transform : null;
    public bool Open => Growth.Level >= openLevel;
    protected virtual bool Finished => false;
    /// <summary>의뢰 카드에서 받아들이는 말 (영어).</summary>
    protected virtual string Accept => "Take the job";
    /// <summary>주민 위에 일감 표시를 띄울까.</summary>
    public bool Offering => Open && !Finished && Current == null;

    string goalText;
    Transform goalTarget;
    float goalHeight;
    bool quit, gathered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        Current = null;
        Running = false;
    }

    protected virtual void OnEnable()
    {
        VillagerTalk.Finished += OnTalked;
        JobScreen.Instance.Watch(this);
    }

    protected virtual void OnDisable()
    {
        VillagerTalk.Finished -= OnTalked;
        if (Current != this) return;
        Disperse();
        Current = null;
        Running = false;
        PlayerControl.Unlock(this);
    }

    void OnTalked(VillagerTalk who)
    {
        if (who == giver && Current == null && !Finished) StartCoroutine(Offer());
    }

    IEnumerator Offer()
    {
        Current = this;
        PlayerControl.Lock(this);
        Player = FindAnyObjectByType<TomatoMovement>().transform;
        if (!Open)
        {
            yield return Screen.Tell(Language.Of(title), string.Format(Language.Of("Come back at level {0}."), openLevel));
        }
        else
        {
            yield return Screen.Ask(Language.Of(title), Language.Of(brief), Facts(), Accept, "Not now");
            if (Screen.Yes) yield return Work();
        }
        PlayerControl.Unlock(this);
        Current = null;
    }

    protected virtual string Facts()
    {
        Vector2Int pay = Reward(Rank.Gold);
        string facts = string.Format(Language.Of("Up to ${0} and {1} XP"), pay.y, pay.x);
        if (Stage > 0) facts += "   " + string.Format(Language.Of("Difficulty {0}"), Stage + 1);
        if (Growth.Best(id) > 0) facts += "   " + string.Format(Language.Of("Best {0}"), Growth.Best(id));
        return facts;
    }

    /// <summary>의뢰를 받은 뒤의 전체 진행: 준비, 놀이, 결과, 다시 하기. 점수를 매기지 않는 일은 이것을 바꾼다.</summary>
    protected virtual IEnumerator Work()
    {
        (goalText, goalTarget, goalHeight) = (Objectives.Text, Objectives.Target, Objectives.Height);
        do
        {
            Score = Combo = 0;
            TimeLeft = -1f;
            quit = false;
            Objectives.Clear();
            yield return Prepare();
            yield return Screen.Countdown();

            PlayerControl.Unlock(this);
            Running = true;
            Screen.ShowStatus(Language.Of(title));
            IEnumerator play = Play();
            while (!quit && play.MoveNext())
            {
                if (TimeLeft >= 0f) TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
                Screen.SetStatus(Score, Multiplier, TimeLeft);
                if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame && !PlayerControl.Locked) quit = true;
                yield return play.Current;
            }
            Running = false;
            Screen.HideStatus();
            CleanUp();
            PlayerControl.Lock(this);
            yield return Finish();
        }
        while (Screen.Yes);
        Disperse();
        Objectives.Set(goalText, goalTarget, goalHeight);
    }

    IEnumerator Finish()
    {
        Rank rank = RankOf(Score);
        int best = Growth.Best(id);
        bool record = Score > best;
        if (record) Growth.SetBest(id, Score);
        Vector2Int pay = Reward(rank);
        if (rank == Rank.Gold) Growth.NextStage(id);
        if (pay.x > 0) Growth.Earn(pay.x, pay.y);
        yield return Screen.Result(rank, Score, Mathf.Max(best, Score), record && best > 0, NextGoal(rank));
    }

    // 다음 등급까지 얼마나 남았는지. 한 판 더 할 이유가 된다
    string NextGoal(Rank rank)
    {
        if (rank == Rank.Gold) return Language.Of("The next one is harder and pays more.");
        int need = (rank == Rank.None ? Goal(ranks.x) : rank == Rank.Bronze ? Goal(ranks.y) : Goal(ranks.z)) - Score;
        return string.Format(Language.Of(rank == Rank.None ? "{0} more for bronze" : rank == Rank.Bronze ? "{0} more for silver" : "{0} more for gold"), need);
    }

    int Goal(int score) => Mathf.RoundToInt(score * (1f + ToughRanks * Stage) / 10f) * 10;

    Rank RankOf(int score) => score >= Goal(ranks.z) ? Rank.Gold : score >= Goal(ranks.y) ? Rank.Silver : score >= Goal(ranks.x) ? Rank.Bronze : Rank.None;

    Vector2Int Reward(Rank rank)
    {
        float share = (int)rank / 3f * (1f + StageReward * Stage);
        return new Vector2Int(Mathf.RoundToInt(reward.x * share), Mathf.RoundToInt(reward.y * share));
    }

    // ---- 의뢰마다 만드는 것 ----
    /// <summary>놀이. 끝나면 돌아오고, Q를 누르면 중간에 멈춘다. yield return null로 한 프레임씩 진행한다.</summary>
    protected abstract IEnumerator Play();

    /// <summary>세기 전에 자리를 준비한다. 화면은 조작이 잠긴 상태다.</summary>
    protected virtual IEnumerator Prepare() { yield break; }

    /// <summary>Play가 만든 것을 치운다. 중간에 그만둬도 불린다.</summary>
    protected virtual void CleanUp() { }

    protected void Hit(int points, Vector3 where)
    {
        points *= Multiplier;
        Combo++;
        Score += points;
        Screen.Pop(where, "+" + points);
    }

    protected void Add(int points) => Score = Mathf.Max(0, Score + points);

    protected void BreakCombo() => Combo = 0;

    void Disperse()
    {
        if (gathered) VillagerWalk.Disperse();
        gathered = false;
    }

    /// <summary>
    /// 화면을 어둡게 하고 플레이어를 point로 옮겨 북쪽을 보게 한다. 이미 가까이 있으면 그대로 둔다.
    /// crowd면 주민들이 길 양옆으로 비켜서서 구경한다. 사선에 들어오지 않게 하는 일이기도 하다.
    /// </summary>
    protected IEnumerator Bring(Vector3 point, float near = 1.5f, bool crowd = false)
    {
        Vector3 way = point - Player.position;
        way.y = 0f;
        if (way.magnitude < near && (!crowd || gathered)) yield break;
        yield return ScreenFade.Out(0.35f);
        var controller = Player.GetComponent<CharacterController>();
        controller.enabled = false;                         // 켜져 있으면 옮긴 자리를 되돌린다
        Player.SetPositionAndRotation(new Vector3(point.x, Player.position.y + 0.05f, point.z), Quaternion.identity);
        controller.enabled = true;
        if (crowd && !gathered)
        {
            gathered = true;
            VillagerWalk.Gather(System.Array.ConvertAll(Crowd, spot => point + new Vector3(spot.x, 0f, spot.y)), Player);
        }
        yield return new WaitForSeconds(0.9f);              // 카메라가 따라올 시간
        yield return ScreenFade.In(0.35f);
    }
}
