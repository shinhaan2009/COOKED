using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>가까이 있는 주민이나 물건 위에 "E Talk" 같은 안내를 띄우고, E 키를 누르면 쓴다.</summary>
[DefaultExecutionOrder(100)]                                // 카메라가 움직인 뒤에 자리를 정한다
public class PromptView : MonoBehaviour
{
    const float FadeTime = 0.12f;
    const float SwitchMargin = 0.3f;                         // 두 주민 사이에서 안내가 왔다 갔다 하지 않게

    StoryScreen screen;
    Canvas canvas;
    RectTransform label;
    CanvasGroup group;
    Text words;
    Transform player;
    PlayerHealth life;
    PlayerWeapon weapon;
    Camera view;
    Interactable near;

    /// <summary>안내가 붙어 있는 대상. 없으면 null이다.</summary>
    public static Interactable Near { get; private set; }

    public void Build(StoryScreen owner)
    {
        screen = owner;
        canvas = GetComponent<Canvas>();
        label = StoryScreen.AddArea("Label", transform, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(220f, 56f));
        group = label.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        // 간판이나 밝은 땅 위에서도 읽히게 글 뒤에 붓 자국을 깐다
        Image back = StoryScreen.AddImage("Back", label, screen.DialogueBack, Vector2.zero, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
        back.rectTransform.anchorMax = Vector2.one;
        back.rectTransform.offsetMin = new Vector2(-34f, -5f);
        back.rectTransform.offsetMax = new Vector2(52f, 5f);
        var left = new Vector2(0f, 0.5f);
        Image key = StoryScreen.AddImage("Key", label, screen.Key, left, left, Vector2.zero, new Vector2(56f, 56f));
        var middle = Vector2.one * 0.5f;
        screen.AddText("Letter", key.transform, 29, screen.TextColor, TextAnchor.MiddleCenter, middle, middle, new Vector2(0f, 1f), new Vector2(56f, 56f)).text = "E";
        words = screen.AddText("Words", label, 32, screen.TextColor, TextAnchor.MiddleLeft, left, left, new Vector2(66f, 0f), new Vector2(400f, 56f));
        words.horizontalOverflow = HorizontalWrapMode.Overflow;
    }

    void LateUpdate()
    {
        if (view == null) view = Camera.main;
        if (player == null) FindPlayer();
        near = view != null && CanUse() ? Nearest() : null;
        Near = near;

        group.alpha = Mathf.MoveTowards(group.alpha, near != null ? 1f : 0f, Time.unscaledDeltaTime / FadeTime);
        if (near == null) return;

        string prompt = Language.Of(near.Prompt);
        if (words.text != prompt)
        {
            words.text = prompt;
            label.sizeDelta = new Vector2(66f + words.preferredWidth, 56f);
        }
        Vector3 spot = view.WorldToScreenPoint(near.LabelPoint);
        label.anchoredPosition = new Vector2(spot.x, spot.y) / canvas.scaleFactor;

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) near.Use(player);
    }

    void FindPlayer()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement == null) return;
        player = movement.transform;
        life = player.GetComponent<PlayerHealth>();
        weapon = player.GetComponent<PlayerWeapon>();
    }

    bool CanUse() => player != null && !PlayerControl.Locked && !screen.Box.JustClosed && Time.timeScale > 0f
        && !VillageJob.Running && (life == null || !life.IsDead) && (weapon == null || !weapon.Aiming);

    Interactable Nearest()
    {
        Interactable best = null;
        float bestDistance = float.MaxValue;
        foreach (Interactable thing in Interactable.All)
        {
            Vector3 way = thing.transform.position - player.position;
            way.y = 0f;
            float distance = way.magnitude - (thing == near ? SwitchMargin : 0f);
            if (distance > thing.Reach || distance >= bestDistance || !thing.Available) continue;
            best = thing;
            bestDistance = distance;
        }
        return best;
    }
}
