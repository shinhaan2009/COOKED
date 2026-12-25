using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 시작 메뉴와 일시정지 메뉴가 함께 쓰는 부분: 첫 쪽과 조작 안내 쪽, 키보드 선택, 끝내기.
/// </summary>
public abstract class MenuPages : MonoBehaviour
{
    [SerializeField] GameObject main;
    [SerializeField] GameObject controls;
    [SerializeField] GameObject firstItem;
    [SerializeField] GameObject controlsItem;
    [SerializeField] GameObject backItem;

    protected bool OnControls => controls.activeSelf;

    protected static bool EscapePressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

    public void ShowControls() => Show(true, backItem);

    public void HideControls() => Show(false, controlsItem);

    protected void ShowFirst() => Show(false, firstItem);

    void Show(bool help, GameObject item)
    {
        main.SetActive(!help);
        controls.SetActive(help);
        EventSystem.current.SetSelectedGameObject(item);
    }

    // 빈 곳을 클릭하면 선택이 사라져 키보드로 고를 수 없게 되므로 되돌린다
    protected void KeepSelection()
    {
        if (EventSystem.current.currentSelectedGameObject == null)
            EventSystem.current.SetSelectedGameObject(OnControls ? backItem : firstItem);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
