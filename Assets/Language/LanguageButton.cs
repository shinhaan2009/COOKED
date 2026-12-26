using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>시작 화면의 언어 버튼. 두 언어를 나란히 보여 주고 지금 언어를 밝게 칠한다. 고르면 밑에 붓 자국이 그어지고, 누르면 언어가 바뀐다.</summary>
[RequireComponent(typeof(Button))]
public class LanguageButton : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [SerializeField] Text english, korean;
    [SerializeField] Image stroke;
    [Tooltip("지금 언어의 색")]
    [SerializeField] Color current = new Color(0.98f, 0.95f, 0.88f, 1f);
    [Tooltip("다른 언어의 색")]
    [SerializeField] Color other = new Color(0.92f, 0.87f, 0.78f, 0.55f);

    const float DrawTime = 0.16f, EraseTime = 0.1f;

    bool selected;

    void OnEnable()
    {
        selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        stroke.fillAmount = selected ? 1f : 0f;
        Language.Changed += Show;
        Show();
    }

    void OnDisable() => Language.Changed -= Show;

    /// <summary>다른 언어로 바꾼다. 버튼의 On Click이 부른다.</summary>
    public void Switch()
    {
        if (!SceneTravel.Traveling) Language.Korean = !Language.Korean;
    }

    public void OnSelect(BaseEventData data) => selected = true;

    public void OnDeselect(BaseEventData data) => selected = false;

    public void OnPointerEnter(PointerEventData data) => EventSystem.current.SetSelectedGameObject(gameObject);

    void Update() =>
        stroke.fillAmount = Mathf.MoveTowards(stroke.fillAmount, selected ? 1f : 0f, Time.unscaledDeltaTime / (selected ? DrawTime : EraseTime));

    void Show()
    {
        english.color = Language.Korean ? other : current;
        korean.color = Language.Korean ? current : other;
    }
}
