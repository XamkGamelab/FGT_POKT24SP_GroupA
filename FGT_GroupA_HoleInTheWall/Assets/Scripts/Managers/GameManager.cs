using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UniRx;
using UnityEngine.SceneManagement;
using Mediapipe.Unity;
using Mediapipe.Unity.Sample;

public class GameManager : SingletonMono<GameManager>
{
    public enum GameState
    {
        Menu,
        GameOn,
        Paused
    }

    [Header("Game")]
    private float gameSpeed = 0f;
    public float GameSpeed => gameSpeed;

    [SerializeField] float gameSpeedDecrease = .1f;

    [SerializeField] private float startGameSpeed = 5f;
    [SerializeField] private float minGameSpeed = 5f;
    [SerializeField] private float wallWaitTime = 1f;
    [SerializeField] private float pauseToGameCountdown = 3f;

    private bool pauseCountdownActive;
    private Coroutine pauseCountdownCoroutine;
    private Coroutine startGameCoroutine;
    private IDisposable startGameSubscription;
    private int selectedSceneBuildIndex = -1;
    private Scene selectedScene;
    private GameState previousGameState = GameState.Menu;
    public float WallWaitTime => wallWaitTime;

    [Header("Player")]
    [SerializeField] private GameObject playerPrefab  = null;
    [SerializeField] private Transform playerHolder  = null;
    private List<Player> players = new List<Player>();

    [Header("Music")]
    [SerializeField] private AudioSource menuMusicStart = null;
    [SerializeField] private AudioSource menuMusicLoop = null;
    [SerializeField] private AudioSource gameMusic = null;


    public static readonly UnityEvent CheckForStartGameEvent = new UnityEvent();
    public static readonly UnityEvent RunStartEvent = new UnityEvent();
    public static Action OnInitBodyController = delegate { };

    public static readonly UnityEvent EndGameEvent = new UnityEvent();
    public static readonly UnityEventBool OnPauseGameEvent = new UnityEventBool();

    public static readonly UnityEvent OnObstaclePassEvent = new UnityEvent();
    public static readonly UnityEventInt ChangeMapEvent = new UnityEventInt();


    private ReactiveProperty<GameState> curGameState = new ReactiveProperty<GameState>(GameState.Menu);
    public GameState CurGameState => curGameState.Value;

    private float gameTime = 0f;
    public int LastScore { get; private set; }

    private void Awake()
    {
        CheckForStartGameEvent.AddListener(HandleCheckForStartGame);
        ChangeMapEvent.AddListener(HandleChangeMap);
        EndGameEvent.AddListener(HandleEndGame);
        OnPauseGameEvent.AddListener(HandlePauseGame);
        OnObstaclePassEvent.AddListener(CheckForGameSpeed);

        curGameState.ObserveOnMainThread().Subscribe(state =>
        {
            if (previousGameState == GameState.Paused && state == GameState.GameOn)
            {
                if (pauseCountdownCoroutine != null)
                    StopCoroutine(pauseCountdownCoroutine);

                pauseCountdownCoroutine = StartCoroutine(StartFromPauseTimer(state));
            }
            else
            {
                previousGameState = state;
            }
        });

        SceneManager.LoadScene(1, LoadSceneMode.Additive);
    }

    private void HandleChangeMap(int buildIndex)
    {
        if (selectedSceneBuildIndex == buildIndex)
            return;

        int previousSceneBuildIndex = selectedSceneBuildIndex;
        selectedSceneBuildIndex = buildIndex;

        if (previousSceneBuildIndex >= 0)
            SceneManager.UnloadSceneAsync(previousSceneBuildIndex);

        SceneManager.LoadScene(buildIndex, LoadSceneMode.Additive);
        selectedScene = SceneManager.GetSceneByBuildIndex(buildIndex);
    }

    private void HandleCheckForStartGame()
    {
        if (CurGameState != GameState.Menu || startGameCoroutine != null || startGameSubscription != null)
            return;

        if (!CanAccessCameraFeed(out string cameraError))
        {
            Debug.LogError($"Cannot start game: {cameraError}");
            return;
        }

        if (selectedSceneBuildIndex < 0)
        {
            Debug.LogError("Cannot start game because no arena scene has been selected.", this);
            return;
        }

        startGameCoroutine = StartCoroutine(LoadArenaAndStartGame());
    }

