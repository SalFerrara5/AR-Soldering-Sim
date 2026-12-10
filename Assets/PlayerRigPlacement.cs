using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

/// <summary>
/// Puts the XR camera rig at the same place in front of the main UI panel in every scene.
///
/// Each scene was authored with a different rig position and a different panel position, so
/// in some scenes the panels sit high above the camera and in others they sit far away.
/// This script moves the rig once after each scene load, so the eyes always end up:
///   - <see cref="PanelDistance"/> metres in front of the biggest UI panel,
///   - at the height of that panel's centre,
///   - looking straight at that panel.
/// The panel and the rest of the scene content do not move.
///
/// It writes one line with the prefix [ARRP] so the device log shows what it did.
/// No GameObject, prefab or scene edit is needed. Delete this file to remove the behaviour.
/// </summary>
public class PlayerRigPlacement : MonoBehaviour
{
    // ---- tuning: change these numbers to taste ----

    /// <summary>Distance in metres between the eyes and the panel.</summary>
    public const float PanelDistance = 0.9f;

    /// <summary>Metres added to the height of the panel centre. Negative = look down at the panel.</summary>
    public const float EyeHeightOffset = 0f;

    /// <summary>Turn the player so the panel is straight ahead.</summary>
    public const bool FacePanel = true;

    // ---- internals ----

    const string Prefix = "[ARRP] ";

    /// <summary>Seconds to wait after a scene load, so the XR camera has a real tracked pose.</summary>
    const float SettleDelay = 0.8f;

    /// <summary>Seconds to keep looking for a camera and a panel before giving up.</summary>
    const float RetryWindow = 8f;

    static PlayerRigPlacement _instance;

    string _placedScene;
    int _generation;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (_instance != null)
            return;

