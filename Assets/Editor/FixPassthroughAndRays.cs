#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace ARSolder.Diagnostics
{
    /// <summary>
    /// Repairs passthrough and UI raycasting in the enabled build scenes.
    ///
    /// Passthrough: one enabled OVRPassthroughLayer, OVRManager.isInsightPassthroughEnabled
    /// on, black clear colour on the XR camera.
    /// UI rays: exactly one EventSystem with one enabled PointableCanvasModule, and hand ray
    /// interactors active and registered in their interactor group.
    ///
    /// Menu: Tools > AR Solder > Fix Passthrough + Rays (all build scenes)
    ///       Tools > AR Solder > Fix Passthrough + Rays (this scene)
    /// Headless: -executeMethod ARSolder.Diagnostics.FixPassthroughAndRays.RunAll
    /// </summary>
    public static class FixPassthroughAndRays
    {
        const string MenuRoot = "Tools/AR Solder/";
        const string PassthroughRootName = "[Passthrough]";

        [MenuItem(MenuRoot + "Fix Passthrough + Rays (this scene)")]
        public static void FixCurrent()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("AR Solder: exit Play mode first.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogWarning("AR Solder: no scene is open.");
                return;
            }

            var log = new StringBuilder();
            log.AppendLine("=== AR Solder: fix passthrough + rays, scene '" + scene.name + "' ===");
            log.AppendLine("-- before --");
            EnvironmentReport.ReportScene(log);

            bool changed = FixScene(scene, log);

            log.AppendLine("-- after --");
            EnvironmentReport.ReportScene(log);

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                log.AppendLine("Scene changed. Ctrl+S to save, Ctrl+Z to undo.");
            }
            else
            {
                log.AppendLine("Nothing needed changing.");
            }

            Debug.Log(log.ToString());
        }

        [MenuItem(MenuRoot + "Fix Passthrough + Rays (all build scenes)")]
        public static void RunAll()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("AR Solder: exit Play mode first.");
                return;
            }

            RemoveStaleXrConfig();

            var paths = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s != null && s.enabled)
                    paths.Add(s.path);

            if (paths.Count == 0)
            {
                Debug.LogWarning("AR Solder: no enabled scenes in Build Settings.");
                return;
            }

            var summary = new StringBuilder();
            summary.AppendLine("ARFIX === passthrough + ray fix, " + paths.Count + " build scenes ===");

            int changedScenes = 0;
            int failedScenes = 0;

            foreach (string path in paths)
            {
                var log = new StringBuilder();
                log.AppendLine();
                log.AppendLine("ARFIX --- " + path);

                try
                {
                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    log.AppendLine("-- before --");
                    EnvironmentReport.ReportScene(log);

                    bool changed = FixScene(scene, log);

                    log.AppendLine("-- after --");
                    EnvironmentReport.ReportScene(log);

                    if (changed)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                        changedScenes++;
                        log.AppendLine("ARFIX SAVED " + path);
                    }
                    else
                    {
                        log.AppendLine("ARFIX unchanged " + path);
                    }
                }
                catch (Exception e)
                {
                    failedScenes++;
                    log.AppendLine("ARFIX FAILED " + path + " : " + e.GetType().Name + " " + e.Message);
                }

                summary.Append(log);
            }

            summary.AppendLine();
            summary.AppendLine("ARFIX === done. changed=" + changedScenes + " failed=" + failedScenes + " ===");
            Debug.Log(summary.ToString());
        }

        /// <summary>
        /// Drop the build settings entry that points at the Oculus XR plugin settings asset once
        /// that plugin is not installed any more. The asset keeps a missing script otherwise.
        /// </summary>
        static void RemoveStaleXrConfig()
        {
            const string key = "Unity.XR.Oculus.Settings";

            bool hasOculusPackage = false;
            foreach (UnityEditor.PackageManager.PackageInfo package
                     in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (package.name == "com.unity.xr.oculus")
                {
                    hasOculusPackage = true;
                    break;
                }
            }

            if (hasOculusPackage)
                return;

            EditorBuildSettings.RemoveConfigObject(key);
            Debug.Log("ARFIX removed stale build setting '" + key + "' (Oculus XR plugin is not installed)");
        }

        // ------------------------------------------------------------------

        static bool FixScene(Scene scene, StringBuilder log)
        {
            bool changed = false;

            changed |= FixPassthrough(log);
            changed |= FixUiRouting(log);

            // Hand ray interactors: enable them and register them in their group.
            HandRayDiagnostics.FixHandRays();

            return changed;
        }

        static bool FixPassthrough(StringBuilder log)
        {
            bool changed = false;

            Type layerType = FindType("OVRPassthroughLayer");
            Type managerType = FindType("OVRManager");

            if (layerType == null)
            {
                log.AppendLine("ARFIX ! OVRPassthroughLayer type not found (SDK missing?)");
                return false;
            }

            // ---- OVRManager has to want passthrough ----
            UnityEngine.Object manager = null;
            if (managerType != null)
            {
                UnityEngine.Object[] managers = UnityEngine.Object.FindObjectsByType(
                    managerType, FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (managers.Length > 0)
                    manager = managers[0];
            }

            if (manager == null)
            {
                log.AppendLine("ARFIX ! no OVRManager in this scene - the XR rig prefab has no OVRManager");
            }
            else
            {
                var so = new SerializedObject(manager);
                SerializedProperty prop = so.FindProperty("isInsightPassthroughEnabled");
                if (prop == null)
                {
                    log.AppendLine("ARFIX ! OVRManager has no isInsightPassthroughEnabled field");
                }
                else if (!prop.boolValue)
                {
                    if (!Application.isBatchMode)
                        Undo.RecordObject(manager, "Enable insight passthrough");
                    prop.boolValue = true;
                    so.ApplyModifiedProperties();
                    changed = true;
                    log.AppendLine("ARFIX + OVRManager.isInsightPassthroughEnabled = true");
                }
            }

            // ---- At least one enabled passthrough layer ----
            UnityEngine.Object[] layers = UnityEngine.Object.FindObjectsByType(
                layerType, FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (layers.Length == 0)
            {
                var go = new GameObject(PassthroughRootName);
                if (!Application.isBatchMode)
                    Undo.RegisterCreatedObjectUndo(go, "Add passthrough layer");
                Component layer = go.AddComponent(layerType);
                layers = new[] { (UnityEngine.Object)layer };
                changed = true;
                log.AppendLine("ARFIX + created '" + PassthroughRootName + "' with OVRPassthroughLayer");
            }

            foreach (UnityEngine.Object obj in layers)
            {
                var layer = obj as Behaviour;
                if (layer == null)
                    continue;

                if (!layer.enabled)
                {
                    if (!Application.isBatchMode)
                        Undo.RecordObject(layer, "Enable passthrough layer");
                    layer.enabled = true;
                    changed = true;
                    log.AppendLine("ARFIX + enabled passthrough layer on " + EnvironmentReport.PathOf(layer.transform));
                }
            }

            // ---- Black clear colour, or the layer has nothing to show through ----
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (cam == null || !cam.enabled)
                    continue;

                bool isXrCamera = cam.CompareTag("MainCamera")
                                  || cam.name.StartsWith("CenterEye", StringComparison.OrdinalIgnoreCase);
                if (!isXrCamera)
                    continue;

                Color black = new Color(0f, 0f, 0f, 0f);
                if (cam.clearFlags == CameraClearFlags.SolidColor && cam.backgroundColor == black)
                    continue;

                if (!Application.isBatchMode)
                    Undo.RecordObject(cam, "Set camera clear colour for passthrough");
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = black;
                changed = true;
                log.AppendLine("ARFIX + camera '" + EnvironmentReport.PathOf(cam.transform)
                               + "' clear colour set to black for passthrough");
            }

            return changed;
        }

        static bool FixUiRouting(StringBuilder log)
        {
            bool changed = false;

            Type moduleType = FindType("PointableCanvasModule");
            if (moduleType == null)
            {
                log.AppendLine("ARFIX ! PointableCanvasModule type not found (Interaction SDK missing?)");
                return false;
            }

            // ---- Every EventSystem ----
            var eventSystems = new List<EventSystem>();
            foreach (EventSystem es in UnityEngine.Object.FindObjectsByType<EventSystem>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (es != null)
                    eventSystems.Add(es);

            var modules = new List<MonoBehaviour>();
            foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mb != null && mb.GetType() == moduleType)
                    modules.Add(mb);

            // Keep one EventSystem on a plain root object. It must NOT be a canvas and must not
            // sit above one: PointableCanvasModule puts a helper camera on its own GameObject and
            // moves that camera to the pointer. If the module lives on a UI panel, moving the
            // camera moves the panel itself, so the panel jumps when a hand comes near.
            EventSystem keeper = null;
            foreach (EventSystem es in eventSystems)
            {
                if (es.transform.parent != null || IsUiObject(es.gameObject))
                    continue;
                if (keeper == null || (HasComponent(es.gameObject, moduleType) && !HasComponent(keeper.gameObject, moduleType)))
                    keeper = es;
            }

            if (keeper == null)
            {
                var go = new GameObject("EventSystem");
                if (!Application.isBatchMode)
                    Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
                keeper = go.AddComponent<EventSystem>();
                changed = true;
                log.AppendLine("ARFIX + created root EventSystem (no usable root EventSystem in scene)");
            }

            if (keeper != null)
            {
                if (!keeper.gameObject.activeSelf)
                {
                    if (!Application.isBatchMode)
                        Undo.RecordObject(keeper.gameObject, "Enable EventSystem");
                    keeper.gameObject.SetActive(true);
                    changed = true;
                    log.AppendLine("ARFIX + activated EventSystem " + EnvironmentReport.PathOf(keeper.transform));
                }

                if (!keeper.enabled)
                {
                    if (!Application.isBatchMode)
                        Undo.RecordObject(keeper, "Enable EventSystem component");
                    keeper.enabled = true;
                    changed = true;
                    log.AppendLine("ARFIX + enabled EventSystem component " + EnvironmentReport.PathOf(keeper.transform));
                }
            }

            // Remove every other EventSystem. Disabling is not enough: a second system can
            // become EventSystem.current, and its modules then route nothing.
            foreach (EventSystem es in eventSystems)
            {
                if (es == null || es == keeper)
                    continue;
                log.AppendLine("ARFIX - removed duplicate EventSystem " + EnvironmentReport.PathOf(es.transform));
                DestroyNow(es);
                if (es != null)
                    log.AppendLine("ARFIX ! could not remove EventSystem " + EnvironmentReport.PathOf(es.transform));
                changed = true;
            }

            // One module, on the keeper, enabled, exclusive.
            MonoBehaviour module = null;
            if (keeper != null)
            {
                foreach (MonoBehaviour mb in keeper.GetComponents<MonoBehaviour>())
                {
                    if (mb != null && mb.GetType() == moduleType)
                    {
                        module = mb;
                        break;
                    }
                }
            }

            foreach (MonoBehaviour mb in modules)
            {
                if (mb == null || mb == module)
                    continue;
                log.AppendLine("ARFIX - removed duplicate PointableCanvasModule on "
                               + EnvironmentReport.PathOf(mb.transform));
                DestroyNow(mb);
                if (mb != null)
                    log.AppendLine("ARFIX ! could not remove PointableCanvasModule on "
                                   + EnvironmentReport.PathOf(mb.transform));
                changed = true;
            }

            if (keeper != null && module == null)
            {
                module = keeper.gameObject.AddComponent(moduleType) as MonoBehaviour;
                changed = true;
                log.AppendLine("ARFIX + added PointableCanvasModule to " + EnvironmentReport.PathOf(keeper.transform));
            }

            if (module != null)
            {
                if (!module.enabled)
                {
                    if (!Application.isBatchMode)
                        Undo.RecordObject(module, "Enable pointable canvas module");
                    module.enabled = true;
                    changed = true;
                    log.AppendLine("ARFIX + enabled PointableCanvasModule");
                }

                var so = new SerializedObject(module);
                SerializedProperty exclusive = so.FindProperty("_exclusiveMode");
                if (exclusive != null && !exclusive.boolValue)
                {
                    if (!Application.isBatchMode)
                        Undo.RecordObject(module, "Set exclusive mode");
                    exclusive.boolValue = true;
                    so.ApplyModifiedProperties();
                    changed = true;
                    log.AppendLine("ARFIX + PointableCanvasModule exclusive mode on");
                }
            }

            return changed;
        }

        // ------------------------------------------------------------------

        static bool IsUiObject(GameObject go)
        {
            if (go == null)
                return false;
            if (go.GetComponent<RectTransform>() != null || go.GetComponent<Canvas>() != null)
                return true;
            return go.GetComponentsInChildren<Canvas>(true).Length > 0;
        }

        static void DestroyNow(UnityEngine.Object obj)
        {
            if (obj == null)
                return;

            Undo.DestroyObjectImmediate(obj);
            if (obj == null)
                return;

            // Batch mode and prefab instances can leave the object alive; a second, plain
            // DestroyImmediate removes it and records the prefab override on save.
            UnityEngine.Object.DestroyImmediate(obj, true);
        }

        static bool HasComponent(GameObject go, Type type)
        {
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
                if (mb != null && mb.GetType() == type)
                    return true;
            return false;
        }

        static readonly Dictionary<string, Type> TypeCache = new Dictionary<string, Type>();

        static Type FindType(string name)
        {
            Type cached;
            if (TypeCache.TryGetValue(name, out cached))
                return cached;

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException e)
                {
                    types = e.Types;
                }
                catch (Exception)
                {
                    continue;
                }

                if (types == null)
                    continue;

                foreach (Type t in types)
                {
                    if (t != null && t.Name == name && typeof(MonoBehaviour).IsAssignableFrom(t))
                    {
                        TypeCache[name] = t;
                        return t;
                    }
                }
            }

            TypeCache[name] = null;
            return null;
        }
    }
}
#endif