    private IEnumerator LoadArenaAndStartGame()
    {
        if (!selectedScene.IsValid() || !selectedScene.isLoaded)
        {
            AsyncOperation loadOperation = SceneManager.LoadSceneAsync(selectedSceneBuildIndex, LoadSceneMode.Additive);
            if (loadOperation == null)
            {
                Debug.LogError($"Failed to start loading scene at build index {selectedSceneBuildIndex}.", this);
                startGameCoroutine = null;
                yield break;
            }

            yield return loadOperation;
            selectedScene = SceneManager.GetSceneByBuildIndex(selectedSceneBuildIndex);
        }

        if (!selectedScene.IsValid() || !selectedScene.isLoaded)
        {
            Debug.LogError($"Scene at build index {selectedSceneBuildIndex} did not load successfully.", this);
            startGameCoroutine = null;
            yield break;
        }

        startGameCoroutine = null;

        RunStartEvent.Invoke();
        gameTime = 0f;
        time = TimeSpan.Zero;
        gameSpeed = startGameSpeed;
        LastScore = 0;
        ResetPauseCountdown();
        UIScoreController.ChangeGameTimeUIEvent.Invoke("00:00:000");
        curGameState.Value = GameState.Paused;

        startGameSubscription = SpawnPlayers().ToObservable()
            .SelectMany(PoseRouter.Instance.HandleBodyCalibration())
            .Subscribe(
            onSuccess =>
            {
                startGameSubscription = null;
                CanvasManager.CloseCanvas.Invoke(CanvasManager.CanvasType.Overlay);
                StartGame();
            }, onError =>
            {
                startGameSubscription = null;
                EndGameEvent.Invoke();
                CanvasManager.ShowCanvas.Invoke("MainMenu");
            });
    }

    private void HandleEndGame()
    {
        if (players.Count > 0)
            LastScore = players[0].Score;

        if (startGameCoroutine != null)
        {
            StopCoroutine(startGameCoroutine);
            startGameCoroutine = null;
        }

        if (startGameSubscription != null)
        {
            startGameSubscription.Dispose();
            startGameSubscription = null;
        }

        ResetPauseCountdown();
        GUIDrawHelper.Instance.Hide();
        curGameState.Value = GameState.Menu;
        DeletePlayers();
    }

    private void HandlePauseGame(bool isPaused)
    {
        if (isPaused)
        {
            ResetPauseCountdown();
            GUIDrawHelper.Instance.ShowInstruction("Paused");
        }
        else
        {
            GUIDrawHelper.Instance.Hide();
        }

        curGameState.Value = isPaused ? GameState.Paused : GameState.GameOn;
    }

    private void ResetPauseCountdown()
    {
        if (pauseCountdownCoroutine != null)
        {
            StopCoroutine(pauseCountdownCoroutine);
            pauseCountdownCoroutine = null;
        }

        pauseCountdownActive = false;
        if (GUIDrawHelper.Instance != null)
            GUIDrawHelper.Instance.Hide();
    }

    protected override void OnDestroy()
    {
        if (startGameCoroutine != null)
        {
            StopCoroutine(startGameCoroutine);
            startGameCoroutine = null;
        }

        if (startGameSubscription != null)
        {
            startGameSubscription.Dispose();
            startGameSubscription = null;
        }

        ResetPauseCountdown();
        CheckForStartGameEvent.RemoveListener(HandleCheckForStartGame);
        ChangeMapEvent.RemoveListener(HandleChangeMap);
        EndGameEvent.RemoveListener(HandleEndGame);
        OnPauseGameEvent.RemoveListener(HandlePauseGame);
        OnObstaclePassEvent.RemoveListener(CheckForGameSpeed);
        base.OnDestroy();
    }

