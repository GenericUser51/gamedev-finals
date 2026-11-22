using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Puts the player at the walled city's start whenever a scene containing the city loads (entering Play mode, or
/// loading the scene in a build), no matter where the player was left in the editor. Nothing to set up: it looks for
/// the KowloonStage built by Tools > Kowloon Stage, and does nothing in scenes without one.
///
/// If the scene has no player at all when you press Play in the editor, it adds the Starter Assets first-person rig
/// at the city's start for that play session (with the movement add-ons), so testing always starts in the city.
/// </summary>
public static class KowloonSpawn
{
    const string StageName = "KowloonStage";
    const string SpawnName = "PlayerSpawn";
    /// <summary>The Starter Assets prefab with the first-person player, its cameras and the event system.</summary>
    public const string PlayerRigName = "NestedParent_Unpack";

    // After the scene's objects have woken up but before their Start, so the player begins there on the first frame.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnFirstSceneLoaded()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;   // domain reload may be off: don't subscribe twice
        SceneManager.sceneLoaded += OnSceneLoaded;
        MovePlayerToStart();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) MovePlayerToStart();
    }

    static void MovePlayerToStart()
    {
        GameObject stage = GameObject.Find(StageName);
        Transform spawn = stage != null ? stage.transform.Find(SpawnName) : null;
        if (spawn == null) return;   // no walled city in this scene

        CharacterController player = FindPlayer();
        if (player == null) player = AddPlayerForTesting(spawn);
        if (player == null)
        {
            Debug.LogWarning("KowloonSpawn: no CharacterController player found to move to the walled city's start.");
            return;
        }

        // A CharacterController overrides transform changes while enabled.
        player.enabled = false;
        player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        player.enabled = true;
        Physics.SyncTransforms();
    }

    static CharacterController FindPlayer()
    {
        GameObject tagged = GameObject.FindWithTag("Player");
        if (tagged != null)
        {
            CharacterController controller = tagged.GetComponentInChildren<CharacterController>();
            if (controller != null) return controller;
        }
        return Object.FindAnyObjectByType<CharacterController>();
    }

    /// <summary>
    /// Editor only: the scene has no player, so add the Starter Assets first-person rig for this play session, with
    /// the movement add-ons, and switch off any other main camera. (Building the city adds one to the scene for good.)
    /// </summary>
    static CharacterController AddPlayerForTesting(Transform spawn)
    {
#if UNITY_EDITOR
        string path = FindPlayerRigPath();
        if (path == null) return null;
        GameObject rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        rig.name = "Player (added for testing)";
        foreach (Camera cam in Camera.allCameras)
            if (cam.CompareTag("MainCamera") && !cam.transform.IsChildOf(rig.transform)) cam.gameObject.SetActive(false);

        CharacterController controller = rig.GetComponentInChildren<CharacterController>();
        if (controller != null && controller.GetComponent<StarterAssets.FirstPersonController>() != null)
        {
            GameObject p = controller.gameObject;
            AddIfMissing<FirstPersonCrouchSlide>(p);
            AddIfMissing<FirstPersonMomentum>(p);
            AddIfMissing<FirstPersonMantle>(p);
            AddIfMissing<FirstPersonWallRun>(p);
            AddIfMissing<FirstPersonCameraTilt>(p);
            AddIfMissing<FirstPersonSprintFov>(p);
            AddIfMissing<FirstPersonCameraBob>(p);
            AddIfMissing<FirstPersonGrab>(p);
        }
        Debug.Log("KowloonSpawn: the scene has no player, so added the Starter Assets first-person rig at the city's " +
                  "start for this play session. Build the city (Tools > Kowloon Stage) to add one to the scene.", rig);
        return controller;
#else
        return null;
#endif
    }

#if UNITY_EDITOR
    static void AddIfMissing<T>(GameObject target) where T : Component
    {
        if (target.GetComponent<T>() == null) target.AddComponent<T>();
    }

    /// <summary>Asset path of the Starter Assets first-person rig prefab, or null if it isn't in the project.</summary>
    public static string FindPlayerRigPath()
    {
        foreach (string guid in AssetDatabase.FindAssets($"{PlayerRigName} t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == PlayerRigName) return path;
        }
        return null;
    }
#endif
}
