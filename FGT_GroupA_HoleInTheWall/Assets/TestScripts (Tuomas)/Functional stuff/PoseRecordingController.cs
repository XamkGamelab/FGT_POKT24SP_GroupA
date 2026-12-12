
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PoseRecordingController : MonoBehaviour
{
    private enum RecordingState
    {
        Idle,
        Recording,
        Countdown,
        Capturing
    }

    [Header("References")]
    [SerializeField]
    private LivePoseSkeletonPreview posePreview;

    [SerializeField]
    private HumanoidCutGenerator cutGenerator;

    [SerializeField]
    private TrackedWallCutter wallCutter;

    [Header("Recording Settings")]
    [Min(1)]
    [SerializeField] private int countdownDuration = 3;

    [Header("Debug UI")]
    [SerializeField] private bool showDebugUI = true;

    private RecordingState state = RecordingState.Idle;

    private int countdownRemaining;
    private Coroutine captureCountdownCoroutine;
    private ObstacleManager.Difficulty recordingDifficulty = ObstacleManager.Difficulty.Easy;

    private string statusMessage = "";

    private void Start()
    {
        if (posePreview == null ||
            cutGenerator == null ||
            wallCutter == null ||
            GeneratedWallStorage.Instance == null)
        {
            Debug.LogError(
                "PoseRecordingController is missing references."
            );

            enabled = false;
            return;
        }

        ReturnToIdle();
    }

    private void OnEnable()
    {
        ObstacleManager.OnStartPoseRecording += StartRecording;
        GameManager.RunStartEvent.AddListener(ResetRunState);
        GameManager.EndGameEvent.AddListener(ResetRunState);
    }

    private void OnDisable()
    {
        ObstacleManager.OnStartPoseRecording -= StartRecording;
        GameManager.RunStartEvent.RemoveListener(ResetRunState);
        GameManager.EndGameEvent.RemoveListener(ResetRunState);
    }

    private void ResetRunState()
    {
        if (captureCountdownCoroutine != null)
        {
            StopCoroutine(captureCountdownCoroutine);
            captureCountdownCoroutine = null;
        }

        recordingDifficulty = ObstacleManager.Difficulty.Easy;
        statusMessage = string.Empty;
        ReturnToIdle();
    }

    // =========================================================
    // START RECORDING
    // =========================================================

    private void StartRecording(ObstacleManager.Difficulty difficulty)
    {
        if (state != RecordingState.Idle)
            return;

        recordingDifficulty = difficulty;
        cutGenerator.SetDifficulty(difficulty);

        if (!posePreview.TryGetMappedPoints(out _))
        {
            statusMessage = "No pose detected.";
            ReturnToIdle();
            return;
        }

        state = RecordingState.Recording;

        statusMessage = "Prepare your pose.";

        posePreview.SetPreviewVisible(true);

        cutGenerator.SetLivePreview(true);

        Debug.Log("Pose recording mode enabled.");

        captureCountdownCoroutine = StartCoroutine(CaptureCountdown());
    }

    // =========================================================
    // COUNTDOWN
    // =========================================================

    private IEnumerator CaptureCountdown()
    {
        state = RecordingState.Countdown;

        statusMessage = "Hold your pose!";

        for (int i = countdownDuration; i > 0; i--)
        {
            countdownRemaining = i;

            yield return new WaitForSecondsRealtime(1f);
        }

        countdownRemaining = 0;

        state = RecordingState.Capturing;

        statusMessage = "Generating wall...";

        // Allow the UI to display the capturing state.
        yield return null;

        bool success = false;

        try
        {
            // Capture the current pose and generate the wall.
            success = wallCutter.CutWall(recordingDifficulty);
        }
        finally
        {
            ReturnToIdle();
        }

        captureCountdownCoroutine = null;
        statusMessage = success
            ? "Pose saved successfully!"
            : "Pose recording failed.";

        ObstacleManager.NextTurnEvent.Invoke();
    }

    // =========================================================
    // RESET RECORDING MODE
    // =========================================================

    private void ReturnToIdle()
    {
        state = RecordingState.Idle;

        countdownRemaining = 0;

        posePreview.SetPreviewVisible(false);

        cutGenerator.SetLivePreview(false);
    }

    // =========================================================
    // TEMPORARY DEBUG UI
    // =========================================================

    private void OnGUI()
    {
        //if (!showDebugUI)
        //    return;

        //GUILayout.BeginArea(
        //    new Rect(15, 15, 300, 170),
        //    GUI.skin.box
        //);

        //GUILayout.Label(
        //    "POSE RECORDING SYSTEM",
        //    GUI.skin.box
        //);

        //GUILayout.Label("State: " + state);

        //if (GeneratedWallStorage.Instance != null)
        //{
        //    GUILayout.Label(
        //        "Recorded walls: " + GeneratedWallStorage.Instance.Count
        //    );
        //}

        //GUILayout.Space(10);

        //switch (state)
        //{
        //    case RecordingState.Idle:
        //        GUILayout.Label("Waiting for a pose turn...");
        //        break;

        //    case RecordingState.Recording:
        //        GUILayout.Label("Press R to begin countdown.");
        //        GUILayout.Label("Press ESC to cancel.");
        //        break;

        //    case RecordingState.Countdown:
        //        GUILayout.Label(
        //            "Capturing in: " + countdownRemaining
        //        );
        //        break;

        //    case RecordingState.Capturing:
        //        GUILayout.Label("Generating wall...");
        //        break;
        //}

        //GUILayout.Space(5);

        //GUILayout.Label(statusMessage);

        //GUILayout.EndArea();

        // Show the pose prompt and countdown together.
        if (state == RecordingState.Countdown)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.label);
            promptStyle.fontSize = 36;
            promptStyle.fontStyle = FontStyle.Bold;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.Label(
                new Rect(Screen.width / 2f - 200f, 40f, 400f, 60f),
                "Make a pose!",
                promptStyle
            );

            GUIStyle countdownStyle =
                new GUIStyle(GUI.skin.label);

            countdownStyle.fontSize = 80;

            countdownStyle.fontStyle = FontStyle.Bold;

            countdownStyle.alignment =
                TextAnchor.MiddleCenter;

            countdownStyle.normal.textColor = Color.white;

            GUI.Label(
                new Rect(
                    Screen.width / 2f - 100f,
                    Screen.height / 2f - 100f,
                    200f,
                    200f
                ),
                countdownRemaining.ToString(),
                countdownStyle
            );
        }
    }
}