    private bool CanAccessCameraFeed(out string error)
    {
        if (ImageSourceProvider.ImageSource is not WebCamSource webcamSource)
        {
            error = "The active image source is not a webcam.";
            return false;
        }

        if (WebCamTexture.devices == null || WebCamTexture.devices.Length == 0)
        {
            error = "No camera device is available.";
            return false;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                UnityEngine.Android.Permission.Camera))
        {
            error = "Camera permission is not granted.";
            return false;
        }
#elif UNITY_IOS && !UNITY_EDITOR
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
        {
            error = "Camera permission is not granted.";
            return false;
        }
#endif

        WebCamTexture feed = webcamSource.GetCurrentTexture() as WebCamTexture;
        if (!webcamSource.isPrepared || !webcamSource.isPlaying ||
            feed == null || feed.width <= 16 || feed.height <= 16)
        {
            error = "The camera feed is not running or has not initialized yet.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    // Start is called before the first frame update
    private void Start()
    {
        //PlayMenuMusic();
    }

    private IEnumerator StartFromPauseTimer(GameState state)
    {
        pauseCountdownActive = true;
        float remainingTime = Mathf.Max(0f, pauseToGameCountdown);

        int displayedCountdown = Mathf.CeilToInt(remainingTime);
        GUIDrawHelper.Instance.ShowCountdown("Starting in", displayedCountdown);

        while (remainingTime > 0f)
        {
            remainingTime -= Time.deltaTime;
            int nextCountdown = Mathf.CeilToInt(Mathf.Max(0f, remainingTime));
            if (nextCountdown != displayedCountdown)
            {
                displayedCountdown = nextCountdown;
                GUIDrawHelper.Instance.UpdateCountdown(displayedCountdown);
            }
            yield return null;
        }

        GUIDrawHelper.Instance.Hide();
        pauseCountdownActive = false;
        pauseCountdownCoroutine = null;

        previousGameState = state;
    }

    private void StartGame()
    {
        // PlayGameMusic();
        curGameState.Value = GameState.GameOn;
        CanvasManager.ShowGameCanvas.Invoke();
        ObstacleManager.NextTurnEvent.Invoke();
    }

    public void EndGameWithLeaderboardEntry()
    {
        EndGameEvent.Invoke();
        CanvasManager.ShowCanvas.Invoke("LeaderboardEntry");
    }

    private void Update()
    {
        if (CurGameState != GameState.GameOn || pauseCountdownActive)
            return;

        AddToGameTime();
    }

    TimeSpan time;
    void AddToGameTime()
    {
        gameTime += Time.deltaTime;

        time = TimeSpan.FromSeconds(gameTime);

        // Muotoillaan merkkijonoksi: mm (minuutit), ss (sekunnit), fff (millisekunnit)
        string _formattedTime = string.Format("{0:D2}:{1:D2}:{2:D3}",
            time.Minutes,
            time.Seconds,
            time.Milliseconds);

        UIScoreController.ChangeGameTimeUIEvent.Invoke(_formattedTime);
    }
    private void PlayMenuMusic()
    {
        gameMusic.Stop();
        menuMusicStart.Play();
        menuMusicLoop.PlayDelayed(menuMusicStart.clip.length);
    }

    private void PlayGameMusic()
    {
        menuMusicStart.Stop();
        menuMusicLoop.Stop();
        gameMusic.Play();

        print(menuMusicLoop.isPlaying);
    }
    private void DeletePlayers()
    {
        if (players.Count <= 0)
            return;

        foreach (Player item in players)
        {
            Destroy(item.gameObject);
        }
        players.Clear();
    }

    private void CheckForGameSpeed()
    {
        gameSpeed = Mathf.Clamp(gameSpeed - gameSpeedDecrease, minGameSpeed, startGameSpeed);
    }

    private IEnumerator SpawnPlayers()
    {
        if (playerPrefab == null)
            yield return null;

        Player _playerInstance = Instantiate(playerPrefab, playerHolder).GetComponent<Player>();

        PoseRouter.AddPlayerToBodyControllerEvent.Invoke(_playerInstance);
        players.Add(_playerInstance);
    }

}
