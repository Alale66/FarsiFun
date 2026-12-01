using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ExitConfirmationController : MonoBehaviour
{
    [SerializeField] private Button exitButton;
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;
    [SerializeField] private GameObject exitConfirmModal;
    [SerializeField] private GameObject[] hideWhileOpen;
    [SerializeField] private GameObject[] otherModals;
    private readonly Dictionary<GameObject, bool> previousStates = new Dictionary<GameObject, bool>();
    private CanvasGroup modalGroup;
    private bool isOpen;
    private bool closing;

    private void Awake()
    {
        if (exitConfirmModal == null) return;
        modalGroup = exitConfirmModal.GetComponent<CanvasGroup>();
        if (modalGroup == null) modalGroup = exitConfirmModal.AddComponent<CanvasGroup>();
        exitConfirmModal.SetActive(false);
        if (exitButton != null) exitButton.onClick.AddListener(Open);
        if (yesButton != null) yesButton.onClick.AddListener(Quit);
        if (noButton != null) noButton.onClick.AddListener(Close);
    }

    public void Open()
    {
        if (isOpen || exitConfirmModal == null) return;
        if (otherModals != null)
            foreach (GameObject modal in otherModals)
                if (modal != null && modal.activeInHierarchy) return;
        CanvasGroup pageGroup = exitButton != null ? exitButton.GetComponent<CanvasGroup>() : null;
        if (pageGroup != null && !pageGroup.interactable) return;
        isOpen = true;
        previousStates.Clear();
        if (hideWhileOpen != null)
            foreach (GameObject item in hideWhileOpen)
            {
                if (item == null || item == gameObject || transform.IsChildOf(item.transform)
                    || exitConfirmModal.transform.IsChildOf(item.transform)) continue;
                previousStates[item] = item.activeSelf;
                item.SetActive(false);
            }
        exitConfirmModal.transform.SetAsLastSibling();
        exitConfirmModal.SetActive(true);
        StartCoroutine(Fade(true));
    }

    public void Close()
    {
        if (!isOpen || closing || !modalGroup.interactable) return;
        StartCoroutine(Fade(false));
    }

    private IEnumerator Fade(bool opening)
    {
        closing = !opening;
        modalGroup.interactable = false;
        modalGroup.blocksRaycasts = true;
        float elapsed = 0f;
        while (elapsed < 0.2f)
        {
            float amount = Mathf.SmoothStep(0f, 1f, elapsed / 0.2f);
            modalGroup.alpha = opening ? amount : 1f - amount;
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        modalGroup.alpha = opening ? 1f : 0f;
        if (opening) modalGroup.interactable = true;
        else
        {
            exitConfirmModal.SetActive(false);
            RestorePage();
            isOpen = false;
            closing = false;
        }
    }

    private void RestorePage()
    {
        foreach (var state in previousStates)
            if (state.Key != null) state.Key.SetActive(state.Value);
        previousStates.Clear();
    }

    public void Quit()
    {
        if (!isOpen || closing || !modalGroup.interactable) return;
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        if (exitButton != null) exitButton.onClick.RemoveListener(Open);
        if (yesButton != null) yesButton.onClick.RemoveListener(Quit);
        if (noButton != null) noButton.onClick.RemoveListener(Close);
    }
}
