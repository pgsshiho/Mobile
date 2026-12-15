using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public class MainmenuManager : MonoBehaviour
{
    public TextMeshProUGUI Savefile1Chapter;
    public TextMeshProUGUI Savefile2Chapter;
    public TextMeshProUGUI Savefile3Chapter;
    public AudioClip StartSFX;

    [Header("Difficulty UI (Optional - 비워두면 자동 생성)")]
    [SerializeField] private GameObject difficultyPanel;
    [SerializeField] private TMP_Text difficultyTitleText;
    [SerializeField] private Button apocalypseButton;
    [SerializeField] private Button postApocalypseButton;
    [SerializeField] private Button extremeApocalypseButton;
    [SerializeField] private Button difficultyCancelButton;

    private const string NewGameKey = "NewGame";
    private const string ChapterPrefixKey = "ChapterPrefix";

    private int pendingNewRunSlot = -1;
    private TMP_Text apocalypseTitleText;
    private TMP_Text apocalypseDescText;
    private TMP_Text postApocalypseTitleText;
    private TMP_Text postApocalypseDescText;
    private TMP_Text extremeApocalypseTitleText;
    private TMP_Text extremeApocalypseDescText;
    private TMP_Text cancelButtonText;
    private bool difficultyButtonsBound;

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
    }

    private void HandleLocaleChanged(UnityEngine.Localization.Locale _)
    {
        RefreshSavefileChapters();
        RefreshDifficultyTexts();
    }

    void Start()
    {
        EnsureDifficultyUI();
        if (difficultyPanel != null)
            difficultyPanel.SetActive(false);

        RefreshSavefileChapters();
        RefreshDifficultyTexts();
    }

    private void Update()
    {
        if (difficultyPanel != null && difficultyPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseDifficultySelection();
        }
    }

    public void RefreshSavefileChapters()
    {
        UpdateChapterText(Savefile1Chapter, 0);
        UpdateChapterText(Savefile2Chapter, 1);
        UpdateChapterText(Savefile3Chapter, 2);
    }

    private void UpdateChapterText(TextMeshProUGUI chapterText, int slotIndex)
    {
        if (chapterText == null)
            return;

        // 해당 슬롯에 저장 데이터가 있고 진행 중인 활성 런이 있는지 확인
        SaveData data = Save.GetSaveSlotData(slotIndex);

        if (data == null || !data.hasActiveRun)
        {
            chapterText.text = LocalizationManager.GetLocalizedString(NewGameKey);
            return;
        }

        // 저장된 현재 챕터 및 난이도 표시
        GameDifficulty diff = (GameDifficulty)Mathf.Clamp(
            data.difficulty,
            (int)GameDifficulty.Apocalypse,
            (int)GameDifficulty.ExtremeApocalypse);
        string diffLabel = DifficultySettings.GetDisplayName(diff);
        string chapterPrefix = LocalizationManager.GetLocalizedString(ChapterPrefixKey);
        chapterText.enableAutoSizing = true;
        chapterText.fontSizeMax = 50f;
        chapterText.fontSizeMin = 22f;
        chapterText.text = $"{chapterPrefix}{data.currentChapter}\n({diffLabel})";
    }

    public void LoadGame(int savefile)
    {
        if (savefile < 0 || savefile >= Save.SaveSlotCount)
        {
            Debug.LogWarning("잘못된 저장 슬롯 번호: " + savefile);
            return;
        }

        SaveData data = Save.GetSaveSlotData(savefile);

        if (data == null || !data.hasActiveRun)
        {
            // 빈 슬롯이거나 활성 런이 없으면 새 챕터 시작 전 난이도 선택 창을 표시한다.
            pendingNewRunSlot = savefile;
            ShowDifficultySelection();
            return;
        }

        if (string.IsNullOrEmpty(data.savedScene))
        {
            Debug.LogWarning("저장된 씬 이름이 없습니다.");
            return;
        }

        // 불러올 저장 슬롯 선택
        Save.SelectSlot(savefile);
        AudioManager.instance?.StopMainBgm();
        AudioManager.instance?.PlaySfx(StartSFX);

        // 저장된 씬(해당 챕터에 맞는 Scene)으로 이동
        SceneChanger.BG(data.savedScene);
    }

    public void ShowDifficultySelection()
    {
        EnsureDifficultyUI();
        RefreshDifficultyTexts();

        if (difficultyPanel != null)
        {
            difficultyPanel.transform.SetAsLastSibling();
            difficultyPanel.SetActive(true);
        }
        else
        {
            // UI 생성에 실패한 경우에도 게임 시작이 막히지 않도록 기본 난이도로 시작한다.
            StartNewRunWithDifficulty(GameDifficulty.PostApocalypse);
        }
    }

    public void CloseDifficultySelection()
    {
        pendingNewRunSlot = -1;
        if (difficultyPanel != null)
            difficultyPanel.SetActive(false);
    }

    public void SelectApocalypseDifficulty() => StartNewRunWithDifficulty(GameDifficulty.Apocalypse);
    public void SelectPostApocalypseDifficulty() => StartNewRunWithDifficulty(GameDifficulty.PostApocalypse);
    public void SelectExtremeApocalypseDifficulty() => StartNewRunWithDifficulty(GameDifficulty.ExtremeApocalypse);

    private void StartNewRunWithDifficulty(GameDifficulty difficulty)
    {
        int slot = pendingNewRunSlot;
        pendingNewRunSlot = -1;

        if (difficultyPanel != null)
            difficultyPanel.SetActive(false);

        if (slot < 0 || slot >= Save.SaveSlotCount)
        {
            Debug.LogWarning("유효하지 않은 슬롯 번호로 새 게임을 시작할 수 없습니다: " + slot);
            return;
        }

        Save.SelectSlot(slot);
        Save.StartNewRun(1, difficulty);

        AudioManager.instance?.StopMainBgm();
        AudioManager.instance?.PlaySfx(StartSFX);

        string startScene = Save.GetSaveData().savedScene;
        SceneChanger.BG(string.IsNullOrEmpty(startScene) ? "Forest" : startScene);
    }

    private void EnsureDifficultyUI()
    {
        if (difficultyPanel != null)
        {
            BindDifficultyButtons();
            return;
        }

        Canvas targetCanvas = FindTargetCanvas();
        if (targetCanvas == null)
            return;

        TMP_FontAsset sharedFont = ResolveUiFont();

        // 전체 화면 반투명 딤 배경 + 중앙 모달 패널
        GameObject overlay = new GameObject("DifficultySelectionPanel", typeof(RectTransform), typeof(Image));
        overlay.layer = targetCanvas.gameObject.layer;
        RectTransform overlayRect = overlay.GetComponent<RectTransform>();
        overlayRect.SetParent(targetCanvas.transform, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image overlayImage = overlay.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.72f);

        GameObject box = new GameObject("ModalBox", typeof(RectTransform), typeof(Image), typeof(Outline));
        box.layer = overlay.layer;
        RectTransform boxRect = box.GetComponent<RectTransform>();
        boxRect.SetParent(overlayRect, false);
        boxRect.anchorMin = new Vector2(0.5f, 0.5f);
        boxRect.anchorMax = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(920f, 700f);

        Image boxImage = box.GetComponent<Image>();
        boxImage.color = new Color(0.07f, 0.09f, 0.13f, 0.96f);

        Outline boxOutline = box.GetComponent<Outline>();
        boxOutline.effectColor = new Color(0.35f, 0.45f, 0.55f, 0.75f);
        boxOutline.effectDistance = new Vector2(2f, -2f);

        difficultyTitleText = CreateText(
            "Title",
            boxRect,
            sharedFont,
            52f,
            FontStyles.Normal,
            Color.white,
            new Vector2(0f, 275f),
            new Vector2(820f, 75f));

        apocalypseButton = CreateDifficultyOptionButton(
            "ApocalypseButton",
            boxRect,
            sharedFont,
            new Vector2(0f, 140f),
            new Color(0.11f, 0.25f, 0.24f, 0.95f),
            new Color(0.22f, 0.85f, 0.65f, 0.9f),
            out apocalypseTitleText,
            out apocalypseDescText);

        postApocalypseButton = CreateDifficultyOptionButton(
            "PostApocalypseButton",
            boxRect,
            sharedFont,
            new Vector2(0f, -15f),
            new Color(0.26f, 0.20f, 0.10f, 0.95f),
            new Color(0.95f, 0.72f, 0.22f, 0.9f),
            out postApocalypseTitleText,
            out postApocalypseDescText);

        extremeApocalypseButton = CreateDifficultyOptionButton(
            "ExtremeApocalypseButton",
            boxRect,
            sharedFont,
            new Vector2(0f, -170f),
            new Color(0.28f, 0.10f, 0.12f, 0.95f),
            new Color(0.95f, 0.25f, 0.25f, 0.9f),
            out extremeApocalypseTitleText,
            out extremeApocalypseDescText);

        difficultyCancelButton = CreateSimpleButton(
            "CancelButton",
            boxRect,
            sharedFont,
            new Vector2(0f, -295f),
            new Vector2(280f, 68f),
            new Color(0.18f, 0.20f, 0.25f, 0.95f),
            out cancelButtonText);

        difficultyPanel = overlay;
        BindDifficultyButtons();
    }

    private void BindDifficultyButtons()
    {
        if (difficultyButtonsBound)
            return;

        if (apocalypseButton != null)
            apocalypseButton.onClick.AddListener(SelectApocalypseDifficulty);

        if (postApocalypseButton != null)
            postApocalypseButton.onClick.AddListener(SelectPostApocalypseDifficulty);

        if (extremeApocalypseButton != null)
            extremeApocalypseButton.onClick.AddListener(SelectExtremeApocalypseDifficulty);

        if (difficultyCancelButton != null)
            difficultyCancelButton.onClick.AddListener(CloseDifficultySelection);

        difficultyButtonsBound = true;
    }

    private void RefreshDifficultyTexts()
    {
        if (difficultyTitleText != null)
            difficultyTitleText.text = LocalizationManager.GetLocalizedString(DifficultySettings.TitleKey);

        if (apocalypseTitleText != null)
            apocalypseTitleText.text = DifficultySettings.GetDisplayName(GameDifficulty.Apocalypse);
        if (apocalypseDescText != null)
            apocalypseDescText.text = DifficultySettings.GetDescription(GameDifficulty.Apocalypse);

        if (postApocalypseTitleText != null)
            postApocalypseTitleText.text = DifficultySettings.GetDisplayName(GameDifficulty.PostApocalypse);
        if (postApocalypseDescText != null)
            postApocalypseDescText.text = DifficultySettings.GetDescription(GameDifficulty.PostApocalypse);

        if (extremeApocalypseTitleText != null)
            extremeApocalypseTitleText.text = DifficultySettings.GetDisplayName(GameDifficulty.ExtremeApocalypse);
        if (extremeApocalypseDescText != null)
            extremeApocalypseDescText.text = DifficultySettings.GetDescription(GameDifficulty.ExtremeApocalypse);

        if (cancelButtonText != null)
            cancelButtonText.text = LocalizationManager.GetLocalizedString(DifficultySettings.CancelKey);
    }

    private Canvas FindTargetCanvas()
    {
        if (Savefile1Chapter != null && Savefile1Chapter.canvas != null)
            return Savefile1Chapter.canvas;

        return FindAnyObjectByType<Canvas>();
    }

    private TMP_FontAsset ResolveUiFont()
    {
        if (Savefile1Chapter != null && Savefile1Chapter.font != null)
            return Savefile1Chapter.font;
        if (Savefile2Chapter != null && Savefile2Chapter.font != null)
            return Savefile2Chapter.font;
        if (Savefile3Chapter != null && Savefile3Chapter.font != null)
            return Savefile3Chapter.font;

        return TMP_Settings.defaultFontAsset;
    }

    private static TMP_Text CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        float fontSize,
        FontStyles style,
        Color color,
        Vector2 anchoredPos,
        Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.layer = parent.gameObject.layer;

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
        if (font != null)
            tmp.font = font;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button CreateDifficultyOptionButton(
        string name,
        Transform parent,
        TMP_FontAsset font,
        Vector2 anchoredPos,
        Color bgColor,
        Color accentColor,
        out TMP_Text titleLabel,
        out TMP_Text descLabel)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        obj.layer = parent.gameObject.layer;

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(780f, 125f);

        Image bg = obj.GetComponent<Image>();
        bg.color = bgColor;

        Outline outline = obj.GetComponent<Outline>();
        outline.effectColor = accentColor;
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = bg;

        titleLabel = CreateText(
            "Title",
            rect,
            font,
            40f,
            FontStyles.Normal,
            Color.white,
            new Vector2(0f, 22f),
            new Vector2(740f, 52f));

        descLabel = CreateText(
            "Description",
            rect,
            font,
            24f,
            FontStyles.Normal,
            new Color(0.86f, 0.90f, 0.94f, 0.95f),
            new Vector2(0f, -26f),
            new Vector2(740f, 40f));

        return btn;
    }

    private static Button CreateSimpleButton(
        string name,
        Transform parent,
        TMP_FontAsset font,
        Vector2 anchoredPos,
        Vector2 size,
        Color bgColor,
        out TMP_Text label)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        obj.layer = parent.gameObject.layer;

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;

        Image bg = obj.GetComponent<Image>();
        bg.color = bgColor;

        Outline outline = obj.GetComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.50f, 0.58f, 0.7f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = bg;

        label = CreateText(
            "Label",
            rect,
            font,
            32f,
            FontStyles.Normal,
            Color.white,
            Vector2.zero,
            size - new Vector2(20f, 10f));

        return btn;
    }

    public void DeleteSaveFile(int SaveFile)
    {
        Save.DeleteSaveSlot(SaveFile);
        RefreshSavefileChapters();
    }

    public void CloseDelSaveFile(GameObject these)
    {
        these.SetActive(false);
    }
}
