using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class seg5cleanup : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI subtitleText;
    public Image pictureImage;

    [Tooltip("Optional: small text like 1/9")]
    public TextMeshProUGUI counterText;

    [Header("Buttons")]
    public GameObject backButton;
    public GameObject nextButton;

    [Tooltip("Optional. Leave empty to auto-find the text inside the Next button.")]
    public TextMeshProUGUI nextButtonLabel;

    [Header("Options")]
    public bool loop = false;

    [Header("Title Screen")]
    public bool showTitleScreen = true;
    public string titleScreenTitle = "Segment 5: Clean up!";
    public string titleScreenSubtitle = "";
    public string titleScreenNextText = "START";

    [Header("Scene Change (exact scene file names)")]
    public string nextSceneName = "Seg2 walkthrough new";
    public string previousSceneName = "seg 1 objects";
    public string normalNextText = "NEXT";
    public string lastSlideNextText = "TAKE EXAM";

    [Header("Anti double-press")]
    [Tooltip("Seconds to ignore extra clicks after a press.")]
    public float pressCooldown = 0.5f;

    [Header("Pictures (optional, same order as the list below)")]

    public Sprite[] pictures = new Sprite[9];

    string[] titles = {
        "Power Down and Cool Off",
        "Care for your tools",
        "Clean your work and space",
        "Wash up"
    };

    string[] descriptions = {
        "Turn off and unplug the iron and let it cool in the stand for at least 10 minutes.",
        "Clean and re-tin the tip, and dispose of solder waste as instructed",
        "Remove flux residue and inspect joints, and reset your station for the next person..",
        "Wash your hands thouroughly before you leave."
    };

    int index = 0;   // -1 = title screen
    float lastPressTime = -10f;

    void Start()
    {
        if (backButton != null) backButton.SetActive(true);
        if (nextButton != null) nextButton.SetActive(true);

        if (nextButtonLabel == null && nextButton != null)
            nextButtonLabel = nextButton.GetComponentInChildren<TextMeshProUGUI>(true);

        Show(showTitleScreen ? -1 : 0);
    }

    bool PressAllowed()
    {
        if (Time.unscaledTime - lastPressTime < pressCooldown) return false;
        lastPressTime = Time.unscaledTime;
        return true;
    }

    // Hook these to the buttons' OnClick.
    public void Next()
    {
        if (!PressAllowed()) return;

        if (index < 0) Show(0);
        else if (index < titles.Length - 1) Show(index + 1);
        else if (loop) Show(0);
        else if (!string.IsNullOrEmpty(nextSceneName)) SceneManager.LoadScene(nextSceneName);
    }

    public void Back()
    {
        if (!PressAllowed()) return;

        if (index < 0)
        {
            if (!string.IsNullOrEmpty(previousSceneName)) SceneManager.LoadScene(previousSceneName);
        }
        else if (index > 0) Show(index - 1);
        else if (showTitleScreen) Show(-1);
        else if (loop) Show(titles.Length - 1);
        else if (!string.IsNullOrEmpty(previousSceneName)) SceneManager.LoadScene(previousSceneName);
    }

    void Show(int i)
    {
        index = i;

        // Title screen
        if (index < 0)
        {
            if (titleText != null) titleText.text = titleScreenTitle;
            if (subtitleText != null) subtitleText.text = titleScreenSubtitle;
            if (pictureImage != null) pictureImage.gameObject.SetActive(false);
            if (counterText != null) counterText.text = "";
            if (nextButtonLabel != null) nextButtonLabel.text = titleScreenNextText;
            return;
        }

        bool lastSlide = index >= titles.Length - 1;
        bool hasNextScene = !string.IsNullOrEmpty(nextSceneName);

        if (titleText != null) titleText.text = titles[index];
        if (subtitleText != null) subtitleText.text = descriptions[index];

        if (pictureImage != null)
        {
            Sprite s = (pictures != null && index < pictures.Length) ? pictures[index] : null;
            pictureImage.sprite = s;
            pictureImage.gameObject.SetActive(s != null);
        }

        if (counterText != null)
            counterText.text = (index + 1) + "/" + titles.Length;

        if (nextButtonLabel != null)
            nextButtonLabel.text = (lastSlide && hasNextScene && !loop) ? lastSlideNextText : normalNextText;
    }

    [ContextMenu("Test Next")]
    void TestNext() { Next(); }

    [ContextMenu("Test Back")]
    void TestBack() { Back(); }
}