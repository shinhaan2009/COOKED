using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 메뉴의 한 줄. 마우스를 올리거나 키보드로 고르면 글자가 밝아지고 붓 자국이 밑에 그어진다.
/// </summary>
[RequireComponent(typeof(Button))]
public class MenuLine : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [SerializeField] Text label;
    [SerializeField] Image stroke;
    [SerializeField] Color idle = new Color(0.92f, 0.87f, 0.78f, 0.62f);
    [SerializeField] Color chosen = new Color(0.98f, 0.95f, 0.88f, 1f);

    const float DrawTime = 0.16f, EraseTime = 0.1f, Shift = 16f, StrokeExtra = 8f;

    Vector2 rest;
    float amount;
    string shown;
    bool selected;

    /// <summary>지금 골라진 줄인가.</summary>
    public bool Selected => selected;

    void Awake() => rest = label.rectTransform.anchoredPosition;

    void OnEnable()
    {
        selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        amount = selected ? 1f : 0f;
        Show();
    }

    public void OnSelect(BaseEventData data) => selected = true;

    public void OnDeselect(BaseEventData data) => selected = false;

    public void OnPointerEnter(PointerEventData data) => EventSystem.current.SetSelectedGameObject(gameObject);

    // 일시정지 중에도 움직인다
    void Update()
    {
        if (shown != label.text) Show();                    // 언어가 바뀌었다
        float target = selected ? 1f : 0f;
        if (Mathf.Approximately(amount, target)) return;
        amount = Mathf.MoveTowards(amount, target, Time.unscaledDeltaTime / (selected ? DrawTime : EraseTime));
        Show();
    }

    void Show()
    {
        float eased = 1f - (1f - amount) * (1f - amount);
        label.color = Color.Lerp(idle, chosen, eased);
        label.rectTransform.anchoredPosition = rest + Vector2.right * (Shift * eased);
        stroke.fillAmount = eased;
        if (shown == label.text) return;
        shown = label.text;
        stroke.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, label.preferredWidth + StrokeExtra);
    }
}
