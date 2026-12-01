using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class SolderingGallery : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI subtitleText;
    public Image pictureImage;
    public TextMeshProUGUI counterText;

    [Header("Buttons (always kept visible)")]
    public GameObject backButton;
    public GameObject nextButton;
    [Tooltip("Optional. Leave empty to auto-find the text inside the Next button.")]
    public TextMeshProUGUI nextButtonLabel;

    [Header("Scene Change (exact scene file names)")]
    public string nextSceneName = "Seg 1 safety info";
    public string previousSceneName = "PreTest";
    public string normalNextText = "NEXT";
    public string lastSlideNextText = "NEXT SCENE";

    [Header("Pictures (same order as the lists below)")]
    public Sprite[] pictures;

    // EDIT THESE: one entry per slide, same order as the pictures.
    string[] titles = {
        "Resistor, Capacitor, LED",
        // "Next slide title",
    };

    string[] descriptions = {
        "Electronic components that will be soldered to the PCB board",
        // "Next slide description",
    };

    int index = 0;

    void Start()
    {
        // Make sure the buttons are on, even if they were saved inactive.
        if (backButton != null) backButton.SetActive(true);
        if (nextButton != null) nextButton.SetActive(true);

        if (nextButtonLabel == null && nextButton != null)
            nextButtonLabel = nextButton.GetComponentInChildren<TextMeshProUGUI>(true);

        Show(0);
    }

    // Next button OnClick: SolderingGallery -> Next()
    public void Next()
    {
        if (index < titles.Length - 1)
            Show(index + 1);
        else if (!string.IsNullOrEmpty(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
    }

    // Back button OnClick: SolderingGallery -> Back()
    public void Back()
    {
        if (index > 0)
            Show(index - 1);
        else if (!string.IsNullOrEmpty(previousSceneName))
            SceneManager.LoadScene(previousSceneName);
    }

    void Show(int i)
    {
        index = Mathf.Clamp(i, 0, titles.Length - 1);
        bool lastSlide = index >= titles.Length - 1;
        bool hasNextScene = !string.IsNullOrEmpty(nextSceneName);

        if (titleText != null) titleText.text = titles[index];
        if (subtitleText != null && index < descriptions.Length)
            subtitleText.text = descriptions[index];

        if (pictureImage != null)
        {
            Sprite s = (pictures != null && index < pictures.Length) ? pictures[index] : null;
            pictureImage.sprite = s;
            pictureImage.gameObject.SetActive(s != null);
        }

        if (counterText != null)
            counterText.text = (index + 1) + "/" + titles.Length;

        // Buttons are NOT hidden. Only the Next label changes on the last slide.
        if (nextButtonLabel != null)
            nextButtonLabel.text = (lastSlide && hasNextScene) ? lastSlideNextText : normalNextText;

        Debug.Log("Gallery slide " + (index + 1) + "/" + titles.Length);
    }

    [ContextMenu("Test Next")]
    void TestNext() { Next(); }

    [ContextMenu("Test Back")]
    void TestBack() { Back(); }

    // Keyboard test in Play mode: N = Next, B = Back
    void Update()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        if (kb.nKey.wasPressedThisFrame) Next();
        if (kb.bKey.wasPressedThisFrame) Back();
#else
        if (Input.GetKeyDown(KeyCode.N)) Next();
        if (Input.GetKeyDown(KeyCode.B)) Back();
#endif
    }
}