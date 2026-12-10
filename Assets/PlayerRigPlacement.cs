using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives the player the same comfortable view of the main UI panel in every scene.
///
/// Each scene was authored with a different rig heading and a different panel spot, so in some
/// scenes the panel is high above the eye, to one side, or facing away (you see its back).
///
/// This script never moves or turns the player. Moving the rig up or down lifts the player off
/// the floor of the scene, which is what made earlier versions put the player in the air, and
/// turning the rig fights hand tracking. Instead the script moves the panel: it puts the real
/// UI panel in front of the eyes, at <see cref="PanelDistance"/> metres, with its centre at eye
/// height, and turns the panel so that it faces the player.
///
/// The panel must be a real panel: a world-space canvas with visible text or images. Empty
/// placeholder backplates and the scene change widget are ignored.
///
/// It writes lines with the prefix [ARRP] so the device log shows what it did. No GameObject,
/// prefab or scene edit is needed. Delete this file to remove the behaviour.
/// </summary>
public class PlayerRigPlacement : MonoBehaviour
{
    // ---- tuning: change these numbers to taste ----

    /// <summary>Distance in metres between the eyes and the panel.</summary>
    public const float PanelDistance = 1.1f;

    /// <summary>Metres above or below eye height for the panel centre. 0 keeps it level.</summary>
    public const float PanelHeightOffset = 0f;

    // ---- safety limits ----

    /// <summary>Smallest panel that counts as a panel (square metres).</summary>
    const float MinPanelArea = 0.25f;

    /// <summary>Visible UI elements a canvas needs before the script treats it as a panel.</summary>
    const int MinPanelGraphics = 3;

    /// <summary>A panel further away than this is not used (metres).</summary>
    const float MaxPanelDistance = 12f;

    // ---- internals ----

    const string Prefix = "[ARRP] ";

    /// <summary>Seconds to wait after a scene load, so the XR camera has a real tracked pose.</summary>
    const float SettleDelay = 1f;

    /// <summary>Seconds to keep looking for a camera and a panel before giving up.</summary>
    const float RetryWindow = 8f;

    static PlayerRigPlacement _instance;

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
        // Only the newest scene load may place the panel: an older coroutine that is still
        // waiting must not move the panel of a scene the player has already left.
        _generation++;
        int generation = _generation;

        yield return new WaitForSeconds(SettleDelay);

        float waited = 0f;
        while (waited < RetryWindow)
        {
            if (generation != _generation)
                yield break;

            Camera cam = FindCamera();
            Canvas panel = FindPanel(cam);

            if (cam != null && panel != null)
            {
                PlaceInFront(cam, panel, scene.name);
                yield break;
            }

            yield return new WaitForSeconds(0.5f);
            waited += 0.5f;
        }

