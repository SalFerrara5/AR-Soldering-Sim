#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ARSolder.Diagnostics
{
    /// <summary>
    /// Read-only report of the passthrough and UI-ray setup in every enabled build scene.
    /// Menu: Tools > AR Solder > Report Build Scenes (also runs headless with -executeMethod).
    /// </summary>
    public static class EnvironmentReport
    {
        const string MenuRoot = "Tools/AR Solder/";

        [MenuItem(MenuRoot + "Report Build Scenes")]
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("ARENV === build scene environment report ===");

            var paths = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s != null && s.enabled)
                    paths.Add(s.path);

            foreach (string path in paths)
            {
                try
                {
                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    sb.AppendLine();
                    sb.AppendLine("ARENV --- " + path);
                    ReportScene(sb);
                }
                catch (Exception e)
                {
                    sb.AppendLine("ARENV OPEN FAILED " + path + " : " + e.GetType().Name + " " + e.Message);
                }
            }

            sb.AppendLine();
            sb.AppendLine("ARENV === end ===");
            Debug.Log(sb.ToString());
        }

        public static void ReportScene(StringBuilder sb)
        {
            // Cameras
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                sb.AppendLine("ARENV  CAM " + PathOf(cam.transform)
                              + " enabled=" + cam.enabled
                              + " active=" + cam.gameObject.activeInHierarchy
                              + " clear=" + cam.clearFlags
                              + " bg=" + cam.backgroundColor
                              + " mask=" + cam.cullingMask
                              + " depth=" + cam.depth);
            }

            // EventSystems and their modules
            int eventSystemCount = 0;
            foreach (MonoBehaviour mb in AllBehaviours())
            {
                if (mb == null || mb.GetType().Name != "EventSystem")
                    continue;
                eventSystemCount++;
                var modules = new List<string>();
                foreach (MonoBehaviour other in mb.GetComponents<MonoBehaviour>())
                    if (other != null && other != mb)
                        modules.Add(other.GetType().Name + (other.enabled ? "" : "(off)"));
                sb.AppendLine("ARENV  EVENTSYSTEM " + PathOf(mb.transform)
                              + " enabled=" + mb.enabled
                              + " active=" + mb.gameObject.activeInHierarchy
                              + " uiObject=" + (mb.GetComponent<RectTransform>() != null
                                                || mb.GetComponentsInChildren<Canvas>(true).Length > 0)
                              + " modules=[" + string.Join(",", modules.ToArray()) + "]");
            }
            sb.AppendLine("ARENV  EventSystem total=" + eventSystemCount);

            // Pointable canvas modules anywhere
            foreach (MonoBehaviour mb in AllBehaviours())
            {
                if (mb == null || mb.GetType().Name != "PointableCanvasModule")
                    continue;
                sb.AppendLine("ARENV  PCM " + PathOf(mb.transform)
                              + " enabled=" + mb.enabled
                              + " active=" + mb.gameObject.activeInHierarchy
                              + " exclusive=" + Read(mb, "_exclusiveMode")
                              + " eventSystemOnObject=" + (mb.GetComponent("EventSystem") != null));
            }

            // OVRManager
            foreach (MonoBehaviour mb in AllBehaviours())
            {
                if (mb == null || mb.GetType().Name != "OVRManager")
                    continue;
                sb.AppendLine("ARENV  OVRMANAGER " + PathOf(mb.transform)
                              + " enabled=" + mb.enabled
                              + " insightPassthrough=" + Read(mb, "isInsightPassthroughEnabled")
                              + " mixedReality=" + Read(mb, "enableMixedReality")
                              + " cameraRig=" + PathOf(ReadComponent(mb, "_cameraRig") as Transform));
            }

            // Passthrough layers
            foreach (MonoBehaviour mb in AllBehaviours())
            {
                if (mb == null || mb.GetType().Name != "OVRPassthroughLayer")
                    continue;
                sb.AppendLine("ARENV  PTLAYER " + PathOf(mb.transform)
                              + " enabled=" + mb.enabled
                              + " active=" + mb.gameObject.activeInHierarchy
                              + " overlayType=" + Read(mb, "overlayType")
                              + " hidden=" + Read(mb, "hidden"));
            }

            // Canvas plumbing
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int pointable = 0;
                foreach (MonoBehaviour mb in c.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Name == "PointableCanvas")
                        pointable++;
                sb.AppendLine("ARENV  CANVAS " + PathOf(c.transform)
                              + " renderMode=" + c.renderMode
                              + " graphicRaycaster=" + (c.GetComponent<GraphicRaycaster>() != null)
                              + " pointableCanvas=" + pointable
                              + " active=" + c.gameObject.activeInHierarchy);
            }

            // Interactor groups and ray interactors
            int groups = 0;
            foreach (MonoBehaviour mb in AllBehaviours())
                if (mb != null && mb.GetType().Name.EndsWith("InteractorGroup", StringComparison.Ordinal))
                    groups++;
            sb.AppendLine("ARENV  InteractorGroups=" + groups);

            int rays = 0;
            foreach (MonoBehaviour mb in AllBehaviours())
            {
                if (mb == null)
                    continue;
                string typeName = mb.GetType().Name;
                if (!typeName.Contains("RayInteractor"))
                    continue;
                rays++;
                bool handRef = false;
                bool registered = false;
                foreach (MonoBehaviour other in mb.GetComponents<MonoBehaviour>())
                    if (other != null && other.GetType().Name.EndsWith("HandRef", StringComparison.Ordinal))
                        handRef = true;
                foreach (MonoBehaviour group in AllBehaviours())
                {
                    if (group == null || !group.GetType().Name.EndsWith("InteractorGroup", StringComparison.Ordinal))
                        continue;
                    if (Contains(group, mb))
                    {
                        registered = true;
                        break;
                    }
                }
                sb.AppendLine("ARENV  RAY [" + typeName + "] " + PathOf(mb.transform)
                              + " enabled=" + mb.enabled
                              + " active=" + mb.gameObject.activeInHierarchy
                              + " handRef=" + handRef
                              + " grouped=" + registered);
            }
            sb.AppendLine("ARENV  RayInteractors=" + rays);

            // OVR hands
            foreach (MonoBehaviour mb in AllBehaviours())
            {
                if (mb == null || mb.GetType().Name != "OVRHand")
                    continue;
                sb.AppendLine("ARENV  OVRHAND " + PathOf(mb.transform)
                              + " active=" + mb.gameObject.activeInHierarchy
                              + " enabled=" + mb.enabled);
            }
        }

        // ------------------------------------------------------------------

        static IEnumerable<MonoBehaviour> AllBehaviours()
        {
            return UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        static bool Contains(MonoBehaviour group, MonoBehaviour interactor)
        {
            try
            {
                var list = Read(group, "_interactors") as System.Collections.IEnumerable;
                if (list == null)
                    return false;
                foreach (object item in list)
                    if (ReferenceEquals(item, interactor))
                        return true;
            }
            catch (Exception)
            {
            }
            return false;
        }

        static object Read(object target, string member)
        {
            if (target == null)
                return "n/a";
            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(member, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (f != null)
                {
                    object v = f.GetValue(target);
                    return v ?? "<null>";
                }
                PropertyInfo p = t.GetProperty(member, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.GetIndexParameters().Length == 0)
                {
                    object v = p.GetValue(target, null);
                    return v ?? "<null>";
                }
                t = t.BaseType;
            }
            return "n/a";
        }

        static object ReadComponent(object target, string member)
        {
            object v = Read(target, member);
            return v is Component ? v : null;
        }

        public static string PathOf(Transform t)
        {
            if (t == null)
                return "<null>";
            var parts = new List<string>();
            while (t != null)
            {
                parts.Add(t.name);
                t = t.parent;
            }
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }
    }
}
#endif