        var go = new GameObject("~PlayerRigPlacement");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<PlayerRigPlacement>();
        _instance.StartCoroutine(_instance.PlaceScene(SceneManager.GetActiveScene()));
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(PlaceScene(scene));
    }

    IEnumerator PlaceScene(Scene scene)
    {
        // Only the newest scene load may place the rig: an older coroutine that is still
        // waiting must not move the rig of a scene the player has already left.
        _generation++;
        int generation = _generation;
        _placedScene = scene.name;

        // Wait for a tracked pose, then a moment more: the head pose right after a load can
        // still be the pose of the previous scene.
        float waited = 0f;
        while (!XRSettings.isDeviceActive && waited < 3f)
        {
            yield return null;
            waited += Time.unscaledDeltaTime;
        }

        yield return new WaitForSeconds(SettleDelay);

        waited = 0f;
        while (waited < RetryWindow)
        {
            Camera cam = FindCamera();
            Canvas panel = FindPanel(cam);

            if (generation != _generation)
                yield break;

            if (cam != null && panel != null)
            {
                Place(cam, panel, scene.name);
                yield break;
            }

            yield return new WaitForSeconds(0.5f);
            waited += 0.5f;
        }

        if (generation != _generation)
            yield break;

        Debug.LogWarning(Prefix + "scene '" + scene.name + "': no XR camera or no world-space canvas found,"
                         + " so the rig was left where it is");
    }

    // ------------------------------------------------------------------

    static void Place(Camera cam, Canvas panel, string sceneName)
    {
        var rect = panel.transform as RectTransform;
        if (rect == null)
            return;

        Transform root = FindRigRoot(cam.transform);

        Vector3 eye = cam.transform.position;
        Vector3 center = rect.TransformPoint(rect.rect.center);

        // Direction the panel faces, flattened so the rig stays upright.
        Vector3 forward = rect.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = panel.transform.forward;
        forward.Normalize();

        Vector3 targetEye = center - forward * PanelDistance + Vector3.up * EyeHeightOffset;

        // Turn first: a rotation about the eye keeps the eye where it is.
        if (FacePanel)
        {
            Vector3 camForward = cam.transform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude > 0.0001f)
            {
                float angle = Vector3.SignedAngle(camForward, forward, Vector3.up);
                root.RotateAround(eye, Vector3.up, angle);
            }
        }

        Vector3 delta = targetEye - cam.transform.position;
        root.position += delta;

        var log = new StringBuilder();
        log.Append(Prefix).Append("scene '").Append(sceneName).Append("' placed the rig");
        log.Append("\n").Append(Prefix).Append("  rig root: ").Append(PathOf(root));
        log.Append("\n").Append(Prefix).Append("  panel: ").Append(PathOf(panel.transform))
           .Append("  centre=(").Append(Fmt(center)).Append(")");
        log.Append("\n").Append(Prefix).Append("  eye moved from (").Append(Fmt(eye))
           .Append(") to (").Append(Fmt(cam.transform.position)).Append(")");
        log.Append("\n").Append(Prefix).Append("  distance to panel=").Append(PanelDistance.ToString("0.00"))
           .Append("m  eye height=").Append(cam.transform.position.y.ToString("0.00")).Append("m");
        Debug.Log(log.ToString());
    }

    /// <summary>Highest ancestor of the camera that looks like the rig root.</summary>
    static Transform FindRigRoot(Transform camera)
    {
        Transform best = null;

        for (Transform t = camera; t != null; t = t.parent)
        {
            string name = t.name.ToLowerInvariant();
            if (name.Contains("rig") || name.Contains("xr origin") || name.Contains("trackingspace"))
                best = t;
        }

        return best != null ? best : camera.root;
    }

    static Camera FindCamera()
    {
        Camera main = Camera.main;
        if (main != null && main.isActiveAndEnabled)
            return main;

        foreach (Camera cam in Camera.allCameras)
        {
            if (cam == null || !cam.isActiveAndEnabled)
                continue;
            if (cam.targetTexture != null)
                continue;
            string name = cam.name.ToLowerInvariant();
            if (name.Contains("pointer"))
                continue;
            if (name.Contains("centereye") || name.Contains("main camera"))
                return cam;
        }

        return null;
    }

    /// <summary>
    /// The biggest world-space canvas in the scene. A canvas that carries (or contains) a
    /// PointableCanvas wins, because that is an interactive panel and not decoration.
    /// </summary>
    static Canvas FindPanel(Camera cam)
    {
        Canvas best = null;
        float bestScore = 0f;
        string bestName = null;

        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Canvas c in canvases)
        {
            if (c == null || !c.isActiveAndEnabled)
                continue;
            if (c.renderMode != RenderMode.WorldSpace)
                continue;

            var rect = c.transform as RectTransform;
            if (rect == null)
                continue;

            // A menu or popup parented to the rig is not a scene panel.
            if (cam != null && rect.IsChildOf(cam.transform.root))
                continue;

            float area = Mathf.Abs(rect.rect.width * rect.lossyScale.x * rect.rect.height * rect.lossyScale.y);
            if (area < 0.01f)
                continue;

            float score = area + (HasPointable(c.transform) ? 1e6f : 0f);
            if (score > bestScore)
            {
                bestScore = score;
                best = c;
                bestName = PathOf(c.transform);
            }
        }

        if (bestName == null)
            return null;

        return best;
    }

    static bool HasPointable(Transform t)
    {
        if (t.GetComponent("PointableCanvas") != null)
            return true;

        foreach (Transform child in t)
        {
            if (HasPointable(child))
                return true;
        }

        return false;
    }

    static string Fmt(Vector3 v)
    {
        return v.x.ToString("0.00") + ", " + v.y.ToString("0.00") + ", " + v.z.ToString("0.00");
    }

    static string PathOf(Transform t)
    {
        if (t == null)
            return "<null>";

        var parts = new List<string>();
        while (t != null)
        {
            parts.Insert(0, t.name);
            t = t.parent;
        }

        return string.Join("/", parts);
    }
}
