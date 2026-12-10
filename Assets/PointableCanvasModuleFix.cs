using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARSolder.Diagnostics
{
    /// <summary>
    /// Restores UI selection when a PointableCanvasModule never builds its pointer camera.
    ///
    /// Why this happens (com.meta.xr.sdk.interaction, PointableCanvasModule.cs):
    ///   protected override void OnEnable()
    ///   {
    ///       base.OnEnable();
    ///       if (_started)                      // &lt;-- false on the first enable
    ///       {
    ///           _pointerEventCamera = gameObject.AddComponent&lt;Camera&gt;();
    ///           ...
    ///       }
    ///   }
    /// The camera is created *only* in OnEnable, and only once Start has already run.
    /// A module that is enabled for the whole scene never passes that test, so
    /// _pointerEventCamera stays null, and UpdateRaycasts / UpdatePointerEventData then
    /// throw a NullReferenceException for every pointer - no hover, no clicks, no
    /// selection, with no obvious error unless you look for it.
    ///
    /// This component gives such a module a pointer camera of its own, on a separate object.
    /// It must NOT be the module's GameObject: the SDK moves this camera to the pointer, and
    /// when the module sits on a UI panel that move drags the panel to a new spot as soon as
    /// a hand comes near. It also reports scenes with more than one module (the SDK allows
    /// only one, and a second silently steals the static instance).
    ///
    /// Installs itself automatically in every scene: no GameObject, no prefab and no
    /// scene edit required. Delete this file when you no longer need it.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class PointableCanvasModuleFix : MonoBehaviour
    {
        const string Prefix = "[ARSP] ";

        static PointableCanvasModuleFix _instance;
        static bool _warnedMultiple;
        static Camera _pointerCamera;
        float _timer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null)
                return;

            var go = new GameObject("~PointableCanvasModuleFix");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PointableCanvasModuleFix>();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _warnedMultiple = false;
        }

        void Update()
        {
            // Fast at first (the module is made in Start), then a slow watchdog: a module that
            // is turned off and on again rebuilds its camera on its own GameObject.
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f)
                return;

            _timer = Time.time < 30f ? 0.25f : 2f;

            try
            {
                Apply();
            }
            catch (Exception e)
            {
                _timer = 2f;
                Debug.LogWarning(Prefix + "fix failed: " + e.GetType().Name + " " + e.Message);
            }
        }

        static void Apply()
        {
            int modules = 0;

            foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Name != "PointableCanvasModule")
                    continue;

                if (!mb.enabled)
                    continue;

                modules++;

                var current = ReadField(mb, "_pointerEventCamera") as Camera;

                // Good state: a camera that lives on its own object. The SDK moves this camera
                // to the pointer, so it must never be the module's GameObject (that GameObject
                // is often a UI panel) or the panel jumps when a hand comes near.
                if (current != null && current.gameObject != mb.gameObject)
                    continue;

                if (current != null)
                {
                    Debug.Log(Prefix + "the SDK built its pointer camera on " + PathOf(mb.transform)
                              + "; moving it to its own object so the panel cannot jump");
                    UnityEngine.Object.Destroy(current);
                }

                Camera cam = GetPointerCamera();

                if (SetField(mb, "_pointerEventCamera", cam))
                {
                    Debug.Log(Prefix + "pointer camera ready for " + PathOf(mb.transform)
                              + " (UI selection repaired)");
                }
                else
                {
                    Debug.LogWarning(Prefix + "could not assign the pointer camera for " + PathOf(mb.transform));
                }
            }

            if (modules > 1 && !_warnedMultiple)
            {
                _warnedMultiple = true;
                Debug.LogWarning(Prefix + "this scene still has " + modules
                                 + " PointableCanvasModule components; the SDK keeps only one static instance, "
                                 + "so canvases can register with a module that never processes. "
                                 + "Leave exactly one (Tools > AR Solder > Fix This Scene disables the extras).");
            }

        }

        static Camera GetPointerCamera()
        {
            if (_pointerCamera != null)
                return _pointerCamera;

            var go = new GameObject("~PointableCanvasPointerCamera");
            DontDestroyOnLoad(go);
            _pointerCamera = go.AddComponent<Camera>();
            _pointerCamera.nearClipPlane = 0.1f;
            _pointerCamera.enabled = false;
            return _pointerCamera;
        }

        static object ReadField(object target, string name)
        {
            if (target == null)
                return null;

            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (f != null)
                    return f.GetValue(target);
                t = t.BaseType;
            }
            return null;
        }

        static bool SetField(object target, string name, object value)
        {
            if (target == null)
                return false;

            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (f != null)
                {
                    f.SetValue(target, value);
                    return true;
                }
                t = t.BaseType;
            }
            return false;
        }

        static string PathOf(Transform t)
        {
            if (t == null)
                return "<null>";

            string path = t.name;
            Transform p = t.parent;
            while (p != null)
            {
                path = p.name + "/" + path;
                p = p.parent;
            }
            return path;
        }
    }
}
