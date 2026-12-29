#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Read-only inventory: does not save scenes, change assets, or enter Play Mode.
public static class PPHProjectSnapshotExporter
{
    private const int MaxPropertiesPerComponent = 180;
    private const int MaxArrayElements = 32;
    private const int MaxStringLength = 4000;

    [MenuItem("Tools/PPH/Export Project Snapshot")]
    public static void Export()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("PPH Snapshot", "Exit Play Mode first.", "OK");
            return;
        }
        string output = EditorUtility.SaveFilePanel("Export PPH snapshot", "", "PPH_Project_Snapshot.txt", "txt");
        if (string.IsNullOrEmpty(output)) return;
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        // Avoid creating a new imported asset or overwriting a project source file.
        string fullOutput = Path.GetFullPath(output);
        if (fullOutput.StartsWith(projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("PPH Snapshot", "Please save outside the Unity project, e.g. Desktop.", "OK");
            return;
        }
        try
        {
            using (var w = new StreamWriter(fullOutput, false, new UTF8Encoding(false)))
            {
                w.WriteLine("PPH UNITY PROJECT SNAPSHOT");
                w.WriteLine("Export UTC: " + DateTime.UtcNow.ToString("o"));
                w.WriteLine("Unity: " + Application.unityVersion);
                w.WriteLine("Build target: " + EditorUserBuildSettings.activeBuildTarget);
                w.WriteLine("Active scene: " + SceneManager.GetActiveScene().path);
                w.WriteLine("Scope: all Assets inventory; currently loaded scenes; first-party source under Assets/Project.");
                w.WriteLine("Serialized detail limits: " + MaxPropertiesPerComponent + " properties/component, arrays > " + MaxArrayElements + " summarized.");
                w.WriteLine("No binary assets, database, Library, logs or user settings included.");
                w.WriteLine("\n=== BUILD SCENES ===");
                foreach (var s in EditorBuildSettings.scenes) w.WriteLine((s.enabled ? "[enabled] " : "[disabled] ") + s.path);
                string manifest = Path.Combine(projectRoot, "Packages", "manifest.json");
                if (File.Exists(manifest))
                {
                    w.WriteLine("\n=== PACKAGE MANIFEST ===");
                    w.WriteLine(File.ReadAllText(manifest));
                }
                var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) && !AssetDatabase.IsValidFolder(p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
                w.WriteLine("\n=== ALL ASSET FILES (path | main type | bytes | GUID) ===");
                w.WriteLine("Count: " + paths.Length);
                foreach (var path in paths)
                {
                    var type = AssetDatabase.GetMainAssetTypeAtPath(path);
                    string absolute = Path.Combine(projectRoot, path);
                    long bytes = File.Exists(absolute) ? new FileInfo(absolute).Length : -1;
                    w.WriteLine(path + " | " + (type == null ? "Unknown" : type.Name) + " | " + bytes + " | " + AssetDatabase.AssetPathToGUID(path));
                }
                w.WriteLine("\n=== LOADED SCENES: HIERARCHY AND COMPONENTS ===");
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene scene = SceneManager.GetSceneAt(i);
                    if (!scene.isLoaded) continue;
                    w.WriteLine("\nSCENE " + scene.name + " | " + scene.path + " | unsaved changes: " + scene.isDirty);
                    foreach (var root in scene.GetRootGameObjects()) WriteObject(w, root.transform, 0);
                }
                w.WriteLine("\n=== FIRST-PARTY SOURCE FILES ===");
                foreach (string p in paths.Where(IsFirstPartySource))
                {
                    string absolute = Path.Combine(projectRoot, p);
                    if (!File.Exists(absolute)) continue;
                    w.WriteLine("\n--- BEGIN FILE: " + p + " ---");
                    w.WriteLine(File.ReadAllText(absolute));
                    w.WriteLine("--- END FILE: " + p + " ---");
                }
                w.WriteLine("\n=== END SNAPSHOT ===");
            }
            long length = new FileInfo(fullOutput).Length;
            Debug.Log("PPH snapshot exported: " + fullOutput + " (" + length + " bytes)");
            EditorUtility.DisplayDialog("PPH Snapshot", "Snapshot exported successfully.\n" + (length / 1024.0).ToString("F1") + " KB\nReview the text before sharing.", "OK");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("PPH Snapshot", "Export failed; any output may be incomplete. See Console.", "OK");
        }
    }

    private static bool IsFirstPartySource(string p)
    {
        if (!p.StartsWith("Assets/Project/", StringComparison.OrdinalIgnoreCase)) return false;
        string ext = Path.GetExtension(p).ToLowerInvariant();
        return ext == ".cs" || ext == ".shader" || ext == ".hlsl" || ext == ".cginc" || ext == ".asmdef" || ext == ".asmref" || ext == ".compute" || ext == ".uss" || ext == ".uxml";
    }

    private static void WriteObject(StreamWriter w, Transform t, int depth)
    {
        string indent = new string(' ', depth * 2);
        GameObject go = t.gameObject;
        w.WriteLine(indent + "[GO] " + go.name + " | activeSelf=" + go.activeSelf + " activeInHierarchy=" + go.activeInHierarchy + " layer=" + LayerMask.LayerToName(go.layer) + " tag=" + go.tag);
        w.WriteLine(indent + "  localPos=" + t.localPosition.ToString("F4") + " localEuler=" + t.localEulerAngles.ToString("F2") + " localScale=" + t.localScale.ToString("F4") + " worldPos=" + t.position.ToString("F4"));
        string prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
        if (!string.IsNullOrEmpty(prefab) && PrefabUtility.IsAnyPrefabInstanceRoot(go)) w.WriteLine(indent + "  prefab=" + prefab);
        if (t is RectTransform rect)
            w.WriteLine(indent + "  rect=" + rect.rect.size.ToString("F2") + " anchoredPos=" + rect.anchoredPosition3D.ToString("F3") + " anchors=" + rect.anchorMin + ".." + rect.anchorMax + " pivot=" + rect.pivot + " offsets=" + rect.offsetMin + ".." + rect.offsetMax);
        foreach (Component c in go.GetComponents<Component>())
        {
            if (c == null) { w.WriteLine(indent + "  [Missing script]"); continue; }
            if (c is Transform) continue;
            w.WriteLine(indent + "  [Component] " + c.GetType().FullName + (c is Behaviour b ? " enabled=" + b.enabled : ""));
            WriteProperties(w, c, indent + "    ");
        }
        for (int i = 0; i < t.childCount; i++) WriteObject(w, t.GetChild(i), depth + 1);
    }

    private static void WriteProperties(StreamWriter w, Component c, string indent)
    {
        try
        {
            using (var so = new SerializedObject(c))
            {
                var p = so.GetIterator();
                bool enter = true;
                int count = 0;
                while (p.NextVisible(enter))
                {
                    enter = true;
                    if (++count > MaxPropertiesPerComponent) { w.WriteLine(indent + "[Remaining properties omitted]"); break; }
                    if (p.isArray && p.propertyType != SerializedPropertyType.String && p.arraySize > MaxArrayElements)
                    {
                        w.WriteLine(indent + p.propertyPath + " = [array size " + p.arraySize + "; entries omitted]");
                        enter = false;
                        continue;
                    }
                    string value = Value(p);
                    if (value != null) { w.WriteLine(indent + p.propertyPath + " = " + value); enter = false; }
                }
            }
        }
        catch (Exception e) { w.WriteLine(indent + "[Inspector read unavailable: " + e.GetType().Name + "]"); }
    }

    private static string Value(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.ObjectReference: return Describe(p.objectReferenceValue);
            case SerializedPropertyType.String:
                string s = p.stringValue ?? "";
                return (s.Length > MaxStringLength ? s.Substring(0, MaxStringLength) + " [truncated]" : s).Replace("\r", "\\r").Replace("\n", "\\n");
            case SerializedPropertyType.Boolean: return p.boolValue.ToString();
            case SerializedPropertyType.Integer: return p.longValue.ToString();
            case SerializedPropertyType.Float: return p.doubleValue.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
            case SerializedPropertyType.Enum:
                int n = p.enumValueIndex;
                return n >= 0 && n < p.enumDisplayNames.Length ? p.enumDisplayNames[n] : n.ToString();
            case SerializedPropertyType.Color: return "#" + ColorUtility.ToHtmlStringRGBA(p.colorValue);
            case SerializedPropertyType.Vector2: return p.vector2Value.ToString("F4");
            case SerializedPropertyType.Vector3: return p.vector3Value.ToString("F4");
            case SerializedPropertyType.Vector4: return p.vector4Value.ToString("F4");
            case SerializedPropertyType.Quaternion: return p.quaternionValue.ToString("F4");
            case SerializedPropertyType.Rect: return p.rectValue.ToString();
            case SerializedPropertyType.Bounds: return p.boundsValue.ToString();
            case SerializedPropertyType.LayerMask: return p.intValue.ToString();
            case SerializedPropertyType.ArraySize: return p.intValue.ToString();
            default: return null;
        }
    }

    private static string Describe(Object obj)
    {
        if (obj == null) return "None";
        string path = AssetDatabase.GetAssetPath(obj);
        if (!string.IsNullOrEmpty(path)) return path + " :: " + obj.name + " (" + obj.GetType().Name + ")";
        Transform t = obj is GameObject go ? go.transform : (obj is Component c ? c.transform : null);
        if (t == null) return obj.name + " (" + obj.GetType().Name + ")";
        string name = t.name;
        Transform parent = t.parent;
        while (parent != null) { name = parent.name + "/" + name; parent = parent.parent; }
        return t.gameObject.scene.name + ":/" + name + " (" + obj.GetType().Name + ")";
    }
}
#endif
