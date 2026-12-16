using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Editor-only, dependency-light helper for the supplied lab scene.</summary>
public static class COMP396MultiplayerSetup
{
    [MenuItem("Tools/COMP396 Multiplayer/Prepare Active Lab Scene")]
    private static void Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("COMP396 Multiplayer", "Stop Play Mode first.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("COMP396 Multiplayer", "Save and open the lab scene first.", "OK");
            return;
        }

        var spawners = SceneComponents(scene).Where(m => m.GetType().Name == "ClassroomSpawner").ToArray();
        MonoBehaviour spawner = spawners.FirstOrDefault(s =>
            Selection.activeGameObject == s.gameObject);

        if (spawner == null && spawners.Length == 1)
            spawner = spawners[0];

        if (spawner == null)
        {
            EditorUtility.DisplayDialog("COMP396 Multiplayer",
                "Select the Networking GameObject with ClassroomSpawner. If there are duplicates, keep only one.", "OK");
            return;
        }

        if (NamedComponent(spawner.gameObject, "Fusion.NetworkRunner") == null)
        {
            EditorUtility.DisplayDialog("COMP396 Multiplayer",
                "The selected Networking object needs NetworkRunner before setup.", "OK");
            return;
        }

        SerializedObject spawnerData = new SerializedObject(spawner);
        SerializedProperty prefabProperty = spawnerData.FindProperty("playerPrefab");
        GameObject prefab = prefabProperty != null ? prefabProperty.objectReferenceValue as GameObject : null;
        string prefabPath = prefab != null ? AssetDatabase.GetAssetPath(prefab) : "";
        if (string.IsNullOrEmpty(prefabPath) || !prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("COMP396 Multiplayer",
                "Assign the player prefab FROM THE PROJECT WINDOW to ClassroomSpawner first.", "OK");
            return;
        }

        // Only remove an exact prefab match or an exact-name root carrying the
        // third-person controller. Do not touch the NPC robots or flock agents.
        var candidates = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Select(t => t.gameObject)
            .Where(g => g != spawner.gameObject)
            .Where(g => PrefabUtility.GetNearestPrefabInstanceRoot(g) == g &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == prefabPath ||
                (g.name == prefab.name && NamedComponent(g, "StarterAssets.ThirdPersonController") != null))
            .Distinct().ToList();

        if (candidates.Count > 1)
        {
            EditorUtility.DisplayDialog("COMP396 Multiplayer",
                "Found multiple pre-placed player candidates. Remove the extras manually so at most one remains, then run again. No objects changed.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Prepare COMP396 multiplayer",
            "The tool will update the selected player prefab, configure the spawner, and " +
            (candidates.Count == 1 ? "copy the pre-placed player's position then remove that scene instance. " :
             "keep your current spawn position. ") +
            "It will not remove NPCs, level objects or other gameplay scripts. Backups of the prefab and saved scene will be made.",
            "Prepare scene", "Cancel"))
            return;

        string backupDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
            "Library", "COMP396MultiplayerBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        try
        {
            Directory.CreateDirectory(backupDir);
            File.Copy(scene.path, Path.Combine(backupDir, Path.GetFileName(scene.path)));
            File.Copy(prefabPath, Path.Combine(backupDir, Path.GetFileName(prefabPath)));

            PreparePrefab(prefabPath);

            Undo.RecordObject(spawner, "Set multiplayer spawner");
            spawnerData.Update();
            if (candidates.Count == 1)
            {
                GameObject placedPlayer = candidates[0];
                SerializedProperty marker = spawnerData.FindProperty("spawnPoint");
                if (marker == null || marker.objectReferenceValue == null)
                {
                    SerializedProperty position = spawnerData.FindProperty("spawnPosition");
                    if (position != null)
                        position.vector3Value = placedPlayer.transform.position;
                }
                else if (marker.objectReferenceValue is Transform markerTransform &&
                         markerTransform.IsChildOf(placedPlayer.transform))
                {
                    spawnerData.FindProperty("spawnPosition").vector3Value = markerTransform.position;
                    marker.objectReferenceValue = null;
                }
                Undo.DestroyObjectImmediate(placedPlayer);
            }

            SerializedProperty count = spawnerData.FindProperty("maxPlayers");
            if (count != null) count.intValue = 4;
            SerializedProperty room = spawnerData.FindProperty("sessionName");
            if (room != null) room.stringValue = "COMP396-Murray-Lab8-9-10-V4";
            SerializedProperty diagnostics = spawnerData.FindProperty("showRoomDiagnostics");
            if (diagnostics != null) diagnostics.boolValue = true;
            spawnerData.ApplyModifiedProperties();

            // Supply a scene manager only on the real networking object.
            EnsureComponent(spawner.gameObject, "Fusion.NetworkSceneManagerDefault", true);

            // The screenshot shows a specifically named third-person game camera.
            Camera[] cameras = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Camera>(true))
                .Where(c => c.isActiveAndEnabled).ToArray();
            Camera main = cameras.FirstOrDefault(c =>
                c.name.IndexOf("3rdperson", StringComparison.OrdinalIgnoreCase) >= 0);
            if (main == null)
                main = cameras.FirstOrDefault(c => c.CompareTag("MainCamera"));
            if (main == null && cameras.Length == 1)
                main = cameras[0];

