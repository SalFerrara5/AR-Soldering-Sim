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
    /// One-shot repair for the two structural problems found in this project.
    ///
    /// 1. Several EventSystems per scene. They were added onto the UI panel prefab
    ///    instances, so each panel claims to be the pointer router. Unity only runs the
    ///    modules of EventSystem.current, so which panel wins is decided at runtime.
    ///    Fix: make sure the scene has ONE EventSystem that does not live inside a
    ///    Canvas, give it an enabled PointableCanvasModule in exclusive mode, and
    ///    switch off every other EventSystem / PointableCanvasModule.
    ///
    /// 2. Hand ray interactors that are switched off or missing from their interactor
    ///    group (delegated to HandRayDiagnostics.FixHandRays).
    ///
    /// Menu: Tools > AR Solder > Fix This Scene      (undo-able, does not save)
    /// Menu: Tools > AR Solder > Fix All Scenes      (opens every scene, saves changed ones)
    ///
    /// The batch run saves each scene it changed, so review it with
    ///   git diff --stat
    /// and undo everything with
    ///   git checkout -- Assets/Scenes
    /// </summary>
    public static class FixAllScenes
    {
        const string MenuRoot = "Tools/AR Solder/";
        const string ScenesFolder = "Assets/Scenes";
        const string RootEventSystemName = "EventSystem";
        const string ModuleTypeName = "PointableCanvasModule";

        static Type _moduleType;

        [MenuItem(MenuRoot + "Fix This Scene")]
        public static void FixCurrentScene()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("AR Solder", "Exit Play mode first.", "OK");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogWarning("AR Solder: no scene is open.");
                return;
            }

            var report = new StringBuilder();
            report.AppendLine("=== AR Solder: fixing scene '" + scene.name + "' ===");

            bool changed = FixScene(scene, report);

            if (changed)
                EditorSceneManager.MarkSceneDirty(scene);

            report.AppendLine(changed
                ? "Done. Ctrl+S to save, Ctrl+Z to undo."
                : "Nothing needed changing.");

            Debug.Log(report.ToString());
        }

        [MenuItem(MenuRoot + "Fix All Scenes")]
        public static void FixEveryScene()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("AR Solder", "Exit Play mode first.", "OK");
                return;
            }

            List<string> paths = CollectScenePaths();
            if (paths.Count == 0)
            {
                EditorUtility.DisplayDialog("AR Solder", "No scenes found.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string originalPath = SceneManager.GetActiveScene().path;
            var summary = new StringBuilder();
            int changedScenes = 0;
            int failedScenes = 0;

            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    string path = paths[i];
                    EditorUtility.DisplayProgressBar("AR Solder - fixing scenes",
                        path + "  (" + (i + 1) + "/" + paths.Count + ")",
                        (float)i / paths.Count);

                    var report = new StringBuilder();
                    report.AppendLine("--- " + path);

                    try
                    {
                        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                        bool changed = FixScene(scene, report);

                        if (changed)
                        {
                            EditorSceneManager.MarkSceneDirty(scene);
                            EditorSceneManager.SaveScene(scene);
                            changedScenes++;
                        }

                        summary.Append(report);
                    }
                    catch (Exception e)
                    {
                        failedScenes++;
                        summary.Append(report);
                        summary.AppendLine("  FAILED: " + e.GetType().Name + " " + e.Message);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();

                if (!string.IsNullOrEmpty(originalPath) && System.IO.File.Exists(originalPath))
                    EditorSceneManager.OpenScene(originalPath, OpenSceneMode.Single);
            }

            Debug.Log("AR Solder: batch fix finished. scenes changed=" + changedScenes
                      + " failed=" + failedScenes + "\n" + summary);

            EditorUtility.DisplayDialog("AR Solder",
                "Batch fix finished.\n\nScenes changed: " + changedScenes
                + (failedScenes > 0 ? "\nScenes failed: " + failedScenes : "")
                + "\n\nReview:   git diff --stat"
                + "\nRevert:   git checkout -- Assets/Scenes",
                "OK");
        }

        // ------------------------------------------------------------------

        static bool FixScene(Scene scene, StringBuilder report)
        {
            bool changed = false;

            // ---- hand rays -------------------------------------------------
            HandRayDiagnostics.FixHandRays();
            if (scene.isDirty)
                changed = true;

            // ---- event systems ---------------------------------------------
            var eventSystems = new List<EventSystem>();
            foreach (EventSystem es in UnityEngine.Object.FindObjectsByType<EventSystem>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (es != null)
                    eventSystems.Add(es);
            }

            var modules = new List<MonoBehaviour>();
            foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb != null && mb.GetType().Name == ModuleTypeName)
                    modules.Add(mb);
            }

            if (eventSystems.Count == 0)
            {
                report.AppendLine("  EventSystems: none - nothing to fix");
                return changed;
            }

            report.AppendLine("  EventSystems=" + eventSystems.Count
                              + "  " + ModuleTypeName + "s=" + modules.Count);

            // PointableCanvasModule keeps a static instance that it assigns in Awake, and
            // Unity calls Awake even on a disabled component. So merely disabling a
            // duplicate still lets it steal that instance: the canvases then register with
            // a module that is never updated, and the UI goes completely dead. The
            // duplicates have to be removed, not disabled.
            bool ideal = eventSystems.Count == 1
                         && eventSystems[0] != null
                         && eventSystems[0].enabled
                         && !IsUnderCanvas(eventSystems[0].transform)
                         && modules.Count == 1
                         && modules[0] != null
                         && modules[0].enabled
                         && modules[0].gameObject == eventSystems[0].gameObject;

            if (ideal)
            {
                report.AppendLine("  already one root EventSystem with one module");
                return changed;
            }

            foreach (EventSystem es in eventSystems)
            {
                if (es == null)
                    continue;

                report.AppendLine("  - removed EventSystem from " + PathOf(es.transform));
                Undo.DestroyObjectImmediate(es);
                changed = true;
            }

            foreach (MonoBehaviour module in modules)
            {
                if (module == null)
                    continue;

                report.AppendLine("  - removed " + ModuleTypeName + " from " + PathOf(module.transform));
                Undo.DestroyObjectImmediate(module);
                changed = true;
            }

            var go = new GameObject(RootEventSystemName);
            Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
            go.AddComponent<EventSystem>();

            Type moduleType = GetModuleType();
            if (moduleType != null)
            {
                var created = go.AddComponent(moduleType) as MonoBehaviour;
                if (created != null)
                {
                    EnsureExclusive(created);
                    report.AppendLine("  + created root '" + RootEventSystemName + "' with one " + ModuleTypeName);
                    changed = true;
                }
            }

            if (moduleType == null)
                report.AppendLine("  ! " + ModuleTypeName + " type was not found; EventSystem created without a module");

            return changed;
        }

        // ------------------------------------------------------------------

        static bool EnsureExclusive(MonoBehaviour module)
        {
            var so = new SerializedObject(module);
            SerializedProperty prop = so.FindProperty("_exclusiveMode");
            if (prop == null || prop.boolValue)
                return false;

            Undo.RecordObject(module, "Enable exclusive mode");
            prop.boolValue = true;
            so.ApplyModifiedProperties();
            return true;
        }

        static MonoBehaviour FindModuleOn(GameObject go)
        {
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
            {
                if (mb != null && mb.GetType().Name == ModuleTypeName)
                    return mb;
            }
            return null;
        }

        static bool IsUnderCanvas(Transform t)
        {
            while (t != null)
            {
                if (t.GetComponent<Canvas>() != null)
                    return true;
                t = t.parent;
            }
            return false;
        }

        static Type GetModuleType()
        {
            if (_moduleType != null)
                return _moduleType;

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
                    if (t != null && t.Name == ModuleTypeName && typeof(MonoBehaviour).IsAssignableFrom(t))
                    {
                        _moduleType = t;
                        return t;
                    }
                }
            }

            Debug.LogWarning("AR Solder: could not find the " + ModuleTypeName + " type.");
            return null;
        }

        static List<string> CollectScenePaths()
        {
            var paths = new List<string>();

            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s != null)
                    AddUnique(paths, s.path);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { ScenesFolder }))
                AddUnique(paths, AssetDatabase.GUIDToAssetPath(guid));

            paths.RemoveAll(p => string.IsNullOrEmpty(p)
                                 || !p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase));

            return paths;
        }

        static void AddUnique(List<string> list, string path)
        {
            if (string.IsNullOrEmpty(path))
                return;
            if (!list.Contains(path))
                list.Add(path);
        }

        static string PathOf(Transform t)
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
