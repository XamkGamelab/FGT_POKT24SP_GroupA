using Mediapipe.Tasks.Vision.PoseLandmarker;
using Mediapipe.Unity.Sample.PoseLandmarkDetection;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum HumanTrackingPoint
{
    Head = 0,
    LeftShoulder = 11,
    RightShoulder = 12,
    LeftElbow = 13,
    RightElbow = 14,
    LeftWrist = 15,
    RightWrist = 16,
    LeftHip = 23,
    RightHip = 24,
    LeftKnee = 25,
    RightKnee = 26,
    LeftAnkle = 27,
    RightAnkle = 28
}

public class PoseRouter : SingletonMono<PoseRouter>
{
    [Tooltip("Mirror the horizontal MediaPipe movement.")]
    [SerializeField] private bool mirrorMovement = true;
    private readonly object poseLock = new object();

    private List<Vector3> pendingLandmarks;
    private List<Vector3> pendingWorldLandmarks;
    private readonly Dictionary<HumanTrackingPoint, Vector3> trackingPoints = new Dictionary<HumanTrackingPoint, Vector3>();

    private bool poseReady = false;
    private volatile bool trackingLossPauseSent;
    private volatile bool trackingLossPauseQueued;
    private int poseVersion;
    private float capturedHipX;

    BodyController bodyController;
    public static UnityEvent<Player> AddPlayerToBodyControllerEvent = new UnityEvent<Player>();

    [Header("Play Area Calibration")]
    [SerializeField] private bool calibratePlayArea = true;
    [SerializeField] private float calibrationStandTime = 1f;
    [SerializeField] private float calibrationPositionThreshold = 0.5f;
    [SerializeField] private float centerCalibrationThreshold = 0.5f;
    [SerializeField] private float raisedArmThreshold = 0.03f;

    private enum CalibrationArm
    {
        Left,
        Right
    }

    private const int MinimumPoseLandmarkCount = 33;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void Awake()
    {
        AddPlayerToBodyControllerEvent.AddListener(HandlePlayerAdded);
        GameManager.RunStartEvent.AddListener(ResetRunState);
        GameManager.EndGameEvent.AddListener(ResetRunState);
    }

    protected override void OnDestroy()
    {
        AddPlayerToBodyControllerEvent.RemoveListener(HandlePlayerAdded);
        GameManager.RunStartEvent.RemoveListener(ResetRunState);
        GameManager.EndGameEvent.RemoveListener(ResetRunState);
        base.OnDestroy();
    }

    private void HandlePlayerAdded(Player player)
    {
        bodyController = player.GetComponent<BodyController>();
    }

    private void ResetRunState()
    {
        lock (poseLock)
        {
            pendingLandmarks = null;
            pendingWorldLandmarks = null;
            poseReady = false;
            poseVersion = 0;
        }

        trackingPoints.Clear();
        trackingLossPauseSent = false;
        trackingLossPauseQueued = false;
        capturedHipX = 0f;
        HideGuidance();
        bodyController = null;
    }

    private void OnEnable()
    {
        StartCoroutine(WaitForRunner());
    }

    public IEnumerator HandleBodyCalibration()
    {
        Debug.Log("[PoseRouter] Waiting for the body controller and a fresh pose.");
        yield return new WaitUntil(() => bodyController != null && poseReady);

        bodyController.calibrateAutomatically = false;
        bodyController.UpdateLandmarks(pendingLandmarks, pendingWorldLandmarks);
        yield return bodyController.HandleStartCalibrationCoroutine();

        if (!calibratePlayArea)
        {
            Debug.Log("[PoseRouter] Play area calibration skipped.");
            yield break;
        }

        yield return CapturePlayArea();
    }

    private IEnumerator CapturePlayArea()
    {
        ShowGuidance($"Move to the left edge of the play area, raise your left arm, and hold still for {calibrationStandTime:F1} seconds.");
        Debug.Log($"[PoseRouter] Move to the left edge of the play area, raise your left arm, and hold still for {calibrationStandTime:F1} seconds.");
        yield return CaptureStableHipX(CalibrationArm.Left);
        float leftX = capturedHipX;

        Debug.Log("[PoseRouter] Left edge captured. Lower your left arm.");
        Debug.Log($"[PoseRouter] Left position captured at tracking X={leftX:F3}.");

        Debug.Log($"[PoseRouter] Move to the right edge of the play area, raise your right arm, and hold still for {calibrationStandTime:F1} seconds.");
        yield return CaptureStableHipX(CalibrationArm.Right);
        float rightX = capturedHipX;

        Debug.Log("[PoseRouter] Right edge captured. Lower your right arm.");
        Debug.Log($"[PoseRouter] Right position captured at tracking X={rightX:F3}.");

        float centerX = (leftX + rightX) * 0.5f;
        yield return WaitForReturnToCenter(centerX);

        if (bodyController.CalibratePlayArea(leftX, rightX))
        {
            Debug.Log("[PoseRouter] Play area calibration succeeded.");
            ShowGuidance("Calibration complete. Starting game...");
        }
        else
        {
            Debug.LogError("[PoseRouter] Play area calibration failed.");
            ShowGuidance("Play area calibration failed.");
        }

        yield return new WaitForSecondsRealtime(1f);
        HideGuidance();
    }

