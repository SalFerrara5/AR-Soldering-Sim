using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class Seg1Quiz : MonoBehaviour
{
    public TextMeshProUGUI Questions;
    public TextMeshProUGUI AnswersA;
    public TextMeshProUGUI AnswersB;
    public TextMeshProUGUI AnswersC;
    public TextMeshProUGUI AnswersD;
    public TextMeshProUGUI ShowAnswers;

    // Optional: a separate text object for long explanations.
    public TextMeshProUGUI DetailsText;

    [Header("Answer buttons (drag the button objects from the Hierarchy)")]
    public GameObject ButtonA;   // also becomes the single Continue button at the end
    public GameObject ButtonB;
    public GameObject ButtonC;
    public GameObject ButtonD;

    [Tooltip("The text ON button A (leave empty to auto-find inside Button A).")]
    public TextMeshProUGUI ButtonALabel;

    [Header("Continue button text")]
    public string passButtonText = "CONTINUE";
    public string failButtonText = "REVIEW";

    [Header("Scene Change (exact scene file names)")]
    public string previousSceneName = "Seg 1 safety info";
    public string failSceneName = "seg 1 objects";      // under 100%
    public string passSceneName = "Seg2 walkthrough new";   // 100%

    [Header("Anti double-press")]
    public float pressCooldown = 0.5f;

    string[] questions = {
        "Why should you solder in a well-ventilated area and with a fume extractor?",
        "What is an acceptable way to put down the soldering iron?",
        "Which are the proper PPE?",
        "T/F: The Soldering Iron can be left turned on if it is safely put in the holder.",
        "T/F: Solder with lead or lead oxide are allowed at RPI, but there are specific requirements to use it.",
        "If you get burned:"   // short title; the long text lives in details below
    };

    // One entry per question; "" means no extra details.
    string[] details = {
        "", "", "", "", "",
        "Turn off the iron, put it safely in the holder, " +
        "tell the instructor, and call pubsafe orgo to the health center as needed. Fill out EHS incident form online"
    };

    string[][] answers = {
        new[] { "Flux Smoke can irritate your lungs and eyes", "It helps the solder to cool", "It prevents the iron from rusting", "You only need ventilation for lead solder" },
        new[] { "Lean it against the project board", "keep holding it", "lay it on the edge of a workbench", "Put it in the proper stand or holder" },
        new[] { "Long pants, safety glasses", "Long sleeves, Long pants, Safety Glasses", "Long Sleeves, Long Pants, Welding Helmet, Heat-resistant gloves", "Long Pants, Safety Glasses, Latex Gloves" },
        new[] { "T", "F" },
        new[] { "T", "F" },
        new[] { "I acknowledge", "I want to review the material" }
    };

    // For T/F questions: "A" = True, "B" = False.
    string[] key = { "A", "D", "B", "B", "B", "A" };

    int question_num = -1;
    int correct = 0;
    bool finished = false;
    bool passed = false;
    float lastPressTime = -10f;

    // The last question is an acknowledgment, so it isn't scored.
    int ScoredCount { get { return questions.Length - 1; } }

    GameObject FindButton(TextMeshProUGUI label)
    {
        if (label == null) return null;
        Button b = label.GetComponentInParent<Button>(true);
        return b != null ? b.gameObject : null;
    }

    bool PressAllowed()
    {
        if (Time.unscaledTime - lastPressTime < pressCooldown) return false;
        lastPressTime = Time.unscaledTime;
        return true;
    }

    void Start()
    {
        if (ButtonA == null) ButtonA = FindButton(AnswersA);
        if (ButtonB == null) ButtonB = FindButton(AnswersB);
        if (ButtonC == null) ButtonC = FindButton(AnswersC);
        if (ButtonD == null) ButtonD = FindButton(AnswersD);

        if (ButtonA == null)
            Debug.LogWarning("ButtonA not found. Drag button A into the Button A field so it can become the Continue button.");

        if (ButtonALabel == null && ButtonA != null)
            ButtonALabel = ButtonA.GetComponentInChildren<TextMeshProUGUI>(true);

        // Shrink long question text to fit instead of overflowing.
        Questions.enableAutoSizing = true;
        Questions.fontSizeMin = 18;
        Questions.fontSizeMax = Questions.fontSize;
        Questions.overflowMode = TextOverflowModes.Truncate;

        if (ShowAnswers != null) ShowAnswers.text = "0";
        NextQuestion();
    }

    // Answer buttons: Seg1Quiz -> UpdateQuestionText(string) with "A"/"B"/"C"/"D"
    public void UpdateQuestionText(string AnswerText)
    {
        if (!PressAllowed()) return;

        Debug.Log("Button pressed: " + AnswerText);

        // Quiz is over: the single Continue button (A) goes to the right scene.
        if (finished)
        {
            LoadResultScene();
            return;
        }

        // Only the scored questions count toward the score.
        if (question_num >= 0 && question_num < ScoredCount)
        {
            if (AnswerText == key[question_num])
            {
                correct++;
                if (ShowAnswers != null) ShowAnswers.text = correct.ToString();
            }
        }
        NextQuestion();
    }

    // Optional Back button OnClick: Seg1Quiz -> GoBack()
    public void GoBack()
    {
        if (!PressAllowed()) return;
        if (!string.IsNullOrEmpty(previousSceneName))
            SceneManager.LoadScene(previousSceneName);
    }

    void LoadResultScene()
    {
        string target = passed ? passSceneName : failSceneName;
        if (!string.IsNullOrEmpty(target))
            SceneManager.LoadScene(target);
    }

    [ContextMenu("Test Press A")]
    void TestPressA() { UpdateQuestionText("A"); }

    void SetAnswerButtons(bool a, bool b, bool cd)
    {
        if (ButtonA != null) ButtonA.SetActive(a);
        if (ButtonB != null) ButtonB.SetActive(b);
        if (ButtonC != null) ButtonC.SetActive(cd);
        if (ButtonD != null) ButtonD.SetActive(cd);
    }

    void NextQuestion()
    {
        question_num++;

        // Quiz finished: one Continue button only.
        if (question_num >= questions.Length)
        {
            finished = true;
            passed = (correct >= ScoredCount);

            if (passed)
                Questions.text = "Quiz complete! Score: " + correct + "/" + ScoredCount + "\nPerfect score!";
            else
                Questions.text = "Quiz complete! Score: " + correct + "/" + ScoredCount + "\nYou need 100% to continue. Review the objects and try again.";

            if (DetailsText != null) DetailsText.text = "";

            AnswersA.text = "";
            AnswersB.text = "";
            AnswersC.text = "";
            AnswersD.text = "";

            SetAnswerButtons(true, false, false);   // keep only A, as the Continue button
            if (ButtonALabel != null)
                ButtonALabel.text = passed ? passButtonText : failButtonText;
            return;
        }

        string[] a = answers[question_num];
        string detail = details[question_num];

        // Show title, plus details either in their own text object or under the title.
        if (DetailsText != null)
        {
            Questions.text = questions[question_num];
            DetailsText.text = detail;
        }
        else
        {
            Questions.text = string.IsNullOrEmpty(detail)
                ? questions[question_num]
                : questions[question_num] + "\n<size=60%>" + detail + "</size>";
        }

        AnswersA.text = "A: " + a[0];
        AnswersB.text = "B: " + a[1];

        // Only show C and D if this question has them (hidden on T/F and acknowledgment).
        bool hasCD = a.Length > 2;
        SetAnswerButtons(true, true, hasCD);

        AnswersC.text = hasCD ? "C: " + a[2] : "";
        AnswersD.text = hasCD ? "D: " + a[3] : "";

        // Restore button A's own label to "A" during the quiz.
        if (ButtonALabel != null) ButtonALabel.text = "A";
    }
}