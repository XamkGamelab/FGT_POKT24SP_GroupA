using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;

public class ObstacleManager : SingletonMono<ObstacleManager>
{
    public enum Difficulty
    {
        Easy,
        Medium,
        Hard
    }

    public enum TurnType
    {
        Wall,
        Pose
    }

    [Header("Difficulty Progression")]
    [Min(1)]
    [SerializeField] private int mediumDifficultyTurnThreshold = 10;
    [Min(1)]
    [SerializeField] private int hardDifficultyTurnThreshold = 30;
    [Range(0, 100)]
    [SerializeField] private int poseTurnPercent = 30;

    [Header("Difficulty Score Multipliers")]
    [SerializeField] private float[] scoreMultipliers = new float[3] { 1f, 1.5f, 2f };

    [SerializeField] private ObstacleObject[] obstacles = null;

    [SerializeField] Transform obstacleSpawnPoint = null;
    [SerializeField] Transform obstacleHolder = null;

    private int turnsStarted;
    public Difficulty CurrentDifficulty { get; private set; } = Difficulty.Easy;

    private ObstacleObject curObstacle = null;
    private Coroutine wallMoveCoroutine;
    public static readonly UnityEvent NextTurnEvent = new UnityEvent();
    public static event Action<Difficulty> OnStartPoseRecording = delegate { };
    // Start is called before the first frame update

    private void Awake()
    {
        NextTurnEvent.AddListener(HandleNextTurn);
        GameManager.RunStartEvent.AddListener(InitializeRun);
        GameManager.EndGameEvent.AddListener(ResetRun);
    }

    protected override void OnDestroy()
    {
        NextTurnEvent.RemoveListener(HandleNextTurn);
        GameManager.RunStartEvent.RemoveListener(InitializeRun);
        GameManager.EndGameEvent.RemoveListener(ResetRun);
        base.OnDestroy();
    }

    private void HandleNextTurn()
    {
        UpdateDifficulty();

        if (GetTurnType() == TurnType.Pose)
        {
            OnStartPoseRecording(CurrentDifficulty);
        }
        else if (obstacles != null && obstacles.Length > 0 &&
                 obstacles[0] != null && obstacleSpawnPoint != null)
        {
            SpawnObject(obstacles[0], obstacleSpawnPoint.position, CurrentDifficulty);
            wallMoveCoroutine = StartCoroutine(PlayWallMoveAnimations(curObstacle));
        }
        else
        {
            Debug.LogError("ObstacleManager is missing a wall prefab or spawn point.");
        }
    }

    private void InitializeRun()
    {
        ResetRun();
    }

    private void ResetRun()
    {
        if (wallMoveCoroutine != null)
        {
            StopCoroutine(wallMoveCoroutine);
            wallMoveCoroutine = null;
        }

        DestroyObstacles();
        curObstacle = null;
        turnsStarted = 0;
        CurrentDifficulty = Difficulty.Easy;
    }

    private void DestroyObstacles()
    {
        if (obstacleHolder == null)
            return;

        for (int i = obstacleHolder.childCount; i > 0; i--)
            Destroy(obstacleHolder.GetChild(i - 1).gameObject);
    }

    private void UpdateDifficulty()
    {
        turnsStarted++;
        int mediumThreshold = Mathf.Max(1, mediumDifficultyTurnThreshold);
        int hardThreshold = Mathf.Max(mediumThreshold, hardDifficultyTurnThreshold);

        if (turnsStarted >= hardThreshold)
            CurrentDifficulty = Difficulty.Hard;
        else if (turnsStarted >= mediumThreshold)
            CurrentDifficulty = Difficulty.Medium;
        else
            CurrentDifficulty = Difficulty.Easy;
    }

    private TurnType GetTurnType()
    {
        return UnityEngine.Random.Range(0, 101) < poseTurnPercent ? TurnType.Pose : TurnType.Wall;
    }

    private void SpawnObject(ObstacleObject _go, Vector3 _pos, Difficulty difficulty)
    {
        curObstacle = Instantiate(_go, _pos, Quaternion.identity, obstacleHolder);
        curObstacle.SetDifficulty(difficulty, GetScoreMultiplier(difficulty));
    }

    private float GetScoreMultiplier(Difficulty difficulty)
    {
        return scoreMultipliers[Mathf.Clamp((int)difficulty, 0, scoreMultipliers.Length - 1)];
    }

    private IEnumerator PlayWallMoveAnimations(ObstacleObject obstacle)
    {
        //Start animations etc.
        //Get the time of them and wait for that long
        //for now a variable in GmaeManager

        yield return new WaitUntil(() => obstacle == null ||
            GameManager.Instance.CurGameState == GameManager.GameState.GameOn);
        if (obstacle == null || GameManager.Instance.CurGameState != GameManager.GameState.GameOn)
            yield break;

        yield return new WaitForSeconds(GameManager.Instance.WallWaitTime);
        if (obstacle != null && GameManager.Instance.CurGameState == GameManager.GameState.GameOn)
            obstacle.StartMove(GameManager.Instance.GameSpeed);

        wallMoveCoroutine = null;

    }
}
