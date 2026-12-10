using System.Collections.Generic;
using System.Text;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Device-only probe for the UI input path. It writes one line for every pointer event that
/// reaches the PointableCanvasModule, one line for every interactor state change, and a
/// snapshot every five seconds.
///
/// All lines start with [ARSI]. Read them on the headset with:
///   adb logcat -s Unity
/// </summary>
public class InteractionProbe : MonoBehaviour
{
    const string P = "[ARSI] ";

    static InteractionProbe _instance;

    readonly Dictionary<MonoBehaviour, InteractorState> _states = new Dictionary<MonoBehaviour, InteractorState>();
    readonly List<MonoBehaviour> _interactors = new List<MonoBehaviour>();

    float _nextScan;
    float _nextSnapshot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (_instance != null)
            return;

        var go = new GameObject("~InteractionProbe");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<InteractionProbe>();
    }

    void OnEnable()
    {
        PointableCanvasModule.WhenHoverStarted += OnHoverStarted;
        PointableCanvasModule.WhenHoverEnded += OnHoverEnded;
        PointableCanvasModule.WhenSelectStarted += OnSelectStarted;
        PointableCanvasModule.WhenSelectEnded += OnSelectEnded;
        PointableCanvasModule.WhenSelectCancelled += OnSelectCancelled;

        LogLine("probe started");
    }

    void OnDisable()
    {
        PointableCanvasModule.WhenHoverStarted -= OnHoverStarted;
        PointableCanvasModule.WhenHoverEnded -= OnHoverEnded;
        PointableCanvasModule.WhenSelectStarted -= OnSelectStarted;
        PointableCanvasModule.WhenSelectEnded -= OnSelectEnded;
        PointableCanvasModule.WhenSelectCancelled -= OnSelectCancelled;
    }

    void Update()
    {
        if (Time.unscaledTime >= _nextScan)
        {
            _nextScan = Time.unscaledTime + 1f;
            Rescan();
        }

        foreach (MonoBehaviour mb in _interactors)
        {
            CheckState(mb);
        }

        if (Time.unscaledTime >= _nextSnapshot)
        {
            _nextSnapshot = Time.unscaledTime + 5f;
            Snapshot();
        }
    }

    // ------------------------------------------------------------------

    void Rescan()
    {
        _interactors.Clear();

        foreach (RayInteractor ray in UnityEngine.Object.FindObjectsByType<RayInteractor>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            _interactors.Add(ray);

        foreach (PokeInteractor poke in UnityEngine.Object.FindObjectsByType<PokeInteractor>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            _interactors.Add(poke);
    }

    void CheckState(MonoBehaviour mb)
    {
        var interactor = mb as IInteractorView;
        if (interactor == null)
            return;

        InteractorState state = interactor.State;
        InteractorState previous;
        if (_states.TryGetValue(mb, out previous) && previous == state)
            return;

        _states[mb] = state;
        LogLine("state " + Performer(mb) + " : " + previous + " -> " + state
                + (interactor.HasSelectedInteractable ? "  selected=yes" : "  selected=no"));
    }

    void Snapshot()
    {
        var sb = new StringBuilder();
        sb.AppendLine(P + "snapshot  scene=" + SceneManager.GetActiveScene().name);

        EventSystem current = EventSystem.current;
        sb.AppendLine(P + "  EventSystem.current = " + (current != null ? PathOf(current) : "null"));

        foreach (EventSystem es in UnityEngine.Object.FindObjectsByType<EventSystem>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool hasModule = es.GetComponent<PointableCanvasModule>() != null;
            sb.AppendLine(P + "  EventSystem " + PathOf(es) + "  active=" + es.gameObject.activeInHierarchy
                          + "  enabled=" + es.enabled + "  pointableCanvasModule=" + hasModule);
        }

        foreach (PointableCanvas pc in UnityEngine.Object.FindObjectsByType<PointableCanvas>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            sb.AppendLine(P + "  PointableCanvas " + PathOf(pc)
                          + "  enabled=" + pc.enabled + "  canvas=" + (pc.Canvas != null ? pc.Canvas.name : "null"));
        }

        sb.AppendLine(P + "  controllers = " + OVRInput.GetConnectedControllers());
        sb.Append(P + "  interactors = " + _interactors.Count);

        Debug.Log(sb.ToString());
    }

    // ------------------------------------------------------------------

    void OnHoverStarted(PointableCanvasEventArgs e) { LogLine("hover started  " + Describe(e)); }
    void OnHoverEnded(PointableCanvasEventArgs e) { LogLine("hover ended    " + Describe(e)); }
    void OnSelectStarted(PointableCanvasEventArgs e) { LogLine("SELECT started " + Describe(e)); }
    void OnSelectEnded(PointableCanvasEventArgs e) { LogLine("select ended   " + Describe(e)); }
    void OnSelectCancelled(PointableCanvasEventArgs e) { LogLine("select cancel  " + Describe(e)); }

    static string Describe(PointableCanvasEventArgs e)
    {
        if (e == null)
            return "?";

        return (e.Canvas != null ? e.Canvas.name : "no canvas")
               + "  hovered=" + (e.Hovered != null ? e.Hovered.name : "none");
    }

    static string Performer(MonoBehaviour mb)
    {
        return mb.GetType().Name + " " + PathOf(mb);
    }

    static string PathOf(Component c)
    {
        if (c == null)
            return "?";

        Transform t = c.transform;
        var parts = new List<string>();
        while (t != null)
        {
            parts.Insert(0, t.name);
            t = t.parent;
        }

        string path = string.Join("/", parts);
        if (!(c is Transform))
            path = path + " (" + c.GetType().Name + ")";
        return path;
    }

    static void LogLine(string message)
    {
        Debug.Log(P + message);
    }
}
