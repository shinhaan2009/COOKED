using System;
using UnityEngine;

/// <summary>한 컷의 구도. 인물이 움직여도 따라가도록 자리를 매 프레임 계산한다.</summary>
public class FilmShot
{
    /// <summary>카메라의 자리와 바라볼 곳. 컷이 시작된 뒤 지난 시간(초)을 받는다.</summary>
    public readonly Func<float, (Vector3 eye, Vector3 look)> Place;
    public readonly float View;

    public FilmShot(float view, Func<float, (Vector3 eye, Vector3 look)> place)
    {
        View = view;
        Place = place;
    }

    // 눈만 가득 채우는 컷의 거리와 화각. 거리를 두고 좁게 찍어 모자와 코가 일그러지지 않게 한다
    const float Frame = 0.75f;                               // 위아래 띠를 뺀 화면 높이의 비율
    const float EyesFrom = 1.9f, EyesView = 11f;

    static Vector3 Turn(Vector3 way, float degrees) => Quaternion.AngleAxis(degrees, Vector3.up) * way;

    /// <summary>눈의 익스트림 클로즈업. close가 클수록 더 좁게 찍는다. 아래에 대화창이 있으면 low로 눈을 위로 보낸다.</summary>
    public static FilmShot Eyes(FilmActor who, float close = 1f, float side = 7f, float low = 0f) => new FilmShot(EyesView / close, age =>
    {
        Vector3 eyes = who.Eyes;
        return (eyes + Turn(who.Forward, side) * (EyesFrom - 0.012f * Mathf.Min(age, 10f)) + Vector3.down * 0.05f, eyes + Vector3.down * low);
    });

    /// <summary>가슴 위. 아래에 대화창이 들어올 때는 low를 올려 얼굴을 위로 보낸다.</summary>
    public static FilmShot Face(FilmActor who, float side, float low = 0f, float distance = 2.6f) => new FilmShot(24f, age =>
    {
        Vector3 eyes = who.Eyes;
        return (eyes + Turn(who.Forward, side) * (distance - 0.02f * Mathf.Min(age, 12f)) + Vector3.down * 0.12f, eyes + Vector3.down * (0.08f + low));
    });

    /// <summary>총을 든 손.</summary>
    public static FilmShot Gun(FilmActor who, float side) => new FilmShot(24f, age =>
    {
        Vector3 hand = who.Hand;
        return (hand + Turn(who.Forward, side) * 1.15f + Vector3.down * 0.06f, hand + who.Forward * 0.05f);
    });

    /// <summary>땅에 붙은 카메라. 앞사람의 부츠 너머로 상대를 본다.</summary>
    public static FilmShot PastBoots(FilmActor near, FilmActor far) => new FilmShot(40f, age =>
    {
        Vector3 way = Flat(far.Root.position - near.Root.position), side = Vector3.Cross(Vector3.up, way);
        Vector3 floor = near.Root.position;
        return (floor - way * 1.35f + side * 0.12f + Vector3.up * 0.2f, Vector3.Lerp(far.Middle, floor + Vector3.up * 0.4f, 0.2f));
    });

    /// <summary>걸어오는 부츠. 카메라는 땅에 놓여 있고 발이 다가온다.</summary>
    public static FilmShot Boots(FilmActor who, float side, float distance = 2.6f, float view = 20f)
    {
        Vector3 eye = who.Root.position + Turn(who.Forward, side) * distance + Vector3.up * 0.13f;
        return new FilmShot(view, age => (eye, who.Boots + Vector3.up * 0.1f));
    }

    /// <summary>한자리에서 망원으로 바라본다.</summary>
    public static FilmShot From(Vector3 eye, Func<Vector3> look, float view, Vector3 drift = default) =>
        new FilmShot(view, age => (eye + drift * age, look()));

    /// <summary>두 사람을 옆에서 멀리 놓고 본다. 막히지 않은 쪽을 고르고, 없으면 null. 아래에 대화창이 있으면 low로 두 사람을 위로 보낸다.</summary>
    public static FilmShot Wide(FilmActor one, FilmActor other, float low = 0f)
    {
        Vector3 between = other.Root.position - one.Root.position, middle = (one.Root.position + other.Root.position) * 0.5f;
        Vector3 way = Flat(between), side = Vector3.Cross(Vector3.up, way);
        float length = between.magnitude;
        foreach (float back in new[] { length * 0.75f + 4f, length * 0.55f + 2.6f })
            foreach (float angle in new[] { 0f, 180f, 28f, -28f, 152f, -152f, 55f, -55f, 125f, -125f })
            {
                Vector3 eye = middle + Turn(side, angle) * back + Vector3.up * 0.55f;
                if (!one.SeenFrom(eye, other.Root) || !other.SeenFrom(eye, one.Root) || !Open(eye, one, other)) continue;
                // 두 사람이 몸까지 다 들어오게, 눈에 보이는 각도의 한가운데를 바라본다
                Vector3 a = one.Root.position - eye, b = other.Root.position - eye;
                a.y = b.y = 0f;
                float nearest = Mathf.Min(a.magnitude, b.magnitude);
                float wide = Vector3.Angle(a, b) + 2f * Mathf.Atan(1.15f / nearest) * Mathf.Rad2Deg;
                float tall = 2f * Mathf.Atan(1.25f / nearest) * Mathf.Rad2Deg / Frame;
                float view = Mathf.Clamp(Mathf.Max(Camera.HorizontalToVerticalFieldOfView(wide, 16f / 9f), tall), 12f, 46f);
                Vector3 look = eye + (a.normalized + b.normalized).normalized * nearest;
                look.y = middle.y + 0.95f - low;
                return From(eye, () => look, view);
            }
        return null;
    }

    // 울타리나 기둥 사이로 들여다보는 구도를 거른다. 두 사람 사이를 위아래로 훑어 본다
    static bool Open(Vector3 eye, FilmActor one, FilmActor other)
    {
        for (int step = 0; step <= 4; step++)
        {
            Vector3 foot = Vector3.Lerp(one.Root.position, other.Root.position, step * 0.25f);
            for (float height = 0.35f; height < 1.6f; height += 0.4f)
                if (!FilmActor.Clear(eye, foot + Vector3.up * height, one.Root, other.Root)) return false;
        }
        return true;
    }

    static Vector3 Flat(Vector3 way) => Vector3.ProjectOnPlane(way, Vector3.up).normalized;
}