    private IEnumerator CaptureStableHipX(CalibrationArm arm)
    {
        float stablePosition = 0f;
        float positionSum = 0f;
        float stableTime = 0f;
        int sampleCount = 0;
        int lastPoseVersion = -1;
        bool hasStablePosition = false;

        while (!hasStablePosition || stableTime < calibrationStandTime)
        {
            if (!TryGetRaisedArm(arm))
            {
                ShowGuidance(arm == CalibrationArm.Left
                    ? "Move to the LEFT edge and raise your LEFT arm."
                    : "Move to the RIGHT edge and raise your RIGHT arm.");
                stableTime = 0f;
                positionSum = 0f;
                sampleCount = 0;
                hasStablePosition = false;
                yield return null;
                continue;
            }

            ShowGuidance($"Hold still... {Mathf.Max(0f, calibrationStandTime - stableTime):F1}s");

            float currentHipX;
            int currentPoseVersion;
            if (TryGetHipX(out currentHipX, out currentPoseVersion) && currentPoseVersion != lastPoseVersion)
            {
                if (!hasStablePosition || Mathf.Abs(currentHipX - stablePosition) > calibrationPositionThreshold)
                {
                    stablePosition = currentHipX;
                    stableTime = 0f;
                    positionSum = currentHipX;
                    sampleCount = 1;
                    hasStablePosition = true;
                }
                else
                {
                    stableTime += Time.deltaTime;
                    positionSum += currentHipX;
                    sampleCount++;
                }

                lastPoseVersion = currentPoseVersion;
            }

            yield return null;
        }

        capturedHipX = positionSum / sampleCount;
        ShowGuidance(arm == CalibrationArm.Left
            ? "Left edge captured. Lower your arm."
            : "Right edge captured. Lower your arm.");
    }

    private IEnumerator WaitForReturnToCenter(float centerX)
    {
        float stableTime = 0f;
        int lastPoseVersion = -1;
        float threshold = Mathf.Max(0f, centerCalibrationThreshold);

        while (stableTime < calibrationStandTime)
        {
            ShowGuidance(
                $"Return to the CENTER of the play area and hold still. " +
                $"{Mathf.Max(0f, calibrationStandTime - stableTime):F1}s");

            if (TryGetHipX(out float hipX, out int currentPoseVersion) &&
                currentPoseVersion != lastPoseVersion)
            {
                if (Mathf.Abs(hipX - centerX) <= threshold)
                    stableTime += Time.deltaTime;
                else
                    stableTime = 0f;

                lastPoseVersion = currentPoseVersion;
            }

            yield return null;
        }

        ShowGuidance("Center position captured.");
        Debug.Log("[PoseRouter] Returned to the center of the play area.");
    }

    private void ShowGuidance(string message)
    {
        UniRx.MainThreadDispatcher.Send(ShowGuidanceOnMainThread, message);
    }

    private void ShowGuidanceOnMainThread(object message)
    {
        if (GUIDrawHelper.Instance != null)
            GUIDrawHelper.Instance.ShowInstruction((string)message);
    }

    private void HideGuidance()
    {
        UniRx.MainThreadDispatcher.Send(HideGuidanceOnMainThread, null);
    }

    private void HideGuidanceOnMainThread(object state)
    {
        if (GUIDrawHelper.Instance != null)
            GUIDrawHelper.Instance.Hide();
    }

    private bool TryGetRaisedArm(CalibrationArm arm)
    {
        lock (poseLock)
        {
            if (pendingLandmarks == null || pendingLandmarks.Count < MinimumPoseLandmarkCount)
                return false;

            int shoulderIndex;
            int elbowIndex;
            int wristIndex;

            if (arm == CalibrationArm.Left)
            {
                shoulderIndex = (int)HumanTrackingPoint.LeftShoulder;
                elbowIndex = (int)HumanTrackingPoint.LeftElbow;
                wristIndex = (int)HumanTrackingPoint.LeftWrist;
            }
            else
            {
                shoulderIndex = (int)HumanTrackingPoint.RightShoulder;
                elbowIndex = (int)HumanTrackingPoint.RightElbow;
                wristIndex = (int)HumanTrackingPoint.RightWrist;
            }

            bool wristRaised = pendingLandmarks[wristIndex].y > pendingLandmarks[shoulderIndex].y + raisedArmThreshold;
            bool elbowRaised = pendingLandmarks[elbowIndex].y > pendingLandmarks[shoulderIndex].y + raisedArmThreshold;
            return wristRaised || elbowRaised;
        }
    }

