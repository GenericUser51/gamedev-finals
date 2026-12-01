using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the greybox high-rise tower for Rising Tide: 6 floors (F01-F06), each a short obstacle
/// challenge using only the existing movement set. Menu: Tools > Tower.
///
/// Layout: interior X[0,22] Z[0,14], floor height 5 m (4.5 m clear), stairs rise north along Z
/// (bottom Z=0, top Z=9). Every slab above ground is full minus a stairwell hole over the stair from
/// below; holes alternate east/west so the route switchbacks. Falls through the designed gaps are
/// recoverable: you drop to the floor below and walk back to the stairs (no kill triggers).
/// Also sets the player's camera FOV (normal 80 / sprint 70) on every build.
/// </summary>
public static class TowerBuilder
{
    const string RootName = "Tower";
    const string ScenePath = "Assets/Scenes/HighRise.unity";
    const string MaterialFolder = "Assets/Showcase/Greybox";
    const float FloorH = 5f;          // floor-to-floor (4.5 m clear height)
    const float SlabT = 0.5f;         // slab thickness (top at floor height)
    const float BaseFov = 80f;        // camera FOV while walking
    const float SprintFov = 70f;      // slight zoom-in while sprinting
    const float MaxFov = 100f;        // clamp must sit above BaseFov or the zoom is capped
    static readonly Vector3 SpawnPos = new Vector3(2.5f, 0.1f, 7f);

    // stairwell holes in slabs: [x0,x1] x [0,9.2]
    static readonly Rect HoleEast = new Rect(16.3f, 0f, 3.4f, 9.2f);
    static readonly Rect HoleWest = new Rect(2.3f, 0f, 3.4f, 9.2f);

    static Material groundMat, blockMat, stairMat, plankMat, hazardMat, vaultMat, beamMat;

    // ------------------------------------------------------------------ menus

    [MenuItem("Tools/Tower/New Scene")]
    static void NewScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // URP global volume, reusing the sample profile.
        var volume = new GameObject("Global Volume");
        var v = volume.AddComponent<UnityEngine.Rendering.Volume>();
        v.sharedProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(
            "Assets/Settings/SampleSceneProfile.asset");

