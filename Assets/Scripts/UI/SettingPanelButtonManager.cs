using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SettingPanelButtonManager : MonoBehaviour
{
    public static SettingPanelButtonManager instance;
    public GameObject MainmenuButton;
    public GameObject LeftButton;
    public GameObject QuitPanel;
    public TextMeshProUGUI QuitText;
    private void Awake()
    {
        instance = this;
    }

    private void OnEnable()
    {
        ButtonSetting();
    }
    private void OnDisable()
    {
        ButtonSetting();
    }
    void Start()
    {
        ButtonSetting();
    }


    public void ButtonSetting()
    {
        bool isMainmenu = SceneManager.GetActiveScene().name == "Mainmenu";
        if (MainmenuButton != null)
            MainmenuButton.SetActive(!isMainmenu);

        if (LeftButton != null)
        {
            Vector3 pos = LeftButton.transform.localPosition;
            LeftButton.transform.localPosition = new Vector3(isMainmenu ? 0f : 300f, pos.y, pos.z);
        }
    }
    public void GoMainmeni()
    {
        Save.instance?.SaveGame();
        SceneChanger.BG("Mainmenu");
    }
    public void GameQuitAsk()
    {
        if (QuitPanel != null)
            QuitPanel.SetActive(true);
        if (QuitText != null)
            QuitText.text = LocalizationManager.GetLocalizedString("QuitAsk");
    }
    public void GameQuit()
    {
        Save.instance?.SaveGame();
        Application.Quit();
    }
    public void Cancel()
    {
        if (QuitPanel != null)
            QuitPanel.SetActive(false);
    }
}
