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
    // If left empty, details are shown under the question in smaller text.
    public TextMeshProUGUI DetailsText;

    // Top-level button objects for B, C and D (auto-found if left empty).
    public GameObject ButtonB;
    public GameObject ButtonC;
    public GameObject ButtonD;

    [Header("Scene Change (exact scene file names)")]
    public string previousSceneName = "Seg 1 safety info";
    public string failSceneName = "seg 1 objects";      // under 100%
    public string passSceneName = "Segment 2 Solder";   // 100%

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
        "tell the instructor, and call pubsafe orgo to the health center as needed.\n" +
        "Fill out EHS incident form:\nehs.rpi.edu/form/ehs-incident-report"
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
    string[] key = { "A", "D", "B", "B", "A", "A" };

    int question_num = -1;
    int correct = 0;
    bool finished = false;
    bool passed = false;

    // The last question is an acknowledgment, so it isn't scored.
    int ScoredCount { get { return questions.Length - 1; } }

    void Start()
    {
        // Auto-find the buttons if they weren't assigned in the Inspector.
        if (ButtonB == null && AnswersB != null)
        {
            Button b = AnswersB.GetComponentInParent<Button>(true);
            if (b != null) ButtonB = b.gameObject;
        }
        if (ButtonC == null && AnswersC != null)
        {
            Button b = AnswersC.GetComponentInParent<Button>(true);
            if (b != null) ButtonC = b.gameObject;
        }
        if (ButtonD == null && AnswersD != null)
        {
            Button b = AnswersD.GetComponentInParent<Button>(true);
            if (b != null) ButtonD = b.gameObject;
        }
        if (ButtonC == null || ButtonD == null)
            Debug.LogWarning("ButtonC/ButtonD not found. Assign them in the Inspector so they can be hidden.");

        // Shrink long question text to fit instead of overflowing.
        Questions.enableAutoSizing = true;
        Questions.fontSizeMin = 18;
        Questions.fontSizeMax = Questions.fontSize;
        Questions.overflowMode = TextOverflowModes.Truncate;

        if (ShowAnswers != null) ShowAnswers.text = "0";
        NextQuestion();
    }

    public void UpdateQuestionText(string AnswerText)
    {
        Debug.Log("Button pressed: " + AnswerText);

        // Quiz is over: button A now continues to the next scene.
        if (finished)
        {
            ContinueAfterQuiz();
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

    // Hook the Back button's OnClick to this: Seg1Quiz -> GoBack()
    public void GoBack()
    {
        if (!string.IsNullOrEmpty(previousSceneName))
            SceneManager.LoadScene(previousSceneName);
    }

    void ContinueAfterQuiz()
    {
        SceneManager.LoadScene(passed ? passSceneName : failSceneName);
    }

    [ContextMenu("Test Press A")]
    void TestPressA()
    {
        UpdateQuestionText("A");
    }

    void SetBCDVisible(bool b, bool cd)
    {
        if (ButtonB != null) ButtonB.SetActive(b);
        if (ButtonC != null) ButtonC.SetActive(cd);
        if (ButtonD != null) ButtonD.SetActive(cd);
    }

    void NextQuestion()
    {
        question_num++;

        // Quiz finished.
        if (question_num >= questions.Length)
        {
            finished = true;
            passed = (correct >= ScoredCount);

            if (passed)
                Questions.text = "Quiz complete! Score: " + correct + "/" + ScoredCount + "\nPerfect score!";
            else
                Questions.text = "Quiz complete! Score: " + correct + "/" + ScoredCount + "\nYou need 100% to continue. Review the objects and try again.";

            if (DetailsText != null) DetailsText.text = "";

            // Button A becomes the continue button; the others are hidden.
            AnswersA.text = passed ? "Continue" : "Review";
            AnswersB.text = "";
            AnswersC.text = "";
            AnswersD.text = "";
            SetBCDVisible(false, false);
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
        SetBCDVisible(true, hasCD);

        AnswersC.text = hasCD ? "C: " + a[2] : "";
        AnswersD.text = hasCD ? "D: " + a[3] : "";
    }
}