            if (main != null)
            {
                // Avoid retagging unrelated cameras; warn if multiple are active.
                if (!cameras.Any(c => c != main && c.CompareTag("MainCamera")))
                {
                    Undo.RecordObject(main.gameObject, "Tag multiplayer camera");
                    main.gameObject.tag = "MainCamera";
                }
                else
                {
                    Debug.LogWarning("[COMP396] More than one active MainCamera. Disable the old gameplay camera.");
                }
                EnsureComponent(main.gameObject, "Unity.Cinemachine.CinemachineBrain", true);
            }
            else
            {
                Debug.LogWarning("[COMP396] No unambiguous active game camera found. Check MainCamera 3rdPerson.");
            }

            int runners = SceneComponents(scene).Count(c =>
                c.GetType().FullName == "Fusion.NetworkRunner" && c.isActiveAndEnabled);
            if (runners != 1)
                Debug.LogWarning("[COMP396] Expected one active NetworkRunner, found " + runners + ". Disable extras.");

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[COMP396] Scene prepared. Backups: " + backupDir);
            EditorUtility.DisplayDialog("COMP396 Multiplayer",
                "Prefab prepared and spawner configured. Save the scene, select NetworkProjectConfig.fusion and Rebuild Object Table, then activate Players 2/3 and enter Play Mode. Check the Console for any warnings.",
                "OK");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("COMP396 Multiplayer",
                "Setup stopped. See Console and backups at " + backupDir + ".", "OK");
        }
    }

    private static void PreparePrefab(string path)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            // These components must never be instantiated on the avatar.
            foreach (MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (script == null) continue;
                string name = script.GetType().Name;
                if (name == "NetworkRunner" || name == "NetworkSceneManagerDefault" ||
                    name == "ClassroomSpawner" || name == "BasicSpawner")
                    UnityEngine.Object.DestroyImmediate(script);
            }

            EnsureComponent(root, "Fusion.NetworkObject", false);
            EnsureComponent(root, "Fusion.NetworkTransform", false);
            Component syncAnimator = EnsureComponent(root, "Fusion.NetworkMecanimAnimator", false);
            Component setup = EnsureComponent(root, "PlayerSetup", false);
            Component movement = EnsureComponent(root, "StarterAssets.ThirdPersonController", false);
            // If both old controller GUIDs were attached to this root, keep one.
            foreach (Component duplicate in root.GetComponents(movement.GetType()).Skip(1))
                UnityEngine.Object.DestroyImmediate(duplicate);

            Animator animator = root.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                SetObjectReference(syncAnimator, "Animator", animator);
            }
            else
            {
                Debug.LogWarning("[COMP396] Player prefab has no Animator.");
            }

            Transform cameraRoot = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t != root.transform &&
                    (t.name == "PlayerCameraRoot" || t.name == "CinemachineCameraTarget"));
            if (cameraRoot != null)
            {
                SetObjectReference(setup, "playerCameraRoot", cameraRoot.gameObject);
                SetObjectReference(movement, "CinemachineCameraTarget", cameraRoot.gameObject);
            }
            else
            {
                Debug.LogWarning("[COMP396] Player prefab needs a PlayerCameraRoot child.");
            }

            Component playerInput = NamedComponent(root, "UnityEngine.InputSystem.PlayerInput");
            Component starterInput = NamedComponent(root, "StarterAssets.StarterAssetsInputs");
            if (playerInput == null || starterInput == null)
                Debug.LogWarning("[COMP396] Restore the prefab's original PlayerInput and StarterAssetsInputs components.");

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static IEnumerable<MonoBehaviour> SceneComponents(Scene scene)
    {
        return scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
            .Where(m => m != null);
    }

    private static Component NamedComponent(GameObject obj, string name)
    {
        return obj.GetComponents<Component>().FirstOrDefault(c =>
            c != null && c.GetType().FullName == name);
    }

    private static Component EnsureComponent(GameObject obj, string fullName, bool undo)
    {
        Component existing = NamedComponent(obj, fullName);
        if (existing != null) return existing;

        Type type = TypeCache.GetTypesDerivedFrom<Component>()
            .FirstOrDefault(t => t.FullName == fullName && !t.IsAbstract);
        if (type == null)
            throw new InvalidOperationException("Missing component type: " + fullName);

        return undo ? Undo.AddComponent(obj, type) : obj.AddComponent(type);
    }

    private static void SetObjectReference(Component component, string propertyName, UnityEngine.Object value)
    {
        if (component == null) return;
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null && property.propertyType == SerializedPropertyType.ObjectReference)
        {
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
