using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class IntroManager : MonoBehaviour
{
    [Header("Text")]
    public TextMeshProUGUI TitleText;
    public TextMeshProUGUI ButtonLabel;   // text ON the NEXT button (leave empty to auto-find inside NextButton)
    public string titleString = "Welcome to the Solder Training";
    public string buttonString = "Enter Next Segment";

    [Header("ID display (the middle area)")]
    public TextMeshProUGUI DisplayText;   // shows what the student has typed
    public string emptyPrompt = "Enter your student ID";
    public TextMeshProUGUI ErrorText;
    public GameObject NextButton;

    [Header("Number pad (built automatically)")]
    public GameObject keyButtonPrefab;    // a button prefab with a Unity UI Button + TMP label
    public RectTransform padParent;       // empty RectTransform on the right side of the canvas
    public Vector2 cellSize = new Vector2(70, 20);
    public Vector2 spacing = new Vector2(40, 10);

    [Header("ID rules")]
    public int minLength = 3;
    public int maxLength = 9;

    [Header("Scene Change (exact scene file names)")]
    [Tooltip("Leave empty if this is the very first scene.")]
    public string previousSceneName = "";
    public string nextSceneName = "PreTest";

    [Header("Anti double-press (scene changes only)")]
    public float pressCooldown = 0.5f;

    string currentID = "";
    float lastPressTime = -10f;

    bool PressAllowed()
    {
        if (Time.unscaledTime - lastPressTime < pressCooldown) return false;
        lastPressTime = Time.unscaledTime;
        return true;
    }

    void Start()
    {
        if (TitleText != null) TitleText.text = titleString;

        if (ButtonLabel == null && NextButton != null)
            ButtonLabel = NextButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (ButtonLabel != null) ButtonLabel.text = buttonString;

        if (ErrorText != null) ErrorText.text = "";
        RefreshDisplay();
        BuildNumPad();
    }

    // ---------- Number pad ----------
    void BuildNumPad()
    {
        if (keyButtonPrefab == null || padParent == null)
        {
            Debug.LogWarning("IntroManager: assign Key Button Prefab and Pad Parent to build the number pad.");
            return;
        }

        GridLayoutGroup grid = padParent.GetComponent<GridLayoutGroup>();
        if (grid == null) grid = padParent.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = cellSize;
        grid.spacing = spacing;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.MiddleCenter;

        string[] labels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "Clear", "0", "Del" };

        foreach (string label in labels)
        {
            GameObject go = Instantiate(keyButtonPrefab, padParent, false);
            go.name = "Key_" + label;

            TextMeshProUGUI txt = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (txt != null) txt.text = label;

            Button btn = go.GetComponentInChildren<Button>(true);
            if (btn == null)
            {
                Debug.LogWarning("IntroManager: key button prefab has no Button component.");
                continue;
            }

            string captured = label;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => OnKey(captured));
        }
    }

    void OnKey(string key)
    {
        if (key == "Clear") ClearID();
        else if (key == "Del") Backspace();
        else AddDigit(key);
    }

    public void AddDigit(string d)
    {
        if (currentID.Length >= maxLength) return;
        currentID += d;
        if (ErrorText != null) ErrorText.text = "";
        RefreshDisplay();
    }

    public void Backspace()
    {
        if (currentID.Length == 0) return;
        currentID = currentID.Substring(0, currentID.Length - 1);
        RefreshDisplay();
    }

    public void ClearID()
    {
        currentID = "";
        RefreshDisplay();
    }

    void RefreshDisplay()
    {
        if (DisplayText == null) return;
        DisplayText.text = currentID.Length == 0 ? emptyPrompt : currentID;
    }

    // ---------- Scene changes ----------
    // NEXT button OnClick: IntroManager -> GoNext()
    public void GoNext()
    {
        if (!PressAllowed()) return;

        if (currentID.Length < minLength || currentID.Length > maxLength)
        {
            if (ErrorText != null)
                ErrorText.text = "Please enter a valid ID (" + minLength + "-" + maxLength + " digits).";
            return;
        }

        PlayerSession.StudentID = currentID;
        Debug.Log("Student ID saved: " + currentID);

        if (!string.IsNullOrEmpty(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
    }

    // BACK button OnClick: IntroManager -> GoBack()
    public void GoBack()
    {
        if (!PressAllowed()) return;

        if (!string.IsNullOrEmpty(previousSceneName))
            SceneManager.LoadScene(previousSceneName);
    }

    [ContextMenu("Test Go Next")]
    void TestGoNext() { GoNext(); }
}

// Static holder so every scene can read the ID with PlayerSession.StudentID.
public static class PlayerSession
{
    public static string StudentID = "";
}