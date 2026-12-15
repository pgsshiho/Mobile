using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;

public class Story : MonoBehaviour
{
    public bool isfirst = true;

    [Header("Story UI")]
    [Tooltip("'스토리를 본다'를 선택했을 때 활성화할 UI 오브젝트")]
    [SerializeField] private GameObject storyUI;

    [Tooltip("스토리 대사(storyDialogueKeys)의 번역 텍스트를 표시할 TMP_Text")]
    [SerializeField] private TMP_Text storyText;

    [Tooltip("체크 시 storyDialogueKeys의 모든 키를 줄바꿈으로 합쳐 한 번에 표시합니다. 해제하면 NextStoryPage()로 한 줄씩 넘깁니다.")]
    [SerializeField] private bool showAllKeysAtOnce = true;

    [Tooltip("StoryUI가 꺼질 때 페이드 아웃되는 시간(초)")]
    [Min(0f)]
    [SerializeField] private float fadeOutDuration = 0.5f;

    [Header("State Persistence")]
    [Tooltip("체크하면 세이브 슬롯(SaveData)에 시청/스킵 여부를 저장해 재실행 후에도 본 상태를 유지합니다.")]
    [SerializeField] private bool persistInSave = false;

    [Tooltip("세이브 저장 시 사용할 스토리 식별 키")]
    [SerializeField] private string storyId = "IntroStory";

    [Header("Localization Keys")]
    [Tooltip("선택지를 표시할 때 함께 보여줄 안내 문구의 로컬라이제이션 키")]
    [SerializeField] private string promptKey = "StoryPrompt";

    [Tooltip("'스토리를 본다' 선택지의 로컬라이제이션 키")]
    [SerializeField] private string watchStoryKey = "StoryWatch";

    [Tooltip("'스토리를 스킵한다' 선택지의 로컬라이제이션 키")]
    [SerializeField] private string skipStoryKey = "StorySkip";

    [Header("Story Playback")]
    [Tooltip("스토리를 본다 선택 시 출력할 대사 로컬라이제이션 키 목록")]
    [SerializeField] private string[] storyDialogueKeys;

    [Tooltip("스토리를 본다 선택 시 실행할 이벤트 (선택 사항)")]
    [SerializeField] private UnityEvent onWatchStory;

    private int currentStoryPage;
    private int watchingDialogueId = -1;
    private bool isClosing;
    private CanvasGroup storyCanvasGroup;

    private IEnumerator Start()
    {
        if (persistInSave && Save.HasWatchedStory(storyId))
        {
            isfirst = false;
        }

        if (!isfirst)
        {
            DeactivateImmediately();
            yield break;
        }

        if (!LocalizationSettings.InitializationOperation.IsDone)
            yield return LocalizationSettings.InitializationOperation;

        if (LocalizationSettings.StringDatabase.GetTable("En") == null)
            yield return LocalizationSettings.StringDatabase.GetTableAsync("En");

        if (DialogueManager.instance == null)
        {
            Debug.LogWarning("[Story] DialogueManager를 찾을 수 없습니다.");
            yield break;
        }

        ShowStoryChoices();
    }

    public void ShowStoryChoices()
    {
        if (DialogueManager.instance == null)
            return;

        string promptText = LocalizationManager.GetLocalizedString(promptKey);

        DialogueChoice watchChoice = new DialogueChoice
        {
            text = LocalizationManager.GetLocalizedString(watchStoryKey),
            onSelected = CreateWatchStoryEvent()
        };

        DialogueChoice skipChoice = new DialogueChoice
        {
            text = LocalizationManager.GetLocalizedString(skipStoryKey),
            onSelected = CreateSkipStoryEvent()
        };

        DialogueManager.instance.ShowMessageWithChoices(
            promptText,
            new[] { watchChoice, skipChoice }
        );
    }

    /// <summary>
    /// 스토리 UI를 닫고 스토리를 다 본 상태(UI 및 이 오브젝트 비활성화)로 전환합니다.
    /// 스토리 UI의 닫기/완료 버튼에 연결해 사용할 수 있습니다.
    /// </summary>
    public void CompleteStory()
    {
        if (isClosing)
            return;

        UnsubscribeDialogueClosed();
        MarkStoryWatchedState();
        ReturnToWatchedState();
    }

    /// <summary>
    /// 페이지별 표시 모드(showAllKeysAtOnce == false)에서 다음 스토리 키로 넘깁니다.
    /// 마지막 키 이후 호출 시 CompleteStory()를 호출해 스토리 UI를 닫습니다.
    /// </summary>
    public void NextStoryPage()
    {
        if (storyText == null || storyDialogueKeys == null || storyDialogueKeys.Length == 0)
        {
            CompleteStory();
            return;
        }

        if (showAllKeysAtOnce)
        {
            CompleteStory();
            return;
        }

        currentStoryPage++;
        Debug.Log($"[Story] 현재 스토리 페이지: {currentStoryPage}, 총 페이지 {storyDialogueKeys.Length}");
        if (currentStoryPage >= storyDialogueKeys.Length)
        {
            CompleteStory();
            return;
        }

        ApplyStoryText(LocalizationManager.GetLocalizedString(storyDialogueKeys[currentStoryPage]));
    }

