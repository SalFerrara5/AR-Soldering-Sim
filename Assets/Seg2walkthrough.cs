
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class Segment2Walkthrough : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI subtitleText;
    public Image pictureImage;

    [Tooltip("Optional: small text like 1/6")]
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
    public string titleScreenTitle = "Segment 2.1: LED Soldering Walkthrough";
    public string titleScreenSubtitle = "Segment 2 assets";
    public string titleScreenNextText = "START";

    [Header("Scene Change (exact scene file names)")]
    public string nextSceneName = "";
    public string previousSceneName = "Seg 1 Quiz";
    public string normalNextText = "NEXT";
    public string lastSlideNextText = "NEXT PART";

    [Header("Anti double-press")]
    [Tooltip("Seconds to ignore extra clicks after a press.")]
    public float pressCooldown = 0.5f;

    [Header("Pictures (optional, same order as the list below)")]
    // 0 Identify LED Components
    // 1 Place the LED
    // 2 Prepare the Soldering Iron
    // 3 Heat the LED Lead and PCB Pad
    // 4 Apply Solder
    // 5 Inspect the Solder Joint

    public Sprite[] pictures = new Sprite[6];

    string[] titles = {
        "Identify LED Components",
        "Place the LED",
        "Prepare the Soldering Iron",
        "Heat the LED Lead and PCB Pad",
        "Apply Solder",
        "Inspect the Solder Joint"
    };

    string[] descriptions = {
        "Identify the anode and cathode of the LED. The longer lead is typically the positive terminal (anode), and the shorter lead is the negative terminal (cathode).",

        "Insert the LED leads into the corresponding holes on the PCB. Make sure the polarity matches the markings on the board.",

        "Allow the soldering iron to reach the appropriate temperature. Clean the tip and apply a small amount of solder to tin it.",

        "Place the soldering iron tip against both the LED lead and the PCB pad. Allow both surfaces to heat before applying solder.",

        "Apply solder to the heated lead and PCB pad, rather than directly to the iron. Remove the solder wire first, followed by the soldering iron. Allow the joint to cool without movement.",

        "Inspect the solder joint for proper coverage and wetting. Make sure there are no solder bridges, cracks, or excessive solder."
    };

    int index = 0;   // -1 = title screen
    float lastPressTime = -10f;

    void Start()
    {
        if (backButton != null)
            backButton.SetActive(true);

        if (nextButton != null)
            nextButton.SetActive(true);

        if (nextButtonLabel == null && nextButton != null)
            nextButtonLabel =
                nextButton.GetComponentInChildren<TextMeshProUGUI>(true);

        Show(showTitleScreen ? -1 : 0);
    }

    bool PressAllowed()
    {
        if (Time.unscaledTime - lastPressTime < pressCooldown)
            return false;

        lastPressTime = Time.unscaledTime;
        return true;
    }

    // Hook these to the buttons' OnClick.

    public void Next()
    {
        if (!PressAllowed()) return;

        if (index < 0)
            Show(0);

        else if (index < titles.Length - 1)
            Show(index + 1);

        else if (loop)
            Show(0);

        else if (!string.IsNullOrEmpty(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
    }

    public void Back()
    {
        if (!PressAllowed()) return;

        if (index < 0)
        {
            if (!string.IsNullOrEmpty(previousSceneName))
                SceneManager.LoadScene(previousSceneName);
        }

        else if (index > 0)
            Show(index - 1);

        else if (showTitleScreen)
            Show(-1);

        else if (loop)
            Show(titles.Length - 1);

        else if (!string.IsNullOrEmpty(previousSceneName))
            SceneManager.LoadScene(previousSceneName);
    }

    void Show(int i)
    {
        index = i;

        // Title screen
        if (index < 0)
        {
            if (titleText != null)
                titleText.text = titleScreenTitle;

            if (subtitleText != null)
                subtitleText.text = titleScreenSubtitle;

            if (pictureImage != null)
                pictureImage.gameObject.SetActive(false);

            if (counterText != null)
                counterText.text = "";

            if (nextButtonLabel != null)
                nextButtonLabel.text = titleScreenNextText;

            return;
        }

        bool lastSlide = index >= titles.Length - 1;
        bool hasNextScene = !string.IsNullOrEmpty(nextSceneName);

        if (titleText != null)
            titleText.text = titles[index];

        if (subtitleText != null)
            subtitleText.text = descriptions[index];

        if (pictureImage != null)
        {
            Sprite s = (pictures != null && index < pictures.Length)
                ? pictures[index] : null;

            pictureImage.sprite = s;
            pictureImage.gameObject.SetActive(s != null);
        }

        if (counterText != null)
            counterText.text = (index + 1) + "/" + titles.Length;

        if (nextButtonLabel != null)
            nextButtonLabel.text =
                (lastSlide && hasNextScene && !loop)
                ? lastSlideNextText : normalNextText;
    }

    [ContextMenu("Test Next")]
    void TestNext()
    {
        Next();
    }

    [ContextMenu("Test Back")]
    void TestBack()
    {
        Back();
    }
}
