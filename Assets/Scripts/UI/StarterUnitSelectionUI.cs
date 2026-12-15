using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 새 게임(런) 첫 시작 시 기본 지급 유닛(커터) 외에
/// 아폴로와 가디언 중 1명을 추가로 선택해 파티에 영입할 수 있는 세로 카드형 선택 UI.
/// </summary>
public class StarterUnitSelectionUI : MonoBehaviour
{
    private const string MainMenuSceneName = "Mainmenu";
    private const string ApolloResourcePath = "Unit/Apollo";
    private const string GuardianResourcePath = "Unit/Guardian";

    private const string TitleLocalizationKey = "StarterSelectTitle";
    private const string ApolloNameLocalizationKey = "StarterApolloName";
    private const string GuardianNameLocalizationKey = "StarterGuardianName";

    private static StarterUnitSelectionUI _runner;

    private Coroutine _waitAndShowRoutine;
    private GameObject _modalRoot;
    private TMP_Text _titleText;
    private TMP_Text _apolloNameText;
    private TMP_Text _guardianNameText;
    private bool _isShowing;
    private bool _isResolved;
    private bool _isLocaleSubscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_runner != null)
            return;

        GameObject host = new GameObject(nameof(StarterUnitSelectionUI));
        DontDestroyOnLoad(host);
        _runner = host.AddComponent<StarterUnitSelectionUI>();
    }

    private void Awake()
    {
        if (_runner != null && _runner != this)
        {
            Destroy(gameObject);
            return;
        }

        _runner = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        TryScheduleForScene(SceneManager.GetActiveScene());
    }

    private void OnDestroy()
    {
        if (_runner == this)
            _runner = null;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnsubscribeLocaleChanged();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CleanupModal();
        TryScheduleForScene(scene);
    }

    private void TryScheduleForScene(Scene scene)
    {
        if (_waitAndShowRoutine != null)
        {
            StopCoroutine(_waitAndShowRoutine);
            _waitAndShowRoutine = null;
        }

        if (!scene.IsValid() || string.Equals(scene.name, MainMenuSceneName, StringComparison.OrdinalIgnoreCase))
            return;

        if (Save.HasSelectedStarterBonus())
            return;

        _waitAndShowRoutine = StartCoroutine(WaitAndShowRoutine());
    }

    private IEnumerator WaitAndShowRoutine()
    {
        // Save.LoadAfterSceneInitialization(2프레임 지연)와 PartyManager.Start() 완료 대기
        for (int i = 0; i < 4; i++)
            yield return null;

        float elapsed = 0f;
        while (PartyManager.instance == null && elapsed < 5f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!CanOfferStarterChoice())
        {
            _waitAndShowRoutine = null;
            yield break;
        }

        // 인트로 Story 선택/재생 UI 또는 DialogueManager가 열려 있으면 종료될 때까지 대기
        while (IsIntroStoryOrDialogueActive())
            yield return null;

        // Story 선택 직후 한 프레임 여유 확인
        yield return null;
        while (IsIntroStoryOrDialogueActive())
            yield return null;

        if (!CanOfferStarterChoice())
        {
            _waitAndShowRoutine = null;
            yield break;
        }

        BuildAndShowModal();
        _waitAndShowRoutine = null;
    }

    private static bool CanOfferStarterChoice()
    {
        if (Save.HasSelectedStarterBonus())
            return false;

        PartyManager party = PartyManager.instance;
        if (party == null || party.partySlots == null || party.partySlots.Length == 0)
            return false;

        // 기본 캐릭터가 아직 준비되지 않았으면 대기
        if (party.partySlots[0] == null)
            return false;

        // 이미 아폴로나 가디언이 있거나 파티가 가득 찼으면 선택 UI를 띄우지 않음
        if (party.IsPartyFull() || HasStarterCandidateInParty(party))
        {
            Save.MarkStarterBonusSelected();
            return false;
        }

        return true;
    }

    private static bool HasStarterCandidateInParty(PartyManager party)
    {
        for (int i = 0; i < party.partySlots.Length; i++)
        {
            Unit unit = party.partySlots[i];
            if (unit == null)
                continue;

            string baseName = unit.name.Replace("(Clone)", "").Trim();
            if (string.Equals(baseName, "Apollo", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(baseName, "Guardian", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsIntroStoryOrDialogueActive()
    {
        if (DialogueManager.instance != null &&
            DialogueManager.instance.dialoguePanel != null &&
            DialogueManager.instance.dialoguePanel.activeInHierarchy)
        {
            return true;
        }

        Story activeStory = FindAnyObjectByType<Story>();
        if (activeStory != null && activeStory.gameObject.activeInHierarchy)
            return true;

        return false;
    }

    private void BuildAndShowModal()
    {
        if (_isShowing)
            return;

        Unit apolloPrefab = Resources.Load<Unit>(ApolloResourcePath);
        Unit guardianPrefab = Resources.Load<Unit>(GuardianResourcePath);
        if (apolloPrefab == null || guardianPrefab == null)
        {
            Debug.LogWarning("[StarterUnitSelectionUI] Apollo 또는 Guardian 프리팹을 Resources에서 찾지 못했습니다.");
            return;
        }

        _isShowing = true;
        _isResolved = false;

        TMP_FontAsset fontAsset = ResolveUIFontAsset();

        _modalRoot = new GameObject("StarterUnitSelectionCanvas");
        Canvas canvas = _modalRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 160;

        CanvasScaler scaler = _modalRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        _modalRoot.AddComponent<GraphicRaycaster>();

        GameObject backdrop = CreateUIObject("Backdrop", _modalRoot.transform);
        RectTransform backdropRect = backdrop.GetComponent<RectTransform>();
        StretchFill(backdropRect);
        Image backdropImage = backdrop.AddComponent<Image>();
        backdropImage.color = new Color(0.03f, 0.04f, 0.07f, 0.80f);
        backdropImage.raycastTarget = true;

        _titleText = CreateTMPText("TitleText", _modalRoot.transform, fontAsset, 44f, new Color(0.95f, 0.96f, 0.99f, 1f));
        RectTransform titleRect = _titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(1000f, 80f);
        titleRect.anchoredPosition = new Vector2(0f, 345f);

        _apolloNameText = CreateCharacterCard(
            "ApolloChoiceCard",
            _modalRoot.transform,
            new Vector2(-230f, -30f),
            ResolveUnitSprite(apolloPrefab),
            fontAsset,
            () => OnSelectStarterUnit(apolloPrefab));

        _guardianNameText = CreateCharacterCard(
            "GuardianChoiceCard",
            _modalRoot.transform,
            new Vector2(230f, -30f),
            ResolveUnitSprite(guardianPrefab),
            fontAsset,
            () => OnSelectStarterUnit(guardianPrefab));

        SubscribeLocaleChanged();
        RefreshLocalizedTexts();
    }

    private TMP_Text CreateCharacterCard(
        string objectName,
        Transform parent,
        Vector2 anchoredPosition,
        Sprite unitSprite,
        TMP_FontAsset fontAsset,
        Action onClick)
    {
        GameObject cardObj = CreateUIObject(objectName, parent);
        RectTransform cardRect = cardObj.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(360f, 560f);
        cardRect.anchoredPosition = anchoredPosition;

        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.color = new Color(0.13f, 0.16f, 0.22f, 0.97f);

        Outline outline = cardObj.AddComponent<Outline>();
        outline.effectColor = new Color(0.72f, 0.80f, 0.92f, 0.85f);
        outline.effectDistance = new Vector2(3f, -3f);

        Button button = cardObj.AddComponent<Button>();
        button.targetGraphic = cardBg;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.12f, 1.16f, 1.24f, 1f);
        colors.pressedColor = new Color(0.85f, 0.90f, 0.98f, 1f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        button.onClick.AddListener(() => onClick?.Invoke());

        // 상단: 캐릭터 이름
        TMP_Text nameText = CreateTMPText("NameText", cardObj.transform, fontAsset, 36f, new Color(0.95f, 0.97f, 1f, 1f));
        RectTransform nameRect = nameText.rectTransform;
        nameRect.anchorMin = new Vector2(0.06f, 0.80f);
        nameRect.anchorMax = new Vector2(0.94f, 0.96f);
        nameRect.offsetMin = Vector2.zero;
        nameRect.offsetMax = Vector2.zero;

        // 이름과 스프라이트 사이 구분선
        GameObject dividerObj = CreateUIObject("Divider", cardObj.transform);
        RectTransform dividerRect = dividerObj.GetComponent<RectTransform>();
        dividerRect.anchorMin = new Vector2(0.10f, 0.78f);
        dividerRect.anchorMax = new Vector2(0.90f, 0.78f);
        dividerRect.sizeDelta = new Vector2(0f, 2f);
        dividerRect.anchoredPosition = Vector2.zero;
        Image dividerImg = dividerObj.AddComponent<Image>();
        dividerImg.color = new Color(0.65f, 0.74f, 0.86f, 0.45f);
        dividerImg.raycastTarget = false;

        // 하단: 캐릭터 스프라이트
        GameObject portraitContainer = CreateUIObject("PortraitContainer", cardObj.transform);
        RectTransform containerRect = portraitContainer.GetComponent<RectTransform>();
        containerRect.anchorMin = new Vector2(0.08f, 0.06f);
        containerRect.anchorMax = new Vector2(0.92f, 0.74f);
        containerRect.offsetMin = Vector2.zero;
        containerRect.offsetMax = Vector2.zero;

        Image portraitImage = portraitContainer.AddComponent<Image>();
        portraitImage.sprite = unitSprite;
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;
        portraitImage.color = unitSprite != null ? Color.white : new Color(1f, 1f, 1f, 0f);

        return nameText;
    }

    private void OnSelectStarterUnit(Unit chosenPrefab)
    {
        if (_isResolved)
            return;

        _isResolved = true;

        if (chosenPrefab != null && PartyManager.instance != null)
            PartyManager.instance.Add(chosenPrefab);

        Save.MarkStarterBonusSelected();
        CleanupModal();
    }

    private void RefreshLocalizedTexts()
    {
        if (_titleText != null)
            _titleText.text = LocalizationManager.GetLocalizedString(TitleLocalizationKey);

        if (_apolloNameText != null)
            _apolloNameText.text = LocalizationManager.GetLocalizedString(ApolloNameLocalizationKey);

        if (_guardianNameText != null)
            _guardianNameText.text = LocalizationManager.GetLocalizedString(GuardianNameLocalizationKey);
    }

    private void HandleSelectedLocaleChanged(Locale _)
    {
        RefreshLocalizedTexts();
    }

    private void SubscribeLocaleChanged()
    {
        if (_isLocaleSubscribed)
            return;

        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        _isLocaleSubscribed = true;
    }

    private void UnsubscribeLocaleChanged()
    {
        if (!_isLocaleSubscribed)
            return;

        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
        _isLocaleSubscribed = false;
    }

    private void CleanupModal()
    {
        UnsubscribeLocaleChanged();
        _isShowing = false;
        _titleText = null;
        _apolloNameText = null;
        _guardianNameText = null;

        if (_modalRoot != null)
        {
            Destroy(_modalRoot);
            _modalRoot = null;
        }
    }

    private static Sprite ResolveUnitSprite(Unit unitPrefab)
    {
        if (unitPrefab == null)
            return null;

        if (unitPrefab is PlayerUnit playerUnit && playerUnit.normal != null)
            return playerUnit.normal;

        SpriteRenderer rootRenderer = unitPrefab.GetComponent<SpriteRenderer>();
        if (rootRenderer != null && rootRenderer.sprite != null)
            return rootRenderer.sprite;

        SpriteRenderer childRenderer = unitPrefab.GetComponentInChildren<SpriteRenderer>(true);
        return childRenderer != null ? childRenderer.sprite : null;
    }

    private static TMP_FontAsset ResolveUIFontAsset()
    {
        if (DialogueManager.instance != null &&
            DialogueManager.instance.dialogueText != null &&
            DialogueManager.instance.dialogueText.font != null)
        {
            return DialogueManager.instance.dialogueText.font;
        }

        TMP_Text[] texts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font != null)
                return texts[i].font;
        }

        return TMP_Settings.defaultFontAsset;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static TMP_Text CreateTMPText(string name, Transform parent, TMP_FontAsset fontAsset, float fontSize, Color color)
    {
        GameObject obj = CreateUIObject(name, parent);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (fontAsset != null)
            tmp.font = fontAsset;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Normal;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void StretchFill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
