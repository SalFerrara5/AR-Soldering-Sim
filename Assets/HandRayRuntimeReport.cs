using System;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARSolder.Diagnostics
{
    /// <summary>
    /// Logs Interaction SDK hand-ray state while the app actually runs on the headset.
    ///
    /// Installs itself automatically in every scene - no GameObject, no prefab, no scene
    /// edit is required. Delete this file when you are done diagnosing.
    ///
    /// Read it with:
    ///   adb logcat -s Unity | grep ARRPT
    ///
    /// Every line starts with ARRPT so it survives logcat filtering.
    /// </summary>
    public class HandRayRuntimeReport : MonoBehaviour
    {
        const string Prefix = "ARRPT ";
        const float FirstWindow = 30f;   // log every 2s for the first 30s
        const float FastInterval = 2f;
        const float SlowInterval = 10f;

        static HandRayRuntimeReport _instance;
        static Transform _rig;
        float _timer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null)
                return;

            var go = new GameObject("~HandRayRuntimeReport");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<HandRayRuntimeReport>();
            Debug.Log(Prefix + "runtime hand ray report installed");
        }

        void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f)
                return;

            _timer = Time.time < FirstWindow ? FastInterval : SlowInterval;

            try
            {
                LogState();
            }
            catch (Exception e)
            {
                Debug.Log(Prefix + "report failed: " + e.GetType().Name + " " + e.Message);
            }
        }

        // ------------------------------------------------------------------

        void LogState()
        {
            var sb = new StringBuilder();
            Line(sb, "=== AR Solder runtime hand ray report ===");
            Line(sb, "t=" + Time.time.ToString("F1") + "s  scene=" + SceneManager.GetActiveScene().name
                     + "  device=" + UnityEngine.SystemInfo.deviceModel);

            LogModalityBlocks(sb);
            LogHandRays(sb);
            LogOvrHands(sb);

            Debug.Log(sb.ToString());
        }

        static void LogModalityBlocks(StringBuilder sb)
        {
            if (_rig == null)
                _rig = FindTransform("OVRComprehensiveInteractionRig");

            if (_rig == null)
            {
                Line(sb, "modality: OVRComprehensiveInteractionRig NOT FOUND in scene");
                return;
            }

            Line(sb, "modality (which branch the rig chose at runtime):");
            LogBranch(sb, "Hand");
            LogBranch(sb, "Hand and No Controller");
            LogBranch(sb, "Controller");
            LogBranch(sb, "Controller and No Hand");
            LogBranch(sb, "Controller and Hand");
        }

        static void LogBranch(StringBuilder sb, string childName)
        {
            var t = FindTransform(childName, _rig);
            if (t == null)
            {
                Line(sb, "  " + childName + ": NOT FOUND");
                return;
            }

            Line(sb, "  " + childName + ": activeInHierarchy=" + t.gameObject.activeInHierarchy
                     + "  activeSelf=" + t.gameObject.activeSelf);
        }

        static void LogHandRays(StringBuilder sb)
        {
            Line(sb, "hand rays:");

            int found = 0;
            foreach (var mb in AllBehaviours())
            {
                if (mb == null)
                    continue;

                string typeName = mb.GetType().Name;
                if (!typeName.EndsWith("RayInteractor", StringComparison.Ordinal))
                    continue;

                string path = PathOf(mb.transform);

                // Match hierarchy segments, not substrings: the hand branch is called
                // "Hand and No Controller", which contains the word Controller.
                bool isHandBranch = false;
                bool isControllerBranch = false;
                foreach (string segment in path.Split('/'))
                {
                    if (segment.StartsWith("Hand", StringComparison.OrdinalIgnoreCase))
                        isHandBranch = true;
                    if (segment.Equals("Controller", StringComparison.OrdinalIgnoreCase))
                        isControllerBranch = true;
                }

                if (!isHandBranch || isControllerBranch)
                    continue;

                found++;

                Line(sb, "  [" + typeName + "] " + path);
                Line(sb, "     activeSelf=" + mb.gameObject.activeSelf
                         + "  activeInHierarchy=" + mb.gameObject.activeInHierarchy
                         + "  enabled=" + mb.enabled);

                LogHandRef(sb, mb);
                LogRayNumbers(sb, mb);
                LogVisuals(sb, mb);
            }

            if (found == 0)
                Line(sb, "  NONE - no hand ray interactor is present in this scene");
        }

        static void LogHandRef(StringBuilder sb, MonoBehaviour ray)
        {
            var handRef = FindHandRef(ray);
            if (handRef == null)
            {
                Line(sb, "     handRef = NONE (no *HandRef component next to the interactor)");
                return;
            }

            var hand = ReadMember(handRef, "_hand");
            Line(sb, "     handRef = " + PathOf(handRef.transform));
            Line(sb, "     hand = " + (hand != null ? PathOf(((Component)hand).transform) : "<null>"));

            if (hand == null)
            {
                Line(sb, "     isConnected=n/a  isPointerPoseValid=n/a   (HandRef has no hand wired)");
                return;
            }

            Line(sb, "     isConnected=" + ReadBool(hand, "IsConnected")
                     + "  isPointerPoseValid=" + ReadBool(hand, "IsPointerPoseValid")
                     + "  isTrackedDataValid=" + ReadBool(hand, "IsTrackedDataValid")
                     + "  isHighConfidence=" + ReadBool(hand, "IsHighConfidence"));

            Pose pose;
            if (TryPointerPose(hand, out pose))
                Line(sb, "     pointerPose pos=" + V(pose.position) + " fwd=" + V(pose.forward));
            else
                Line(sb, "     pointerPose = INVALID (this alone makes hand rays invisible and unusable)");
        }

        static void LogRayNumbers(StringBuilder sb, MonoBehaviour ray)
        {
            object origin = ReadMember(ray, "Origin");
            object forward = ReadMember(ray, "Forward");
            object end = ReadMember(ray, "End");
            object maxLen = ReadMember(ray, "MaxRayLength");

            Line(sb, "     origin=" + (origin is Vector3 o ? V(o) : "n/a")
                     + "  forward=" + (forward is Vector3 f ? V(f) : "n/a")
                     + "  end=" + (end is Vector3 e ? V(e) : "n/a")
                     + "  maxLen=" + (maxLen is float m ? m.ToString("F2") : "n/a"));

            object state = ReadMember(ray, "State");
            object hasCandidate = ReadMember(ray, "HasCandidate");
            object candidate = ReadMember(ray, "Candidate");

            Line(sb, "     state=" + (state != null ? state.ToString() : "n/a")
                     + "  hasCandidate=" + (hasCandidate != null ? hasCandidate.ToString() : "n/a")
                     + "  candidate=" + (candidate is Component c ? PathOf(c.transform) : "<none>"));
        }

        static void LogVisuals(StringBuilder sb, MonoBehaviour ray)
        {
            var lines = ray.GetComponentsInChildren<LineRenderer>(true);
            if (lines == null || lines.Length == 0)
            {
                Line(sb, "     beam: NO LineRenderer under this interactor (ray can never be visible)");
                return;
            }

            for (int i = 0; i < lines.Length; i++)
            {
                var lr = lines[i];
                if (lr == null)
                    continue;

                string shader = "none";
                if (lr.sharedMaterial != null && lr.sharedMaterial.shader != null)
                    shader = lr.sharedMaterial.shader.name;

                string firstLast = "n/a";
                int n = lr.positionCount;
                if (n >= 1)
                {
                    Vector3 a = lr.GetPosition(0);
                    Vector3 b = lr.GetPosition(n - 1);
                    firstLast = V(a) + " -> " + V(b) + "  len=" + Vector3.Distance(a, b).ToString("F3");
                }

                Line(sb, "     beam[" + i + "] " + PathOf(lr.transform)
                         + "  rendererEnabled=" + lr.enabled
                         + "  activeInHierarchy=" + lr.gameObject.activeInHierarchy
                         + "  points=" + n
                         + "  " + firstLast
                         + "  shader=" + shader
                         + "  width=" + lr.widthMultiplier.ToString("F3"));
            }
        }

        static void LogOvrHands(StringBuilder sb)
        {
            bool any = false;
            foreach (var mb in AllBehaviours())
            {
                if (mb == null || mb.GetType().Name != "OVRHand")
                    continue;

                any = true;
                Line(sb, "  OVRHand " + PathOf(mb.transform)
                         + "  isTracked=" + ReadBool(mb, "IsTracked")
                         + "  isPointerPoseValid=" + ReadBool(mb, "IsPointerPoseValid")
                         + "  confidence=" + (ReadMember(mb, "HandConfidence") ?? "n/a"));
            }

            if (!any)
                Line(sb, "  OVRHand: none in scene");
        }

        // ------------------------------------------------------------------

        static void Line(StringBuilder sb, string text)
        {
            sb.Append(Prefix).AppendLine(text);
        }

        static string V(Vector3 v)
        {
            return "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2") + ")";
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

        static bool TryPointerPose(object hand, out Pose pose)
        {
            pose = default(Pose);
            if (hand == null)
                return false;

            var method = hand.GetType().GetMethod("GetPointerPose",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (method == null)
                return false;

            var args = new object[] { null };
            var ok = (bool)method.Invoke(hand, args);
            if (ok && args[0] is Pose p)
            {
                pose = p;
                return true;
            }
            return false;
        }

        static object ReadMember(object target, string name)
        {
            if (target == null)
                return null;

            Type t = target.GetType();
            while (t != null)
            {
                var prop = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (prop != null && prop.GetIndexParameters().Length == 0)
                    return prop.GetValue(target, null);

                var field = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                    return field.GetValue(target);

                t = t.BaseType;
            }
            return null;
        }

        static string ReadBool(object target, string name)
        {
            object v = ReadMember(target, name);
            return v is bool b ? b.ToString() : "n/a";
        }

        static MonoBehaviour[] AllBehaviours()
        {
            return UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        static Transform FindTransform(string name)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t != null && t.name == name)
                    return t;
            }
            return null;
        }

        static Transform FindTransform(string name, Transform root)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name)
                    return all[i];
            }
            return null;
        }

        static string PathOf(Transform t)
        {
            if (t == null)
                return "<null>";

            var sb = new StringBuilder(t.name);
            Transform p = t.parent;
            while (p != null)
            {
                sb.Insert(0, p.name + "/");
                p = p.parent;
            }
            return sb.ToString();
        }
    }
}