        AssetDatabase.CreateFolder("Assets", "Scenes");
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);

        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        Debug.Log($"Tower: created {ScenePath} and added it to build settings. Run Tools > Tower > Build next.");
    }

    [MenuItem("Tools/Tower/Build")]
    static void Build()
    {
        CreateMaterials();

        GameObject existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var rootGo = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootGo, "Build Tower");
        Transform root = rootGo.transform;

        var spawn = new GameObject("PlayerSpawn").transform;
        spawn.SetParent(root, false);
        spawn.position = SpawnPos;
        spawn.rotation = Quaternion.Euler(0f, 90f, 0f);   // facing east (into the tower)

        Transform walls = Group(root, "Walls");
        Transform floors = Group(root, "Floors");
        Transform stairs = Group(root, "Stairs");
        Transform obstacles = Group(root, "Obstacles");
        Transform cps = Group(root, "Checkpoints");
        Transform lights = Group(root, "Lights");

        BuildShell(walls);
        BuildFloorSlabs(floors);
        BuildStairs(stairs);
        BuildObstacles(obstacles);
        BuildCheckpoints(cps);
        BuildLights(lights);
        BuildRoof(walls, floors, obstacles, cps);

        MovePlayerToStart(spawn);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = rootGo;
        Debug.Log("Tower built: 6 floors, spawn at the west door. Press Play to climb.", rootGo);
    }

    [MenuItem("Tools/Tower/Remove")]
    static void Remove()
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing == null) return;
        Undo.DestroyObjectImmediate(existing);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // ------------------------------------------------------------------ shell

    static void BuildShell(Transform walls)
    {
        // perimeter walls, FloorH tall per floor, 0.3 thick on the boundary lines.
        // Floors 0-4 only: the roof (floor 5) is open sky with just its parapet (BuildRoof).
        for (int i = 0; i < 5; i++)
        {
            float y0 = i * FloorH, mid = y0 + FloorH * 0.5f;
            Box(walls, $"Wall_N_{i}", new Vector3(11f, mid, 0f), new Vector3(22.6f, FloorH, 0.3f), blockMat);
            Box(walls, $"Wall_S_{i}", new Vector3(11f, mid, 14f), new Vector3(22.6f, FloorH, 0.3f), blockMat);
            Box(walls, $"Wall_E_{i}", new Vector3(22f, mid, 7f), new Vector3(0.3f, FloorH, 14.6f), blockMat);
            if (i == 0)
            {
                // ground floor west wall with a doorway at Z[6,9]
                Box(walls, "Wall_W_0a", new Vector3(0f, mid, 3f), new Vector3(0.3f, FloorH, 6.3f), blockMat);
                Box(walls, "Wall_W_0b", new Vector3(0f, mid, 11.5f), new Vector3(0.3f, FloorH, 5.3f), blockMat);
            }
            else
                Box(walls, $"Wall_W_{i}", new Vector3(0f, mid, 7f), new Vector3(0.3f, FloorH, 14.6f), blockMat);
        }
    }

    static void BuildFloorSlabs(Transform floors)
    {
        Rect full = new Rect(0f, 0f, 22f, 14f);
        Slab(floors, "F01", full, 0f);                       // ground: no hole

        // floor 2: stairwell hole east (floor 0 stair)
        foreach (Rect r in Minus(full, HoleEast)) Slab(floors, "F02", r, 1 * FloorH);

        // floor 3: stairwell hole west + 4.5 m jump gap X[9,13.5]
        Slab(floors, "F03", new Rect(0f, 0f, 2.3f, 14f), 2 * FloorH);
        Slab(floors, "F03", new Rect(2.3f, 9.2f, 3.4f, 4.8f), 2 * FloorH);
        Slab(floors, "F03", new Rect(5.7f, 0f, 3.3f, 14f), 2 * FloorH);
        Slab(floors, "F03", new Rect(13.5f, 0f, 8.5f, 14f), 2 * FloorH);

        // floor 4: stairwell hole east + pit X[6,13] (plank bridges cross it)
        Slab(floors, "F04", new Rect(0f, 0f, 6f, 14f), 3 * FloorH);
        Slab(floors, "F04", new Rect(13f, 0f, 3.3f, 14f), 3 * FloorH);
        Slab(floors, "F04", new Rect(16.3f, 9.2f, 3.4f, 4.8f), 3 * FloorH);
        Slab(floors, "F04", new Rect(19.7f, 0f, 2.3f, 14f), 3 * FloorH);

        // floor 5: stairwell hole west + 6 m platform gap X[8,14]
        Slab(floors, "F05", new Rect(0f, 0f, 2.3f, 14f), 4 * FloorH);
        Slab(floors, "F05", new Rect(2.3f, 9.2f, 3.4f, 4.8f), 4 * FloorH);
        Slab(floors, "F05", new Rect(5.7f, 0f, 2.3f, 14f), 4 * FloorH);
        Slab(floors, "F05", new Rect(14f, 0f, 8f, 14f), 4 * FloorH);

        // roof: stairwell hole east (floor 4 stair)
        foreach (Rect r in Minus(full, HoleEast)) Slab(floors, "F06", r, 5 * FloorH);
    }

    static void BuildStairs(Transform stairs)
    {
        // stairs rise north: bottom (x, floor, 0) -> top (x, floor+FloorH, 9), width 3 (rise 5 / run 9 = 29°)
        for (int i = 0; i < 5; i++)
        {
            float x = (i % 2 == 0) ? 18f : 4f;   // floor0 stair east, floor1 west, ...
            Ramp(stairs, $"Stair_{i}", new Vector3(x, i * FloorH, 0f), new Vector3(x, (i + 1) * FloorH, 9f), 3f, stairMat, 0.3f);
        }
    }

    static void BuildObstacles(Transform o)
    {
        // F01 (ground): full-width mantle wall, 1.6 m, + decorative crates
        Box(o, "F01_DebrisWall", new Vector3(8f, 0.8f, 7f), new Vector3(1.2f, 1.6f, 13.7f), vaultMat);
        Box(o, "F01_CrateA", new Vector3(6.5f, 0.5f, 3f), new Vector3(1f, 1f, 1f), plankMat);
        Box(o, "F01_CrateB", new Vector3(10f, 0.4f, 11f), new Vector3(0.8f, 0.8f, 0.8f), plankMat);

        // F02 (floor 1): too-high wall to mantle, 2.0 m, full width
        // 1.0 m thick (not 0.3): FirstPersonMantle's ledge down-ray starts 0.6 m past the
        // wall face (radius + 0.1), so a wall thinner than that can never be mantled.
        Box(o, "F02_MantleWall", new Vector3(11f, 1 * FloorH + 1f, 7f), new Vector3(1f, 2f, 13.7f), vaultMat);

        // F03 (floor 2): gap jump (the gap itself is cut out of the slab in BuildFloorSlabs) + edge lips
        Box(o, "F03_LipW", new Vector3(9f, 2 * FloorH + 0.06f, 7f), new Vector3(0.25f, 0.12f, 14f), hazardMat, false);
        Box(o, "F03_LipE", new Vector3(13.5f, 2 * FloorH + 0.06f, 7f), new Vector3(0.25f, 0.12f, 14f), hazardMat, false);

        // F04 (floor 3): pit with two plank bridges
        Box(o, "F04_PlankA", new Vector3(9.5f, 3 * FloorH + 0.1f, 5f), new Vector3(7f, 0.2f, 1.4f), plankMat);
        Box(o, "F04_PlankB", new Vector3(9.5f, 3 * FloorH + 0.1f, 8.5f), new Vector3(7f, 0.2f, 1.4f), plankMat);
        Box(o, "F04_LipW", new Vector3(6f, 3 * FloorH + 0.06f, 7f), new Vector3(0.25f, 0.12f, 14f), hazardMat, false);
        Box(o, "F04_LipE", new Vector3(13f, 3 * FloorH + 0.06f, 7f), new Vector3(0.25f, 0.12f, 14f), hazardMat, false);

        // F05 (floor 4): gap crossed by a moving platform
        Box(o, "F05_LipW", new Vector3(8f, 4 * FloorH + 0.06f, 7f), new Vector3(0.25f, 0.12f, 14f), hazardMat, false);
        Box(o, "F05_LipE", new Vector3(14f, 4 * FloorH + 0.06f, 7f), new Vector3(0.25f, 0.12f, 14f), hazardMat, false);
        BuildMovingPlatform(o);
    }

    static void BuildMovingPlatform(Transform o)
    {
        var go = new GameObject("F05_Platform");
        go.transform.SetParent(o, false);
        go.transform.position = new Vector3(8.5f, 4 * FloorH - 0.2f, 7f);   // top flush with floor 4
        var body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var solid = go.AddComponent<BoxCollider>();
        solid.size = new Vector3(3f, 0.4f, 8f);
        var detect = go.AddComponent<BoxCollider>();
        detect.isTrigger = true;
        detect.center = new Vector3(0f, 0.6f, 0f);
        detect.size = new Vector3(3.2f, 0.8f, 8.2f);
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.AddComponent<MeshFilter>().sharedMesh = cube.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(cube);
        go.AddComponent<MeshRenderer>().sharedMaterial = hazardMat;
        go.AddComponent<MovingPlatform>().Configure(new Vector3(5.5f, 0f, 0f), 2.2f, 0.6f);
    }

    static void BuildCheckpoints(Transform cps)
    {
        CheckpointAt(cps, "CP_Start", SpawnPos, new Vector3(3f, 2.5f, 3f));
        CheckpointAt(cps, "CP_F02", new Vector3(18f, 1 * FloorH, 11f), new Vector3(3f, 2.5f, 3f));
        CheckpointAt(cps, "CP_F03", new Vector3(4f, 2 * FloorH, 11f), new Vector3(3f, 2.5f, 3f));
        CheckpointAt(cps, "CP_F04", new Vector3(18f, 3 * FloorH, 11f), new Vector3(3f, 2.5f, 3f));
        CheckpointAt(cps, "CP_F05", new Vector3(4f, 4 * FloorH, 11f), new Vector3(3f, 2.5f, 3f));
        CheckpointAt(cps, "CP_F06", new Vector3(18f, 5 * FloorH, 11f), new Vector3(3f, 2.5f, 3f));
    }

    static void BuildLights(Transform lights)
    {
        for (int i = 0; i < 5; i++)
        {
            float y = i * FloorH + 3.5f;   // comfortably above head height on a 5 m floor
            PointLight(lights, new Vector3(7f, y, 4f), 12f, 1.3f, new Color(1f, 0.93f, 0.8f));
            PointLight(lights, new Vector3(15f, y, 10f), 12f, 1.3f, new Color(1f, 0.93f, 0.8f));
        }
    }

    static void BuildRoof(Transform walls, Transform floors, Transform obstacles, Transform cps)
    {
        float y = 5 * FloorH;
        // parapet, 1 m
        Box(walls, "Roof_Parapet_N", new Vector3(11f, y + 0.5f, 0f), new Vector3(22.6f, 1f, 0.3f), blockMat);
        Box(walls, "Roof_Parapet_S", new Vector3(11f, y + 0.5f, 14f), new Vector3(22.6f, 1f, 0.3f), blockMat);
        Box(walls, "Roof_Parapet_E", new Vector3(22f, y + 0.5f, 7f), new Vector3(0.3f, 1f, 14.6f), blockMat);
        Box(walls, "Roof_Parapet_W", new Vector3(0f, y + 0.5f, 7f), new Vector3(0.3f, 1f, 14.6f), blockMat);
        // helicopter landing marker + goal beam (placeholder for the extraction)
        Box(obstacles, "Roof_LandingPad", new Vector3(4.5f, y + 0.03f, 7f), new Vector3(6f, 0.06f, 6f), hazardMat, false);
        Box(obstacles, "Goal_Beam", new Vector3(4.5f, y + 5f, 7f), new Vector3(0.6f, 10f, 0.6f), beamMat, false);
        PointLight(obstacles, new Vector3(4.5f, y + 4f, 7f), 12f, 2f, new Color(1f, 0.5f, 0.3f));
        CheckpointAt(cps, "CP_Goal", new Vector3(4.5f, y, 9.5f), new Vector3(5f, 3f, 4f));
    }

    // ------------------------------------------------------------------ gameplay volumes

    static void CheckpointAt(Transform p, string name, Vector3 floorPos, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(p, false);
        go.transform.position = floorPos;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, size.y * 0.5f, 0f);
        box.size = size;
        go.AddComponent<Checkpoint>();
    }

    static void MovePlayerToStart(Transform spawn)
    {
        CharacterController player = Object.FindAnyObjectByType<CharacterController>();
        if (player == null) player = AddPlayerRig();
        if (player == null)
        {
            Debug.LogWarning("Tower: no player in the scene and the Starter Assets rig wasn't found.");
            return;
        }
        Undo.RecordObject(player.transform, "Move Player To Tower");
        player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);

        // Keep the rig root tidy: parent it at the spawn without moving any children
        // (the CharacterController lives on a child, so the root can be left behind
        // at a stale position by earlier edits or play sessions).
        var root = player.transform.root;
        if (root != player.transform && (root.position - spawn.position).sqrMagnitude > 0.01f)
        {
            Undo.RecordObject(root, "Move Player To Tower");
            var kids = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in root) kids.Add(c);
            var worlds = new Vector3[kids.Count];
            var rots = new Quaternion[kids.Count];
            for (int i = 0; i < kids.Count; i++) { worlds[i] = kids[i].position; rots[i] = kids[i].rotation; }
            root.SetPositionAndRotation(spawn.position, spawn.rotation);
            for (int i = 0; i < kids.Count; i++) kids[i].SetPositionAndRotation(worlds[i], rots[i]);
        }

        if (player.GetComponent<StarterAssets.FirstPersonController>() != null)
        {
            AddIfMissing<FirstPersonCrouchSlide>(player.gameObject);
            AddIfMissing<FirstPersonMomentum>(player.gameObject);
            AddIfMissing<FirstPersonMantle>(player.gameObject);
            AddIfMissing<FirstPersonWallRun>(player.gameObject);
            AddIfMissing<FirstPersonCameraTilt>(player.gameObject);
            AddIfMissing<FirstPersonSprintFov>(player.gameObject);
            AddIfMissing<FirstPersonCameraBob>(player.gameObject);
            AddIfMissing<FirstPersonGrab>(player.gameObject);
            SetCameraFov(player.gameObject);
        }
    }

    /// <summary>Sets the walking/sprint FOV on FirstPersonSprintFov (private serialized fields).</summary>
    static void SetCameraFov(GameObject player)
    {
        var fov = player.GetComponent<FirstPersonSprintFov>();
        if (fov == null) return;
        var so = new SerializedObject(fov);
        so.FindProperty("normalFov").floatValue = BaseFov;
        so.FindProperty("sprintFov").floatValue = SprintFov;
        so.FindProperty("maxFov").floatValue = MaxFov;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AddIfMissing<T>(GameObject target) where T : Component
    {
        if (target.GetComponent<T>() == null) Undo.AddComponent<T>(target);
    }

    static CharacterController AddPlayerRig()
    {
        string path = KowloonSpawn.FindPlayerRigPath();
        if (path == null) return null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        rig.name = "Player";
        Undo.RegisterCreatedObjectUndo(rig, "Add Player");
        foreach (Camera cam in Camera.allCameras)
            if (cam.CompareTag("MainCamera") && !cam.transform.IsChildOf(rig.transform))
            {
                Undo.RecordObject(cam.gameObject, "Add Player");
                cam.gameObject.SetActive(false);
            }
        return rig.GetComponentInChildren<CharacterController>();
    }

    // ------------------------------------------------------------------ building blocks

    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject Box(Transform p, string name, Vector3 center, Vector3 size, Material m, bool collider = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(p, false);
        go.transform.position = center;
        go.transform.localScale = size;
        if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    /// <summary>Slab piece whose top surface is exactly at topY.</summary>
    static void Slab(Transform p, string name, Rect r, float topY)
    {
        Box(p, $"{name}_{r.x:0.#}_{r.y:0.#}_{r.width:0.#}_{r.height:0.#}",
            new Vector3(r.x + r.width * 0.5f, topY - SlabT * 0.5f, r.y + r.height * 0.5f),
            new Vector3(r.width, SlabT, r.height), blockMat);
    }

    /// <summary>Sloped slab whose top surface runs exactly from topStart to topEnd.</summary>
    static GameObject Ramp(Transform p, string name, Vector3 topStart, Vector3 topEnd, float width, Material m, float thickness)
    {
        Vector3 along = topEnd - topStart;
        Quaternion rotation = Quaternion.LookRotation(along.normalized, Vector3.up);
        Vector3 surfaceNormal = rotation * Vector3.up;
        GameObject go = Box(p, name, (topStart + topEnd) * 0.5f - surfaceNormal * (thickness * 0.5f),
                            new Vector3(width, thickness, along.magnitude), m);
        go.transform.rotation = rotation;
        return go;
    }

    static void PointLight(Transform p, Vector3 pos, float range, float intensity, Color color)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(p, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
    }

    /// <summary>Rect minus a hole: up to 3 pieces (west, east, north strip).</summary>
    static Rect[] Minus(Rect full, Rect hole)
    {
        return new[]
        {
            new Rect(full.x, full.y, hole.x - full.x, full.height),                              // west
            new Rect(hole.xMax, full.y, full.xMax - hole.xMax, full.height),                    // east
            new Rect(hole.x, hole.yMax, hole.width, full.yMax - hole.yMax),                     // north strip
        };
    }

    // ------------------------------------------------------------------ materials

    static void CreateMaterials()
    {
        groundMat = Mat("GB_Ground", new Color(0.42f, 0.42f, 0.42f));
        blockMat = Mat("GB_CityBlock", new Color(0.56f, 0.56f, 0.58f));
        stairMat = Mat("GB_Stairs", new Color(0.45f, 0.55f, 0.7f));
        plankMat = Mat("GB_Furniture", new Color(0.66f, 0.62f, 0.56f));
        hazardMat = Mat("GB_Hazard", new Color(0.85f, 0.3f, 0.25f));
        vaultMat = Mat("GB_Vault", new Color(0.92f, 0.86f, 0.55f));
        beamMat = Glow("GB_Goal_Beam", new Color(1f, 0.45f, 0.3f), 2f);
    }

    static Material Glow(string name, Color color, float strength)
    {
        Material m = Mat(name, color);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Mat(string name, Color color)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Showcase")) AssetDatabase.CreateFolder("Assets", "Showcase");
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Showcase", "Greybox");
        string path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(material);
        return material;
    }
}
