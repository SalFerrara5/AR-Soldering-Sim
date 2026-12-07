using UnityEngine;
using UnityEngine.SceneManagement;

public class EnableAndShow : MonoBehaviour
{
    [Header("Scene Change (exact scene file names)")]
    public string nextSceneName = "Segment 2 Layout";

    public void changeScene(string whichscene)
    {
        if (whichscene == "Retry")
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        if (whichscene == "Next")
        {
            SceneManager.LoadScene(nextSceneName);
        }
    }
}
