#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ARSolder.Diagnostics
{
    /// <summary>
    /// Read-only report plus an Undo-safe fixer for Interaction SDK hand rays.
    ///
    /// Menu: Tools > AR Solder > Diagnose Hand Rays      (changes nothing)
    /// Menu: Tools > AR Solder > Fix Hand Rays           (Undo-able, hand rays only)
    ///
    /// Everything Meta-specific is reached through reflection/type-name matching,
    /// so this file compiles even if the SDK is updated or renamed.
    /// </summary>
    public static class HandRayDiagnostics
    {
        const string MenuRoot = "Tools/AR Solder/";

        [MenuItem(MenuRoot + "Diagnose Hand Rays")]
        public static void Diagnose()
        {
            var sb = new StringBuilder();
            var scene = SceneManager.GetActiveScene();

            sb.AppendLine("=== AR Solder: hand ray diagnostics ===");
            sb.AppendLine("Scene: " + scene.name + "    Play mode: " + Application.isPlaying);
            sb.AppendLine("(This report changes nothing.)");
            sb.AppendLine();

            var rayInteractors = new List<MonoBehaviour>();
            var groups = new List<MonoBehaviour>();
            var hands = new List<MonoBehaviour>();

            foreach (var mb in AllBehaviours())
            {
                string typeName = mb.GetType().Name;
                if (typeName.EndsWith("RayInteractor", StringComparison.Ordinal))
                    rayInteractors.Add(mb);
                else if (typeName.EndsWith("InteractorGroup", StringComparison.Ordinal))
                    groups.Add(mb);
                else if (typeName == "Hand")
                    hands.Add(mb);
            }

            sb.AppendLine("--- Ray interactors: " + rayInteractors.Count);
            if (rayInteractors.Count == 0)
                sb.AppendLine("  PROBLEM: none in this scene. Nothing here can cast an Interaction SDK ray.");
            foreach (var ri in rayInteractors)
                ReportRayInteractor(sb, ri, groups);

            sb.AppendLine();
            sb.AppendLine("--- Interactor groups: " + groups.Count);
            if (groups.Count == 0)
                sb.AppendLine("  PROBLEM: none found. A RayInteractor must be listed in a group to hover/select.");
            foreach (var g in groups)
                ReportGroup(sb, g);

            sb.AppendLine();
            sb.AppendLine("--- Hands (Interaction SDK 'Hand'): " + hands.Count);
            if (hands.Count == 0)
                sb.AppendLine("  PROBLEM: no Hand component found; hand interactors have nothing to read.");
            foreach (var h in hands)
                ReportHand(sb, h);

            sb.AppendLine();
            ReportUi(sb);

            sb.AppendLine();
            sb.AppendLine("What a healthy setup looks like:");
            sb.AppendLine("  * one *HandRayInteractor per hand, activeInHierarchy = True, enabled = True");
            sb.AppendLine("  * that same interactor listed in its hand's *InteractorGroup");
            sb.AppendLine("  * in Play mode on device: IsConnected = True, IsPointerPoseValid = True");

            Debug.Log(sb.ToString());
        }

        [MenuItem(MenuRoot + "Fix Hand Rays (undo-able)")]
        public static void FixHandRays()
        {
            int activated = 0;
            grouped = 0;

            var groups = new List<MonoBehaviour>();
            foreach (var mb in AllBehaviours())
            {
                if (mb.GetType().Name.EndsWith("InteractorGroup", StringComparison.Ordinal))
                    groups.Add(mb);
            }

            foreach (var mb in AllBehaviours())
            {
                string typeName = mb.GetType().Name;
                if (!typeName.EndsWith("RayInteractor", StringComparison.Ordinal))
                    continue;

                // Only touch hand rays; controller rays are left exactly as they are.
                if (!LooksLikeHandRay(mb))
                    continue;

                // 1. Make sure the interactor GameObject and its ancestors are on.
                Transform t = mb.transform;
                var inactive = new List<GameObject>();
                while (t != null)
                {
                    if (!t.gameObject.activeSelf)
                        inactive.Add(t.gameObject);
                    t = t.parent;
                }
                for (int i = inactive.Count - 1; i >= 0; i--)
                {
                    Undo.RecordObject(inactive[i], "Enable hand ray interactor");
                    inactive[i].SetActive(true);
                    activated++;
                }

                // 2. Make sure the interactor is registered in a group.
                if (RegisterInNearestGroup(mb, groups))
                    grouped++;
            }

            Debug.Log("AR Solder: enabled " + activated + " inactive object(s) and registered "
                      + grouped + " hand ray interactor(s). Undo with Ctrl+Z. Re-run "
                      + "'Diagnose Hand Rays' to verify.");
        }

        static int grouped;

        // ------------------------------------------------------------------

        static void ReportRayInteractor(StringBuilder sb, MonoBehaviour ri, List<MonoBehaviour> groups)
        {
            sb.AppendLine("  * " + PathOf(ri.transform) + "   [" + ri.GetType().Name + "]");
            sb.AppendLine("      activeSelf=" + ri.gameObject.activeSelf
                          + "  activeInHierarchy=" + ri.gameObject.activeInHierarchy
                          + "  componentEnabled=" + ri.enabled);

            var blocker = FirstInactiveAncestor(ri.transform.parent);
            if (blocker != null)
                sb.AppendLine("      PROBLEM: hidden by inactive ancestor '" + PathOf(blocker) + "'");

            var handRef = FindHandRef(ri);
            var hand = handRef != null ? ReadObjectField(handRef, "_hand") : null;
            sb.AppendLine("      handRef = " + (handRef != null ? "yes" : "NO")
                          + "   hand = " + (hand != null ? PathOf(((Component)hand).transform) : "<null>")
                          + (Application.isPlaying && handRef != null
                              ? "   isConnected=" + ReadBoolProperty(handRef, "IsConnected")
                                + "  isPointerPoseValid=" + ReadBoolProperty(handRef, "IsPointerPoseValid")
                              : string.Empty));

            bool registered = false;
            foreach (var g in groups)
            {
                var list = InteractorList(g);
                if (list == null) continue;
                foreach (var item in list)
                {
                    if (ReferenceEquals(item, ri)) { registered = true; break; }
                }
            }
            sb.AppendLine("      registered in an interactor group = " + (registered ? "yes" : "NO"));
        }

        static void ReportGroup(StringBuilder sb, MonoBehaviour g)
        {
            sb.AppendLine("  * " + PathOf(g.transform) + "   [" + g.GetType().Name + "]"
                          + "  activeInHierarchy=" + g.gameObject.activeInHierarchy);
            var list = InteractorList(g);
            if (list == null)
            {
                sb.AppendLine("      could not read the interactor list with reflection");
                return;
            }
            int n = 0;
            foreach (var item in list)
            {
                n++;
                var c = item as Component;
                sb.AppendLine("      [" + (n - 1) + "] " + (c != null ? c.GetType().Name + "  " + PathOf(c.transform) : "null"));
            }
            if (n == 0)
                sb.AppendLine("      PROBLEM: list is empty");
        }

        static void ReportHand(StringBuilder sb, MonoBehaviour h)
        {
            sb.AppendLine("  * " + PathOf(h.transform));
            if (!Application.isPlaying)
            {
                sb.AppendLine("      (enter Play mode to see IsConnected / IsHighConfidence / IsPointerPoseValid)");
                return;
            }
            sb.AppendLine("      IsConnected=" + ReadBoolProperty(h, "IsConnected")
                          + "  IsHighConfidence=" + ReadBoolProperty(h, "IsHighConfidence")
                          + "  IsPointerPoseValid=" + ReadBoolProperty(h, "IsPointerPoseValid"));
        }

        static void ReportUi(StringBuilder sb)
        {
            int eventSystems = 0, withModule = 0;
            foreach (var mb in AllBehaviours())
            {
                string typeName = mb.GetType().Name;
                if (typeName == "EventSystem")
                {
                    eventSystems++;
                    foreach (var other in mb.GetComponents<MonoBehaviour>())
                    {
                        if (other.GetType().Name.EndsWith("PointableCanvasModule", StringComparison.Ordinal))
                        {
                            withModule++;
                            break;
                        }
                    }
                }
            }
            sb.AppendLine("--- UI plumbing");
            sb.AppendLine("  EventSystem components: " + eventSystems
                          + "   with PointableCanvasModule: " + withModule);
            if (eventSystems > 0 && withModule == 0)
                sb.AppendLine("  PROBLEM: no PointableCanvasModule on any EventSystem; canvas clicks cannot be routed.");

            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool hasRaycaster = canvas.GetComponent<GraphicRaycaster>() != null;
                sb.AppendLine("  Canvas '" + PathOf(canvas.transform) + "' (" + canvas.renderMode
                              + ")  GraphicRaycaster=" + (hasRaycaster ? "yes" : "NO"));
            }
        }

        // ------------------------------------------------------------------

        static IEnumerable<MonoBehaviour> AllBehaviours()
        {
            return UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        static bool LooksLikeHandRay(MonoBehaviour mb)
        {
            // A HandRef sitting next to the interactor is the reliable signal.
            if (FindHandRef(mb) != null)
                return true;

            string name = mb.gameObject.name.ToLowerInvariant();
            string parentName = mb.transform.parent != null
                ? mb.transform.parent.name.ToLowerInvariant()
                : string.Empty;

            if (name.Contains("controller") || parentName.Contains("controller"))
                return false;

            return name.Contains("hand") || parentName.Contains("hand");
        }

        static bool RegisterInNearestGroup(MonoBehaviour ri, List<MonoBehaviour> groups)
        {
            foreach (var g in groups)
            {
                // Only the group the interactor actually lives under, so the left
                // ray can never be registered into the right hand's group.
                if (!IsAncestorOf(g.transform, ri.transform))
                    continue;

                var field = FindListField(g);
                if (field == null)
                    continue;

                var list = field.GetValue(g) as IList;
                if (list == null || list.Contains(ri))
                    continue;

                Undo.RecordObject(g, "Register hand ray interactor");
                list.Add(ri);
                EditorUtility.SetDirty(g);
                return true;
            }
            return false;
        }

        static IEnumerable InteractorList(MonoBehaviour group)
        {
            var prop = group.GetType().GetProperty("Interactors",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (prop != null)
            {
                var value = prop.GetValue(group) as IEnumerable;
                if (value != null) return value;
            }
            var field = FindListField(group);
            return field != null ? (IEnumerable)field.GetValue(group) : null;
        }

        static FieldInfo FindListField(MonoBehaviour group)
        {
            Type t = group.GetType();
            while (t != null)
            {
                var field = t.GetField("_interactors",
                    BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (field != null && typeof(IList).IsAssignableFrom(field.FieldType))
                    return field;
                t = t.BaseType;
            }
            return null;
        }

        static MonoBehaviour FindHandRef(MonoBehaviour owner)
        {
            foreach (var mb in owner.GetComponents<MonoBehaviour>())
            {
                if (mb != null && mb.GetType().Name.EndsWith("HandRef", StringComparison.Ordinal))
                    return mb;
            }
            return null;
        }

        static UnityEngine.Object ReadObjectField(MonoBehaviour mb, string fieldName)
        {
            Type t = mb.GetType();
            while (t != null)
            {
                var field = t.GetField(fieldName,
                    BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (field != null)
                    return field.GetValue(mb) as UnityEngine.Object;
                t = t.BaseType;
            }
            return null;
        }

        static string ReadBoolProperty(MonoBehaviour mb, string propertyName)
        {
            var prop = mb.GetType().GetProperty(propertyName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (prop == null || prop.PropertyType != typeof(bool))
                return "n/a";
            return prop.GetValue(mb).ToString();
        }

        static bool IsAncestorOf(Transform possibleAncestor, Transform child)
        {
            Transform t = child;
            while (t != null)
            {
                if (t == possibleAncestor) return true;
                t = t.parent;
            }
            return false;
        }

        static Transform FirstInactiveAncestor(Transform t)
        {
            while (t != null)
            {
                if (!t.gameObject.activeSelf) return t;
                t = t.parent;
            }
            return null;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            while (t != null)
            {
                parts.Add(t.gameObject.name);
                t = t.parent;
            }
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }
    }
}
#endif
