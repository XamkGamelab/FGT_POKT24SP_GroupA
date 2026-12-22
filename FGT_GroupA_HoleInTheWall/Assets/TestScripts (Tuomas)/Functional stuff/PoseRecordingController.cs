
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
            ShowInstruction(statusMessage);
            ObstacleManager.NextTurnEvent.Invoke();
            GUIDrawHelper.Instance.Hide();
            return;
        }

        state = RecordingState.Recording;

        statusMessage = "Prepare your pose.";
        ShowInstruction(statusMessage);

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
            ShowCountdown("Make a pose to create a wall!", countdownRemaining);

            yield return new WaitForSecondsRealtime(1f);
        }

        countdownRemaining = 0;

        state = RecordingState.Capturing;

        statusMessage = "Generating wall...";
        ShowInstruction(statusMessage);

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
        HideOverlay();
    }

    private void ShowInstruction(string message)
    {
        if (GUIDrawHelper.Instance != null)
            GUIDrawHelper.Instance.ShowInstruction(message);
    }

    private void ShowCountdown(string message, int value)
    {
        if (GUIDrawHelper.Instance != null)
            GUIDrawHelper.Instance.ShowCountdown(message, value);
    }

    private void HideOverlay()
    {
        if (GUIDrawHelper.Instance != null)
            GUIDrawHelper.Instance.Hide();
    }
}