    private UnityEvent CreateWatchStoryEvent()
    {
        UnityEvent evt = new UnityEvent();
        evt.AddListener(HandleWatchStory);
        return evt;
    }

    private UnityEvent CreateSkipStoryEvent()
    {
        UnityEvent evt = new UnityEvent();
        evt.AddListener(HandleSkipStory);
        return evt;
    }

    private void HandleWatchStory()
    {
        MarkStoryWatchedState();
        isClosing = false;
        watchingDialogueId = -1;
        UnsubscribeDialogueClosed();

        if (storyUI != null)
        {
            CanvasGroup cg = EnsureStoryCanvasGroup();
            if (cg != null)
            {
                cg.DOKill();
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
            storyUI.SetActive(true);
        }

        int startIdBeforeWatch = DialogueManager.instance != null
            ? DialogueManager.instance.ActiveDialogueStartId
            : -1;

        onWatchStory?.Invoke();

        if (storyDialogueKeys != null && storyDialogueKeys.Length > 0)
        {
            if (storyText != null)
            {
                DisplayStoryKeysInText();
            }
            else if (DialogueManager.instance != null)
            {
                DialogueManager.instance.StartDialogue(storyDialogueKeys);
            }
        }

        if (DialogueManager.instance != null &&
            DialogueManager.instance.ActiveDialogueStartId != startIdBeforeWatch)
        {
            watchingDialogueId = DialogueManager.instance.ActiveDialogueStartId;
            DialogueManager.OnDialogueClosed += HandleDialogueClosed;
        }
    }

    private void DisplayStoryKeysInText()
    {
        if (storyText == null || storyDialogueKeys == null || storyDialogueKeys.Length == 0)
            return;

        if (showAllKeysAtOnce)
        {
            List<string> lines = new List<string>(storyDialogueKeys.Length);
            for (int i = 0; i < storyDialogueKeys.Length; i++)
            {
                string key = storyDialogueKeys[i];
                if (string.IsNullOrEmpty(key))
                    continue;

                string localized = LocalizationManager.GetLocalizedString(key);
                if (!string.IsNullOrEmpty(localized))
                    lines.Add(localized);
            }

            ApplyStoryText(string.Join("\n", lines));
            return;
        }

        currentStoryPage = 0;
        ApplyStoryText(LocalizationManager.GetLocalizedString(storyDialogueKeys[0]));
    }

    private void ApplyStoryText(string localizedText)
    {
        if (storyText == null)
            return;

        LocalizeStringEvent locEvent = storyText.GetComponent<LocalizeStringEvent>();
        if (locEvent != null)
        {
            locEvent.enabled = false;
        }

        storyText.text = localizedText;
    }

    private void HandleSkipStory()
    {
        // 스킵 시 별도 이벤트 없이 이미 본 상태(스토리 UI 및 현재 오브젝트 비활성화)로 돌아간다.
        Debug.Log("[Story] 스토리를 스킵했습니다.");
        UnsubscribeDialogueClosed();
        MarkStoryWatchedState();
        ReturnToWatchedState();
    }

    private void HandleDialogueClosed(int closedDialogueId)
    {
        if (closedDialogueId != watchingDialogueId)
            return;

        watchingDialogueId = -1;
        CompleteStory();
    }

    private void UnsubscribeDialogueClosed()
    {
        DialogueManager.OnDialogueClosed -= HandleDialogueClosed;
    }

    private void OnDisable()
    {
        UnsubscribeDialogueClosed();
    }

    private void OnDestroy()
    {
        UnsubscribeDialogueClosed();
        if (storyCanvasGroup != null)
            storyCanvasGroup.DOKill();
    }

    private CanvasGroup EnsureStoryCanvasGroup()
    {
        if (storyUI == null)
            return null;

        if (storyCanvasGroup == null)
            storyCanvasGroup = storyUI.GetComponent<CanvasGroup>();

        if (storyCanvasGroup == null)
            storyCanvasGroup = storyUI.AddComponent<CanvasGroup>();

        return storyCanvasGroup;
    }

    private void MarkStoryWatchedState()
    {
        isfirst = false;

        if (persistInSave && !string.IsNullOrEmpty(storyId))
        {
            Save.MarkStoryWatched(storyId);
        }
    }

    private void ReturnToWatchedState()
    {
        if (storyUI != null && storyUI.activeInHierarchy && fadeOutDuration > 0f)
        {
            if (isClosing)
                return;

            CanvasGroup cg = EnsureStoryCanvasGroup();
            if (cg != null)
            {
                isClosing = true;
                cg.DOKill();
                cg.interactable = false;
                cg.blocksRaycasts = false;
                cg.DOFade(0f, fadeOutDuration)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .OnComplete(() =>
                    {
                        isClosing = false;
                        if (cg != null)
                        {
                            cg.alpha = 1f;
                            cg.interactable = true;
                            cg.blocksRaycasts = true;
                        }
                        DeactivateImmediately();
                    });
                return;
            }
        }

        DeactivateImmediately();
    }

    private void DeactivateImmediately()
    {
        if (storyUI != null)
        {
            storyUI.SetActive(false);
        }

        if (this != null && gameObject != null)
        {
            gameObject.SetActive(false);
        }
    }
}
