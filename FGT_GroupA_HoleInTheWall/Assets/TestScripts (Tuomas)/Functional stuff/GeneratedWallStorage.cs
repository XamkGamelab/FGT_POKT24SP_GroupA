
using System.Collections.Generic;
using UnityEngine;

public class GeneratedWallStorage : SingletonMono<GeneratedWallStorage>
{
    [System.Serializable]
    private struct InitialWall
    {
        public GameObject wall;
        public ObstacleManager.Difficulty difficulty;
    }

    [Header("Initial Wall Shapes")]
    [SerializeField] private List<InitialWall> initialWalls = new();

    private readonly Dictionary<GameObject, ObstacleManager.Difficulty> generatedWalls = new();

    public IReadOnlyDictionary<GameObject, ObstacleManager.Difficulty> GeneratedWalls =>
        generatedWalls;

    public int Count => generatedWalls.Count;

    private void Awake()
    {
        GameManager.RunStartEvent.AddListener(InitializeRun);
        GameManager.EndGameEvent.AddListener(ResetRun);
    }

    protected override void OnDestroy()
    {
        GameManager.RunStartEvent.RemoveListener(InitializeRun);
        GameManager.EndGameEvent.RemoveListener(ResetRun);
        base.OnDestroy();
    }

    private void InitializeRun()
    {
        ResetRun();
    }

    private void ResetRun()
    {
        foreach (GameObject wall in new List<GameObject>(generatedWalls.Keys))
        {
            if (wall == null || IsInitialWall(wall))
                continue;

            MeshFilter filter = wall.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
                Destroy(filter.sharedMesh);

            Destroy(wall);
        }

        generatedWalls.Clear();
        foreach (InitialWall initialWall in initialWalls)
        {
            if (initialWall.wall != null)
                generatedWalls[initialWall.wall] = initialWall.difficulty;
        }
    }

    private bool IsInitialWall(GameObject wall)
    {
        foreach (InitialWall initialWall in initialWalls)
        {
            if (initialWall.wall == wall)
                return true;
        }

        return false;
    }

    // =========================================================
    // STORE GENERATED WALL
    // =========================================================

    public GameObject StoreWall(GameObject sourceWall, ObstacleManager.Difficulty difficulty)
    {
        if (sourceWall == null)
            return null;

        MeshFilter sourceFilter =
            sourceWall.GetComponent<MeshFilter>();

        MeshRenderer sourceRenderer =
            sourceWall.GetComponent<MeshRenderer>();

        if (sourceFilter == null ||
            sourceFilter.sharedMesh == null ||
            sourceRenderer == null)
        {
            Debug.LogError("Cannot store invalid wall.");
            return null;
        }

        // Create an independent copy of the generated mesh.
        Mesh storedMesh = Instantiate(
            sourceFilter.sharedMesh
        );

        storedMesh.name =
            "GeneratedWallMesh_" + generatedWalls.Count;

        // Create an empty runtime wall template.
        GameObject storedWall = new GameObject(
            "GeneratedWall_" + generatedWalls.Count
        );

        storedWall.SetActive(false);

        storedWall.transform.SetParent(transform, false);

        storedWall.transform.localPosition = Vector3.zero;
        storedWall.transform.localRotation = Quaternion.identity;

        storedWall.transform.localScale =
            sourceWall.transform.lossyScale;

        storedWall.layer = sourceWall.layer;
        storedWall.tag = sourceWall.tag;

        // MeshFilter
        MeshFilter filter =
            storedWall.AddComponent<MeshFilter>();

        filter.sharedMesh = storedMesh;

        // MeshRenderer
        MeshRenderer renderer =
            storedWall.AddComponent<MeshRenderer>();

        renderer.sharedMaterials =
            sourceRenderer.sharedMaterials;

        // MeshCollider
        MeshCollider collider =
            storedWall.AddComponent<MeshCollider>();

        collider.convex = false;
        collider.sharedMesh = storedMesh;

        generatedWalls.Add(storedWall, difficulty);

        Debug.Log(
            $"Wall stored successfully. " +
            $"Total generated walls: {generatedWalls.Count}"
        );

        return storedWall;
    }

    // =========================================================
    // GET STORED WALL
    // =========================================================

    public GameObject GetWall(int index)
    {
        if (index < 0 || index >= generatedWalls.Count)
            return null;

        int currentIndex = 0;
        foreach (GameObject wall in generatedWalls.Keys)
        {
            if (currentIndex == index)
                return wall;

            currentIndex++;
        }

        return null;
    }

    public GameObject GetRandomWall()
    {
        if (generatedWalls.Count == 0)
            return null;

        return GetWall(Random.Range(0, generatedWalls.Count));
    }

    public GameObject GetRandomWall(ObstacleManager.Difficulty difficulty)
    {
        for (int candidate = (int)difficulty; candidate >= 0; candidate--)
        {
            List<GameObject> matchingWalls = new();
            foreach (KeyValuePair<GameObject, ObstacleManager.Difficulty> entry in generatedWalls)
            {
                if (entry.Key != null && (int)entry.Value == candidate)
                    matchingWalls.Add(entry.Key);
            }

            if (matchingWalls.Count > 0)
            {
                if (candidate != (int)difficulty)
                {
                    Debug.LogWarning(
                        $"No {difficulty} wall is stored yet. " +
                        $"Using a {((ObstacleManager.Difficulty)candidate)} wall instead."
                    );
                }

                return matchingWalls[Random.Range(0, matchingWalls.Count)];
            }
        }

        return null;
    }

    // =========================================================
    // SPAWN STORED WALL
    // =========================================================

    public GameObject SpawnWall(
        int index,
        Vector3 position,
        Quaternion rotation)
    {
        GameObject template = GetWall(index);

        if (template == null)
            return null;

        GameObject instance = Instantiate(
            template,
            position,
            rotation
        );

        instance.SetActive(true);

        return instance;
    }

    public GameObject SpawnRandomWall(
        Vector3 position,
        Quaternion rotation)
    {
        GameObject template = GetRandomWall();
        if (template == null)
            return null;

        GameObject instance = Instantiate(template, position, rotation);
        instance.SetActive(true);
        return instance;
    }
}
