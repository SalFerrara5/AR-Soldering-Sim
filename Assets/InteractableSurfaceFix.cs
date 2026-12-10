using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Repairs Interaction SDK interactables whose surface references are null at runtime.
///
/// On the headset a RayInteractable can reach its Update loop without a Start call (for
/// example when its component is disabled on an active panel). Its SelectSurface stays
/// null, so RayInteractable.Raycast throws a NullReferenceException every frame. That
/// exception aborts the whole interactor group, which means no hand ray, no controller
/// ray and no poke.
///
/// This script runs after every scene load, finds the missing surfaces and fills them
/// from the components already in the scene. It logs every interactable it touched with
/// the prefix [ARSF] so the device log shows what was wrong.
/// </summary>
public static class InteractableSurfaceFix
{
    const string Prefix = "[ARSF] ";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        Run("start");
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Run("scene '" + scene.name + "'");
    }

    static void Run(string where)
    {
        var log = new StringBuilder();
        int repaired = 0;
        int broken = 0;

        MonoBehaviour[] behaviours;
        try
        {
            behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
        catch (Exception e)
        {
            Debug.LogError(Prefix + "cannot scan the scene: " + e.GetType().Name + " " + e.Message);
            return;
        }

        foreach (MonoBehaviour mb in behaviours)
        {
            if (mb == null)
                continue;

            string typeName = mb.GetType().Name;
            if (typeName == "RayInteractable")
            {
                if (FixRay(mb, log))
                    repaired++;
                else
                    broken++;
            }
            else if (typeName == "PokeInteractable")
            {
                if (FixPoke(mb, log))
                    repaired++;
                else
                    broken++;
            }
        }

        FixEventSystems(log);

        if (log.Length > 0)
        {
            Debug.Log(Prefix + "surface check after " + where
                      + " (repaired=" + repaired + " stillBroken=" + broken + ")\n" + log);
        }
    }

    /// <summary>
    /// Keeps one EventSystem in charge: the one that carries the PointableCanvasModule.
    /// A panel EventSystem that becomes current takes the UI pointer events away from the
    /// module, so buttons stop responding.
    /// </summary>
    static void FixEventSystems(StringBuilder log)
    {
        var systems = UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        UnityEngine.EventSystems.EventSystem keeper = null;
        foreach (UnityEngine.EventSystems.EventSystem es in systems)
        {
            if (es.GetComponent("PointableCanvasModule") != null)
            {
                keeper = es;
                break;
            }
        }

        if (keeper == null)
            return;

        foreach (UnityEngine.EventSystems.EventSystem es in systems)
        {
            if (es == null || es == keeper)
                continue;

            if (es.enabled)
            {
                es.enabled = false;
                log.AppendLine(Prefix + "  disabled extra EventSystem " + PathOf(es.transform));
            }
        }

        if (UnityEngine.EventSystems.EventSystem.current != keeper)
        {
            UnityEngine.EventSystems.EventSystem.current = keeper;
            log.AppendLine(Prefix + "  EventSystem.current set to " + PathOf(keeper.transform));
        }
    }

    // ------------------------------------------------------------------

    static bool FixRay(MonoBehaviour ray, StringBuilder log)
    {
        object surface = ReadProperty(ray, "Surface");
        object selectSurface = ReadField(ray, "SelectSurface");

        bool wasBroken = surface == null || selectSurface == null;

        if (surface == null)
        {
            MonoBehaviour found = FindInterface(ray, "ISurface");
            if (found != null)
            {
                Call(ray, "InjectSurface", found);
                surface = ReadProperty(ray, "Surface");
                log.AppendLine(Prefix + "  fixed Surface on " + PathOf(ray.transform) + " -> " + found.GetType().Name);
            }
        }

        if (selectSurface == null && surface != null)
        {
            Call(ray, "InjectOptionalSelectSurface", surface);
            selectSurface = ReadField(ray, "SelectSurface");
            log.AppendLine(Prefix + "  fixed SelectSurface on " + PathOf(ray.transform));
        }

        if (wasBroken)
        {
            log.AppendLine(Prefix + "  [RayInteractable] " + PathOf(ray.transform)
                           + "  enabled=" + ray.enabled
                           + "  started=" + (ReadField(ray, "_started") ?? "?")
                           + "  SurfaceNull=" + (surface == null)
                           + "  SelectSurfaceNull=" + (selectSurface == null));
        }

        return wasBroken && surface != null && selectSurface != null;
    }

    static bool FixPoke(MonoBehaviour poke, StringBuilder log)
    {
        object patch = ReadProperty(poke, "SurfacePatch");
        if (patch != null)
            return true;

        MonoBehaviour found = FindInterface(poke, "ISurfacePatch");
        if (found != null)
        {
            Call(poke, "InjectSurfacePatch", found);
            patch = ReadProperty(poke, "SurfacePatch");
        }

        log.AppendLine(Prefix + "  [PokeInteractable] " + PathOf(poke.transform)
                       + "  SurfacePatchNull=" + (patch == null));
        return patch != null;
    }

    // ------------------------------------------------------------------

    static MonoBehaviour FindInterface(MonoBehaviour owner, string interfaceName)
    {
        var candidates = new List<MonoBehaviour>();

        foreach (MonoBehaviour mb in owner.GetComponents<MonoBehaviour>())
            candidates.Add(mb);
        foreach (MonoBehaviour mb in owner.GetComponentsInChildren<MonoBehaviour>(true))
            candidates.Add(mb);

        // A panel can own the surface on a sibling or parent object.
        Transform parent = owner.transform.parent;
        while (parent != null)
        {
            foreach (MonoBehaviour mb in parent.GetComponents<MonoBehaviour>())
                candidates.Add(mb);
            parent = parent.parent;
        }

        foreach (MonoBehaviour mb in candidates)
        {
            if (mb == null || mb == owner)
                continue;

            Type type = mb.GetType();
            foreach (Type iface in type.GetInterfaces())
            {
                if (iface.Name == interfaceName)
                    return mb;
            }
        }

        return null;
    }

    static object ReadProperty(object target, string name)
    {
        try
        {
            PropertyInfo p = target.GetType().GetProperty(name, Private);
            return p != null ? p.GetValue(target) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    static object ReadField(object target, string name)
    {
        Type type = target.GetType();
        while (type != null)
        {
            try
            {
                FieldInfo f = type.GetField(name, Private);
                if (f != null)
                    return f.GetValue(target);
            }
            catch (Exception)
            {
                return null;
            }

            type = type.BaseType;
        }

        return null;
    }

    static void Call(object target, string method, object argument)
    {
        try
        {
            MethodInfo m = target.GetType().GetMethod(method, Private);
            if (m != null)
                m.Invoke(target, new[] { argument });
        }
        catch (Exception e)
        {
            Debug.LogWarning(Prefix + "could not call " + method + ": " + e.GetType().Name + " " + e.Message);
        }
    }

    static string PathOf(Transform t)
    {
        if (t == null)
            return "?";

        var parts = new List<string>();
        while (t != null)
        {
            parts.Insert(0, t.name);
            t = t.parent;
        }

        return string.Join("/", parts);
    }
}