        Debug.LogWarning(Prefix + "scene '" + scene.name + "': no XR camera or no usable panel found,"
                         + " so nothing was moved");
        LogCameras();
    }

    /// <summary>Dumps every camera in the scene: useful when no camera is found.</summary>
    static void LogCameras()
    {
        var log = new StringBuilder(Prefix + "cameras in this scene:");

        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c == null)
                continue;

            log.Append("\n").Append(Prefix).Append("  ").Append(PathOf(c.transform))
               .Append(" enabled=").Append(c.isActiveAndEnabled)
               .Append(" tag='").Append(c.tag).Append("'")
               .Append(" pos=(").Append(Fmt(c.transform.position)).Append(")");
        }

        Debug.Log(log.ToString());
    }

    // ------------------------------------------------------------------

    /// <summary>
    /// Puts the panel in front of the eyes, at eye height, facing the player.
    /// The player is not moved.
    /// </summary>
    static void PlaceInFront(Camera cam, Canvas panel, string sceneName)
    {
        Transform playRoot = PanelRoot(panel);

        Vector3 eye = cam.transform.position;

        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f)
        {
            // No usable heading yet: keep the side of the panel the player is already on.
            forward = playRoot.position - eye;
            forward.y = 0f;
        }

        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.forward;

        forward.Normalize();

        Vector3 before = playRoot.position;

        Vector3 target = eye + forward * PanelDistance;
        target.y = eye.y + PanelHeightOffset;

        playRoot.position = target;

        // A world-space canvas is read from its -Z side, so its +Z must point away from the
        // player. Text stays upright because the up vector is world up.
        playRoot.rotation = Quaternion.LookRotation(forward, Vector3.up);

        var log = new StringBuilder();
        log.Append(Prefix).Append("scene '").Append(sceneName).Append("' panel placed in front of the player");
        log.Append("\n").Append(Prefix).Append("  panel: ").Append(PathOf(panel.transform))
           .Append("  (moved object: ").Append(PathOf(playRoot)).Append(")");
        log.Append("\n").Append(Prefix).Append("  eye was at ").Append(Fmt(eye));
        log.Append("\n").Append(Prefix).Append("  panel moved ").Append(Fmt(before)).Append(" -> ").Append(Fmt(target));
        log.Append("\n").Append(Prefix).Append("  moved ").Append(Vector3.Distance(before, target).ToString("0.00"))
           .Append("m, now ").Append(PanelDistance.ToString("0.00")).Append("m in front of the eye, centre at eye height");
        Debug.Log(log.ToString());
    }

    /// <summary>
    /// The object to move with the panel. A panel prefab holds the canvas and its backplate as
    /// siblings, so the script climbs to the top of that little UI tree. It stops as soon as the
    /// parent holds another canvas or is no longer part of the UI layout.
    /// </summary>
    static Transform PanelRoot(Canvas panel)
    {
        Transform root = panel.transform;

        while (root.parent != null)
        {
            Transform parent = root.parent;

            if (parent.GetComponent<RectTransform>() == null)
                break;
            if (parent.GetComponent<Canvas>() != null)
                break;
            if (parent.GetComponentsInChildren<Canvas>(true).Length > 1)
                break;
            if (parent.parent == null)
                break;

            root = parent;
        }

        return root;
    }

    static Camera FindCamera()
    {
        // The rig usually holds three cameras (centre, left eye, right eye) and two of them can
        // carry the MainCamera tag, so an explicit search is safer than Camera.main.
        Camera fallback = null;

        foreach (Camera cam in Camera.allCameras)
        {
            if (cam == null || !cam.isActiveAndEnabled)
                continue;
            if (cam.targetTexture != null)
                continue;

            string name = cam.name.ToLowerInvariant();
            if (name.Contains("pointer"))
                continue;

            if (name.Contains("centereye") || name.Contains("center eye"))
                return cam;

            if (name.Contains("main camera") || name.Contains("head"))
            {
                if (fallback == null)
                    fallback = cam;
            }
            else if (fallback == null)
            {
                fallback = cam;
            }
        }

        return fallback;
    }

    /// <summary>
    /// The biggest real panel in the scene: a world-space canvas with visible text or images,
    /// not part of the rig and not the scene change widget.
    /// </summary>
    static Canvas FindPanel(Camera cam)
    {
        Canvas best = null;
        float bestArea = 0f;
        Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;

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

            string path = PathOf(c.transform);
            string lower = path.ToLowerInvariant();

            if (lower.Contains("scene change"))
            {
                Debug.Log(Prefix + "  skip '" + path + "' (scene change widget)");
                continue;
            }

            if (cam != null && rect.IsChildOf(cam.transform.root))
            {
                Debug.Log(Prefix + "  skip '" + path + "' (belongs to the player)");
                continue;
            }

            float area = Mathf.Abs(rect.rect.width * rect.lossyScale.x * rect.rect.height * rect.lossyScale.y);
            int graphics = CountVisibleGraphics(c.transform);
            Vector3 center = rect.TransformPoint(rect.rect.center);
            float away = Vector3.Distance(new Vector3(center.x, 0f, center.z),
                                          new Vector3(eye.x, 0f, eye.z));

            Debug.Log(Prefix + "  canvas '" + path + "' area=" + area.ToString("0.00")
                      + "m2 graphics=" + graphics
                      + " centre=(" + Fmt(center) + ") away=" + away.ToString("0.00") + "m");

            if (area < MinPanelArea || graphics < MinPanelGraphics || away > MaxPanelDistance)
                continue;

            if (area > bestArea)
            {
                bestArea = area;
                best = c;
            }
        }

        return best;
    }

    /// <summary>Counts the visible UI elements (text, images) under a transform.</summary>
    static int CountVisibleGraphics(Transform t)
    {
        int count = 0;

        foreach (MonoBehaviour mb in t.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null || !mb.isActiveAndEnabled)
                continue;

            // TextMeshPro labels and Unity UI images both come from UnityEngine.UI.Graphic.
            // Checking base type names avoids a hard reference to other assemblies.
            for (System.Type type = mb.GetType(); type != null; type = type.BaseType)
            {
                if (type.Name == "Graphic")
                {
                    count++;
                    break;
                }
            }
        }

        return count;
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
