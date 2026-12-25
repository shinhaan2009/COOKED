using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 대화, 연출, 메뉴가 플레이어의 조작(이동, 조준, 시가)을 잠시 막는다. 잠근 쪽마다 따로 세므로 겹쳐 잠가도 된다.
/// 잠근 물체가 사라지면 그 잠금도 저절로 풀린다. 적의 공격은 막지 않는다.
/// </summary>
public static class PlayerControl
{
    static readonly HashSet<Object> owners = new HashSet<Object>();

    public static bool Locked
    {
        get
        {
            if (owners.Count == 0) return false;
            owners.RemoveWhere(owner => owner == null);
            return owners.Count > 0;
        }
    }

    public static void Lock(Object owner) => owners.Add(owner);

    public static void Unlock(Object owner) => owners.Remove(owner);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void UnlockAll() => owners.Clear();
}
