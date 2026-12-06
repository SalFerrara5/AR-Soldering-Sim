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
    /// This component waits until everything has started, then toggles such a module off
    /// and on once, which is exactly the path that makes the SDK create the camera.
    /// It also reports scenes that still contain more than one module (the SDK allows
    /// only one, and a second silently steals the static instance).
    ///
    /// Installs itself automatically in every scene: no GameObject, no prefab and no
    /// scene edit required. Delete this file when you no longer need it.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class PointableCanvasModuleFix : MonoBehaviour
    {
        const string Prefix = "[ARSP] ";
        const int AttemptFrames = 120;

        static PointableCanvasModuleFix _instance;
        static bool _warnedMultiple;
        int _framesLeft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null)
                return;

            var go = new GameObject("~PointableCanvasModuleFix");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PointableCanvasModuleFix>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            _instance._framesLeft = AttemptFrames;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _warnedMultiple = false;
            if (_instance != null)
                _instance._framesLeft = AttemptFrames;
        }

        void Update()
        {
            if (_framesLeft <= 0)
                return;

            _framesLeft--;

            try
            {
                Apply();
            }
            catch (Exception e)
            {
                _framesLeft = 0;
                Debug.LogWarning(Prefix + "fix failed: " + e.GetType().Name + " " + e.Message);
            }
        }

        static void Apply()
        {
            int modules = 0;
            bool stillMissing = false;

            foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Name != "PointableCanvasModule")
                    continue;

                if (!mb.enabled)
                    continue;

                modules++;

                if (ReadField(mb, "_pointerEventCamera") is Camera)
                    continue;

                // Build the camera the SDK would have built in OnEnable and hand it over.
                // Toggling the component instead depends on Start having run first, and it
                // throws inside BaseInputModule.OnDisable when the module has no EventSystem.
                var cam = mb.gameObject.AddComponent<Camera>();
                cam.nearClipPlane = 0.1f;
                cam.enabled = false;

                if (SetField(mb, "_pointerEventCamera", cam))
                {
                    Debug.Log(Prefix + "created the pointer camera for " + PathOf(mb.transform)
                              + " (UI selection repaired)");
                }
                else
                {
                    UnityEngine.Object.Destroy(cam);
                    stillMissing = true;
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

            if (!stillMissing)
            {
                // Everything that exists has a camera; stop trying.
                if (_instance != null)
                    _instance._framesLeft = 0;
            }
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
