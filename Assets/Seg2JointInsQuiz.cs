using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class Seg2JointInsQuiz : MonoBehaviour
{
    public TextMeshProUGUI Questions;
    public Image JointImage;
    public TextMeshProUGUI ShowAnswers;

    [Header("Answer buttons (drag the button objects from the Hierarchy)")]
    public GameObject ButtonA;
    public GameObject ButtonB;
    public GameObject ButtonC;
    public GameObject ButtonD;

    [Tooltip("The text ON button A (leave empty to auto-find inside Button A).")]
    public TextMeshProUGUI ButtonALabel;

    [Header("Continue button text")]
    public string passButtonText = "NEXT SCENE";
    public string failButtonText = "RETAKE QUIZ";

    [Header("Scene Change (exact scene file names)")]
    public string previousSceneName = "seg2 walkthrough new";
    public string passSceneName = "Segment 2 Layout";

    [Header("Anti double-press")]
    public float pressCooldown = 0.5f;

    string[] questions = {
        "Which image shows excess solder?",
        "Which image shows a cold solder joint?",
        "Which image shows an acceptable solder joint?",
        "Which image shows insufficient solder?"
    };

    string[] key = { "B", "D", "A", "C" };

    int question_num = -1;
    int correct = 0;
    bool finished = false;
    bool passed = false;
    float lastPressTime = -10f;

    int ScoredCount { get { return questions.Length; } }

    bool PressAllowed()
    {
        if (Time.unscaledTime - lastPressTime < pressCooldown) return false;
        lastPressTime = Time.unscaledTime;
        return true;
    }

    void Start()
    {
        if (ButtonA == null)
            Debug.LogWarning("ButtonA not found. Drag button A into the Button A field.");

        if (ButtonALabel == null && ButtonA != null)
            ButtonALabel = ButtonA.GetComponentInChildren<TextMeshProUGUI>(true);

        Questions.enableAutoSizing = true;
        Questions.fontSizeMin = 18;
        Questions.fontSizeMax = Mathf.Max(18, Questions.fontSize);
        Questions.overflowMode = TextOverflowModes.Truncate;

        if (ShowAnswers != null) ShowAnswers.text = "0";
        NextQuestion();
    }

    public void UpdateQuestionText(string AnswerText)
    {
        if (!PressAllowed()) return;
        Debug.Log("Button pressed: " + AnswerText);

        if (finished)
        {
            if (AnswerText == "A") LoadResultScene();
            return;
        }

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

    public void GoBack()
    {
        if (!PressAllowed()) return;
        if (!string.IsNullOrEmpty(previousSceneName))
            SceneManager.LoadScene(previousSceneName);
    }

    void LoadResultScene()
    {
        if (passed)
        {
            if (!string.IsNullOrEmpty(passSceneName))
                SceneManager.LoadScene(passSceneName);
        }
        else
        {
            question_num = -1;
            correct = 0;
            finished = false;
            passed = false;
            if (ShowAnswers != null) ShowAnswers.text = "0";
            NextQuestion();
        }
    }

    [ContextMenu("Test Press A")]
    void TestPressA() { UpdateQuestionText("A"); }
    [ContextMenu("Test Press B")]
    void TestPressB() { UpdateQuestionText("B"); }
    [ContextMenu("Test Press C")]
    void TestPressC() { UpdateQuestionText("C"); }
    [ContextMenu("Test Press D")]
    void TestPressD() { UpdateQuestionText("D"); }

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

        if (question_num >= questions.Length)
        {
            finished = true;
            passed = (correct >= ScoredCount);

            if (passed)
                Questions.text = "Quiz complete! Score: " + correct + "/" + ScoredCount + "\nPerfect score!";
            else
                Questions.text = "Quiz complete! Score: " + correct + "/" + ScoredCount + "\nPlease try again.";

            if (JointImage != null) JointImage.gameObject.SetActive(false);
            if (ShowAnswers != null) ShowAnswers.text = "";
            SetAnswerButtons(true, false, false);
            if (ButtonALabel != null)
                ButtonALabel.text = passed ? passButtonText : failButtonText;
            return;
        }

        Questions.text = questions[question_num];
        if (JointImage != null) JointImage.gameObject.SetActive(true);
        SetAnswerButtons(true, true, true);
        if (ButtonALabel != null) ButtonALabel.text = "A";
    }
}
