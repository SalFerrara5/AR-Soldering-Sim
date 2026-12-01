using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Segment2Walkthrough : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI subtitleText;
    public Image pictureImage;

    [Tooltip("Optional: small text like 1/6")]
    public TextMeshProUGUI counterText;

    [Header("Buttons (optional, hidden at the ends)")]
    public GameObject backButton;
    public GameObject nextButton;

    [Header("Options")]
    public bool loop = false;

    [Tooltip("Turn on to print debug messages in the Console.")]
    public bool debugLogs = true;

    [Header("Pictures (optional, same order as the list below)")]
    // 0 Identify the LED Components, 1 Place the LED,
    // 2 Prepare the Soldering Iron, 3 Heat the LED Lead and PCB Pad,
    // 4 Apply Solder to the Joint, 5 Inspect the Solder Joint
    public Sprite[] pictures = new Sprite[6];

    string[] titles = {
        "Identify the LED Components",
        "Place the LED",
        "Prepare the Soldering Iron",
        "Heat the LED Lead and PCB Pad",
        "Apply Solder to the Joint",
        "Inspect the Solder Joint"
    };

    string[] descriptions = {
        "Identify the LED's longer positive lead and shorter negative lead. Match the polarity markings on the PCB.",

        "Insert the LED leads into the correct PCB holes, ensuring the polarity matches the board markings.",

        "Heat the soldering iron to approximately 316\u00B0C (600\u00B0F). Hold it by the insulated handle.",

        "Touch the iron tip to both the LED lead and PCB pad. Allow both surfaces to heat.",

        "Feed solder to the heated lead and pad, not directly onto the iron tip. Let solder flow around the joint.",

        "Remove the solder wire first, followed by the soldering iron. Let the joint cool. Check for a smooth, secure connection without solder bridges."
    };

    int index = 0;

    void Start()
    {
        Show(0);
    }

    // Hook these to the buttons' OnClick.
    public void Next()
    {
        if (index < titles.Length - 1) Show(index + 1);
        else if (loop) Show(0);
    }

    public void Back()
    {
        if (index > 0) Show(index - 1);
        else if (loop) Show(titles.Length - 1);
    }

    void Show(int i)
    {
        if (debugLogs) Debug.Log("Show called: " + i);

        index = i;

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

        if (backButton != null) backButton.SetActive(loop || index > 0);
        if (nextButton != null) nextButton.SetActive(loop || index < titles.Length - 1);
    }

    void OnDisable()
    {
        if (debugLogs) Debug.Log("Walkthrough script DISABLED");
    }

    void OnDestroy()
    {
        if (debugLogs) Debug.Log("Walkthrough script DESTROYED");
    }

    // Right-click the component header > "Test Next" while playing.
    [ContextMenu("Test Next")]
    void TestNext() { Next(); }

    [ContextMenu("Test Back")]
    void TestBack() { Back(); }
}