    private bool TryGetHipX(out float hipX, out int currentPoseVersion)
    {
        lock (poseLock)
        {
            int leftHipIndex = (int)HumanTrackingPoint.LeftHip;
            int rightHipIndex = (int)HumanTrackingPoint.RightHip;
            if (pendingLandmarks == null || pendingLandmarks.Count <= rightHipIndex)
            {
                hipX = 0f;
                currentPoseVersion = poseVersion;
                return false;
            }

            hipX = (pendingLandmarks[leftHipIndex].x + pendingLandmarks[rightHipIndex].x) * 0.5f;
            currentPoseVersion = poseVersion;
            return true;
        }
    }

    // ============================================================
    // WAIT FOR MEDIAPIPE
    // ============================================================

    private IEnumerator WaitForRunner()
    {
        while (
            PoseLandmarkerRunner.Instance == null
        )
        {
            yield return null;
        }


        PoseLandmarkerRunner.Instance.OnResult +=
            OnPoseResult;


        Debug.Log(
            "[PoseRouter] Connected to PoseLandmarkerRunner."
        );
    }


    // ============================================================
    // DISABLE
    // ============================================================

    private void OnDisable()
    {
        if (
            PoseLandmarkerRunner.Instance != null
        )
        {
            PoseLandmarkerRunner.Instance.OnResult -=
                OnPoseResult;
        }
    }


    // ============================================================
    // MEDIA PIPE RESULT
    // ============================================================

    private void OnPoseResult(PoseLandmarkerResult result)
    {
        if (result.poseLandmarks == null || result.poseLandmarks.Count == 0 || result.poseWorldLandmarks == null || result.poseWorldLandmarks.Count == 0)
        {
            HandleLostTracking();
            return;
        }

        var normalized = result.poseLandmarks[0].landmarks;
        var world = result.poseWorldLandmarks[0].landmarks;

        if (normalized == null || normalized.Count < MinimumPoseLandmarkCount || world == null || world.Count < MinimumPoseLandmarkCount)
        {
            HandleLostTracking();
            return;
        }

        if (trackingLossPauseSent || trackingLossPauseQueued)
            UniRx.MainThreadDispatcher.Send(HandleTrackingRestoredOnMainThread, null);

        List<Vector3> mapped = new List<Vector3>(normalized.Count);
        foreach (var landmark in normalized)
        {
            mapped.Add(new Vector3(
                mirrorMovement ? 1f - landmark.x : landmark.x,
                1f - landmark.y,
                -landmark.z
            ));
        }

        List<Vector3> mappedWorld = new List<Vector3>(world.Count);
        foreach (var landmark in world)
        {
            mappedWorld.Add(new Vector3(
                -landmark.x,
                -landmark.y,
                -landmark.z
            ));
        }

        lock (poseLock)
        {
            pendingLandmarks = mapped;
            pendingWorldLandmarks = mappedWorld;
            poseVersion++;
            poseReady = true;
        }
    }

    private void HandleTrackingRestoredOnMainThread(object state)
    {
        trackingLossPauseQueued = false;
        if (!trackingLossPauseSent)
            return;

        trackingLossPauseSent = false;
        GameManager.OnPauseGameEvent.Invoke(false);
        ShowGuidance("Tracking restored. Resuming...");
        Debug.Log("[PoseRouter] Pose tracking resumed.");
    }

    private void HandleLostTracking()
    {
        lock (poseLock)
        {
            poseReady = false;
        }

        if (trackingLossPauseSent || trackingLossPauseQueued)
            return;

        trackingLossPauseQueued = true;
        UniRx.MainThreadDispatcher.Send(HandleLostTrackingOnMainThread, null);
    }

    private void HandleLostTrackingOnMainThread(object state)
    {
        trackingLossPauseQueued = false;
        if (GameManager.Instance == null ||
            GameManager.Instance.CurGameState != GameManager.GameState.GameOn ||
            trackingLossPauseSent)
        {
            return;
        }

        trackingLossPauseSent = true;
        Debug.LogWarning("[PoseRouter] Pose tracking lost. Pausing the game.");
        GameManager.OnPauseGameEvent.Invoke(true);
        ShowGuidance("Tracking lost. Game paused.");
    }

    public List<Vector3> GetPoseLandmarks()
    {
        lock (poseLock)
        {
            return pendingLandmarks;
        }
    }

    public Dictionary<HumanTrackingPoint, Vector3> GetTrackingPoints()
    {
        lock (poseLock)
        {
            foreach (HumanTrackingPoint _trackingPoint in System.Enum.GetValues(typeof(HumanTrackingPoint)))
            {
                Vector3 _landmark = pendingLandmarks[(int)_trackingPoint];

                if (!trackingPoints.TryGetValue(_trackingPoint, out Vector3 _currentLandmark) || _currentLandmark != _landmark)
                {
                    trackingPoints[_trackingPoint] = _landmark;
                }
            }

            return trackingPoints;
        }
    }

    // Update is called once per frame
    void LateUpdate()
    {
        if (bodyController == null || !poseReady)
            return;

        bodyController.UpdateLandmarks(pendingLandmarks, pendingWorldLandmarks);
    }
}
