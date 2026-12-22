
using UnityEngine;

public class WallGenerator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject gapObject;

    [Header("Lane Settings")]
    [SerializeField] private float laneSpacing = 4f;

    [SerializeField]
    private Vector3 laneDirection = Vector3.forward;
    [SerializeField]
    private Vector3 spawnOffset = Vector3.down;

    [Header("Generation Settings")]
    [SerializeField] private bool generateOnStart = true;

    private ObstacleManager.Difficulty difficulty = ObstacleManager.Difficulty.Easy;

    private const int LaneCount = 3;

    private bool hasGenerated;

    private void OnEnable()
    {
        GameManager.RunStartEvent.AddListener(ResetForRun);
        GameManager.EndGameEvent.AddListener(ResetForRun);
    }

    private void OnDisable()
    {
        GameManager.RunStartEvent.RemoveListener(ResetForRun);
        GameManager.EndGameEvent.RemoveListener(ResetForRun);
    }

    private void ResetForRun()
    {
        hasGenerated = false;
        difficulty = ObstacleManager.Difficulty.Easy;
    }

    private void Start()
    {
        if (generateOnStart)
            GenerateWall();
    }

    public void SetDifficulty(ObstacleManager.Difficulty newDifficulty)
    {
        difficulty = newDifficulty;
    }

    [ContextMenu("Generate Wall")]
    public void GenerateWall()
    {
        if (!Application.isPlaying || hasGenerated)
            return;


        if (GeneratedWallStorage.Instance == null || gapObject == null)
        {
            Debug.LogError("WallGenerator is missing references.");
            return;
        }

        if (GeneratedWallStorage.Instance.Count == 0)
        {
            Debug.LogWarning("No recorded wall shapes available.");
            return;
        }

        GameObject poseWall = GeneratedWallStorage.Instance.GetRandomWall(difficulty);

        if (poseWall == null)
        {
            Debug.LogWarning($"No stored wall is available for {difficulty} difficulty.");
            return;
        }

        // Randomly select one of the three lanes.
        int poseLane = Random.Range(0, LaneCount);

        Vector3 direction = transform.TransformDirection(
            laneDirection.normalized
        );

        for (int lane = 0; lane < LaneCount; lane++)
        {
            // Center the three lanes around this GameObject.
            Vector3 position = transform.position + spawnOffset + direction * laneSpacing * (lane - 1);

            GameObject prefab = lane == poseLane ? poseWall : gapObject;

            GameObject spawnedWall = Instantiate(
                prefab,
                position,
                prefab.transform.rotation,
                transform
            );

            spawnedWall.SetActive(true);

            spawnedWall.name = lane == poseLane
                ? "PoseWall_Lane_" + lane
                : "SolidWall_Lane_" + lane;
        }

        hasGenerated = true;

        Debug.Log(
            $"Wall generated. Pose wall is in lane {poseLane + 1}."
        );
    }
}
