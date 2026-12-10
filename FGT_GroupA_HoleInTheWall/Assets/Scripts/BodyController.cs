using Mediapipe.Tasks.Vision.PoseLandmarker;
using Mediapipe.Unity.Sample.PoseLandmarkDetection;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Full-body MediaPipe controller.
///
/// IMPORTANT HIERARCHY:
///
/// Pose Landmark Detection
/// ├── Main Camera
/// ├── ...
/// ├── Manager       <-- THIS SCRIPT IS HERE
/// ├── X Bot         <-- MODEL / AVATAR
/// └── Plane
///
/// The Manager receives MediaPipe data.
/// X Bot is the object that gets moved and rotated.
/// </summary>
public class BodyController : MonoBehaviour
{
    // ============================================================
    // REFERENCES
    // ============================================================

    [Header("References")]

    private Player player => GetComponent<Player>();
    //private int bodyID = 0;

    // ============================================================
    // BONE TRACKING
    // ============================================================

    [Header("Bone Tracking")]

    [Tooltip("Speed of bone rotation in degrees/second.")]
    public float boneRotationSpeed = .1f;
    public float boneRotationDeadZone = 1f;

    [Range(-1.0f, 1.0f)]
    public float headOffset = 0f;


    // ============================================================
    // ENABLE / DISABLE BODY PARTS
    // ============================================================

    [Header("Enable Sections")]

    public bool enableArms = true;
    public bool enableLegs = true;
    public bool enableSpine = true;
    public bool enableHead = true;


    // ============================================================
    // ROOT MOVEMENT
    // ============================================================

    [Header("Whole Body Movement")]

    [Tooltip("Move the entire X Bot when you move.")]
    public bool enableRootMovement = true;

    [Tooltip("Allow root movement up and down.")]
    [SerializeField] private bool allowRootVerticalMovement;

    [Tooltip("Allow root movement forward and backward.")]
    [SerializeField] private bool allowRootDepthMovement;

    [Tooltip("Left/right movement multiplier.")]
    public float movementScale = 3f;

    [Tooltip("Forward/back movement multiplier.")]
    public float depthMovementScale = 3f;

    [Tooltip("Vertical movement multiplier.")]
    public float verticalMovementScale = 0.5f;

    [Tooltip("Speed that whole-body movement takes in m/s.")]
    public float rootMovementTime = .25f;

    [Tooltip("Ignore tiny movements caused by tracking noise.")]
    public float movementDeadzone = 0.01f;

    [Tooltip("Smoothing time for tracked body landmarks, in seconds.")]
    [SerializeField] private float trackingSmoothingTime = 0.08f;

    [Header("Play Area Bounds")]
    [SerializeField] private float leftPlayAreaX = -5f;
    [SerializeField] private float rightPlayAreaX = 5f;


    // ============================================================
    // ROOT ROTATION
    // ============================================================

    [Header("Whole Body Rotation")]

    [Tooltip("Rotate X Bot when you turn your body.")]
    public bool enableRootRotation = true;

    [Tooltip("rootRotation speed in degrees/second.")]
    public float rootRotationSpeed= 180f;

    [Tooltip("Rotation multiplier.")]
    public float rotationMultiplier = 1f;

    [Tooltip("Ignore very small body rotations.")]
    public float rootRotationDeadzone = 2f;


    // ============================================================
    // CALIBRATION
    // ============================================================

    [Header("Calibration")]

    [Tooltip("Automatically calibrate when the first pose is detected.")]
    public bool calibrateAutomatically = true;

    [Tooltip("Seconds to wait before automatic calibration.")]
    public float calibrationDelay = 1f;

    private float cameraAreaScale = 1f;
    private float calibratedPlayAreaWidth;
    private bool hasCalibratedPlayArea;


    // ============================================================
    // DEBUG
    // ============================================================

    [Header("Debug")]

    public bool drawGizmos = false;

    public float gizmoScale = 5f;


    // ============================================================
    // INTERNAL BONE DATA
    // ============================================================

    private readonly Dictionary<HumanBodyBones, Transform> boneMap =
        new Dictionary<HumanBodyBones, Transform>();

    private readonly Dictionary<HumanBodyBones, Quaternion> bindRotations =
        new Dictionary<HumanBodyBones, Quaternion>();

    private readonly Dictionary<HumanBodyBones, Vector3> bindDirections =
        new Dictionary<HumanBodyBones, Vector3>();


    private Dictionary<HumanBodyBones, Vector3> previousDirections =
        new Dictionary<HumanBodyBones, Vector3>();


    // ============================================================
    // MEDIAPIPE DATA
    // ============================================================

    private List<Vector3> currentLandmarks = new List<Vector3>();
    private List<Vector3> targetLandmarks = new List<Vector3>();
    private List<Vector3> landmarkSmoothingVelocities = new List<Vector3>();
    private List<Vector3> currentWorldLandmarks = new List<Vector3>();
    private List<Vector3> targetWorldLandmarks = new List<Vector3>();
    private List<Vector3> worldLandmarkSmoothingVelocities = new List<Vector3>();
    public List<Vector3> CurrentLandmarks => currentLandmarks;


    // ============================================================
    // CALIBRATION DATA
    // ============================================================

    private Vector3 initialHipPosition;

    private Vector3 initialBodyForward;

    private Vector3 initialRootPosition;

    private Quaternion initialRootRotation;

    private bool calibrated = false;

    private void Awake()
    {
        Player.OnPlayerDeath += (() =>
        {
            enableRootMovement = false;
            enableRootRotation = false;
        });
    }
    // ============================================================
    // START
    // ============================================================
    public IEnumerator HandleStartCalibrationCoroutine()
    {
        yield return StartCoroutine(StartGame());
    }
    private IEnumerator StartGame()
    {
        print("Calibrationg");
        // -----------------------------
        // Check Animator
        // -----------------------------

        if (player.Animator == null)
        {
            Debug.LogError(
                "[BodyController] Animator is not assigned!"
            );

            yield return null;
        }


        // -----------------------------
        // Check Model Root
        // -----------------------------

        if (player.modelRoot == null)
        {
            Debug.LogError(
                "[BodyController] Model Root is not assigned!"
            );

            yield return null;
        }


        // -----------------------------
        // Cache bones
        // -----------------------------

        CacheBones();


        // -----------------------------
        // Capture T-pose
        // -----------------------------

        CaptureBindPose();


        // -----------------------------
        // Save X Bot starting transform
        // -----------------------------

        initialRootPosition = player.modelRoot.position;

        initialRootRotation = player.modelRoot.rotation;


        // -----------------------------
        // Automatic calibration
        // -----------------------------

        if (calibrateAutomatically)
        {
            StartCoroutine(CalibrateAfterDelay());
        }


        Debug.Log(
            "[BodyController] Initialized successfully."
        );
    }


    // ============================================================
    // AUTOMATIC CALIBRATION
    // ============================================================

    private IEnumerator CalibrateAfterDelay()
    {
        yield return new WaitForSeconds(calibrationDelay);


        while (currentLandmarks == null ||
               currentLandmarks.Count < 33)
        {
            yield return null;
        }


        yield return StartCoroutine(Calibrate());
    }


    // ============================================================
    // CALIBRATE
    // ============================================================

    private IEnumerator Calibrate()
    {
        CompleteCalibration(null);
        yield return null;
    }

    public bool CalibratePlayArea(float leftX, float rightX)
    {
        float playAreaWidth = Mathf.Abs(rightX - leftX);
        float playAreaWorldWidth = Mathf.Abs(rightPlayAreaX - leftPlayAreaX);
        if (playAreaWidth <= movementDeadzone || playAreaWorldWidth <= 0f)
        {
            Debug.LogError(
                "[BodyController] Cannot calibrate play area. " +
                "The measured tracking or world-space range is too small."
            );
            return false;
        }

        if (!CompleteCalibration((leftX + rightX) * 0.5f))
        {
            return false;
        }

        calibratedPlayAreaWidth = playAreaWidth;
        cameraAreaScale = playAreaWorldWidth / playAreaWidth;
        initialRootPosition.x = (leftPlayAreaX + rightPlayAreaX) * 0.5f;
        hasCalibratedPlayArea = true;

        Debug.Log(
            $"[BodyController] Play area calibrated. Tracking width: {playAreaWidth:F3}, " +
            $"world width: {playAreaWorldWidth:F3}, movement scale: {cameraAreaScale:F3}."
        );
        return true;
    }

    private bool CompleteCalibration(float? horizontalCenter)
    {
        if (currentLandmarks == null || currentLandmarks.Count < 33)
        {
            Debug.LogWarning(
                "[BodyController] Cannot calibrate. " +
                "No pose detected."
            );
            return false;
        }

        initialHipPosition = Mid(HumanTrackingPoint.LeftHip, HumanTrackingPoint.RightHip);
        if (horizontalCenter.HasValue)
        {
            initialHipPosition.x = horizontalCenter.Value;
        }

        initialBodyForward = CalculateBodyForwardWorld();
        initialRootPosition = player.modelRoot.position;
        initialRootRotation = player.modelRoot.rotation;
        calibrated = true;

        Debug.Log("[BodyController] Calibration complete.");
        return true;
    }

    // ============================================================
    // CACHE HUMANOID BONES
    // ============================================================

    private void CacheBones()
    {
        HumanBodyBones[] bones =
        {
            HumanBodyBones.Hips,

            HumanBodyBones.Spine,

            HumanBodyBones.Chest,

            HumanBodyBones.Neck,

            HumanBodyBones.Head,

            HumanBodyBones.LeftUpperArm,

            HumanBodyBones.LeftLowerArm,

            HumanBodyBones.LeftHand,

            HumanBodyBones.RightUpperArm,

            HumanBodyBones.RightLowerArm,

            HumanBodyBones.RightHand,

            HumanBodyBones.LeftUpperLeg,

            HumanBodyBones.LeftLowerLeg,

            HumanBodyBones.LeftFoot,

            HumanBodyBones.RightUpperLeg,

            HumanBodyBones.RightLowerLeg,

            HumanBodyBones.RightFoot
        };


        foreach (HumanBodyBones bone in bones)
        {
            Transform t =
                player.Animator.GetBoneTransform(bone);


            if (t != null)
            {
                boneMap[bone] = t;
            }
            else
            {
                Debug.LogWarning(
                    "[BodyController] Bone not found: " +
                    bone
                );
            }
        }
    }


    // ============================================================
    // CAPTURE T-POSE
    // ============================================================

    private void CaptureBindPose()
    {
        (
            HumanBodyBones A,
            HumanBodyBones B
        )[] pairs =
        {
            (
                HumanBodyBones.Hips,
                HumanBodyBones.Spine
            ),

            (
                HumanBodyBones.Spine,
                HumanBodyBones.Chest
            ),

            (
                HumanBodyBones.Chest,
                HumanBodyBones.Neck
            ),

            (
                HumanBodyBones.Neck,
                HumanBodyBones.Head
            ),

            (
                HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm
            ),

            (
                HumanBodyBones.LeftLowerArm,
                HumanBodyBones.LeftHand
            ),

            (
                HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm
            ),

            (
                HumanBodyBones.RightLowerArm,
                HumanBodyBones.RightHand
            ),

            (
                HumanBodyBones.LeftUpperLeg,
                HumanBodyBones.LeftLowerLeg
            ),

            (
                HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.LeftFoot
            ),

            (
                HumanBodyBones.RightUpperLeg,
                HumanBodyBones.RightLowerLeg
            ),

            (
                HumanBodyBones.RightLowerLeg,
                HumanBodyBones.RightFoot
            )
        };


        foreach (var pair in pairs)
        {
            if (!boneMap.TryGetValue(
                    pair.A,
                    out Transform tA))
            {
                continue;
            }


            if (!boneMap.TryGetValue(
                    pair.B,
                    out Transform tB))
            {
                continue;
            }


            Vector3 direction =
                (tB.position - tA.position).normalized;


            if (direction == Vector3.zero)
            {
                continue;
            }


            Transform boneParent = tA.parent;

            bindDirections[pair.A] = boneParent.InverseTransformDirection(direction);

            bindRotations[pair.A] = tA.localRotation;
        }
    }


    // ============================================================
    // ENABLE
    // ============================================================

  

    // ============================================================
    // UPDATE
    // ============================================================

    public void UpdateLandmarks(
        List<Vector3> _newLandmarks,
        List<Vector3> _newWorldLandmarks)
    {
        if (_newLandmarks == null || _newLandmarks.Count < 33 ||
            _newWorldLandmarks == null || _newWorldLandmarks.Count < 33)
        {
            return;
        }

        targetLandmarks = _newLandmarks;
        targetWorldLandmarks = _newWorldLandmarks;

        if (currentLandmarks.Count != _newLandmarks.Count)
        {
            currentLandmarks = new List<Vector3>(_newLandmarks);
            landmarkSmoothingVelocities = new List<Vector3>(new Vector3[_newLandmarks.Count]);
        }
        else if (!calibrated)
        {
            currentLandmarks = new List<Vector3>(_newLandmarks);
        }

        if (currentWorldLandmarks.Count != _newWorldLandmarks.Count)
        {
            currentWorldLandmarks = new List<Vector3>(_newWorldLandmarks);
            worldLandmarkSmoothingVelocities = new List<Vector3>(new Vector3[_newWorldLandmarks.Count]);
        }
        else if (!calibrated)
        {
            currentWorldLandmarks = new List<Vector3>(_newWorldLandmarks);
        }
    }

    private void LateUpdate()
    {
        if (!calibrated)
            return;

        SmoothLandmarks();
        SmoothWorldLandmarks();

        if (enableRootMovement)
        {
            ApplyRootMovement();
        }


        // -----------------------------
        // Rotate X Bot
        // -----------------------------

        if (enableRootRotation)
        {
            ApplyRootRotation();
        }


        // -----------------------------
        // Move individual bones
        // -----------------------------

        ApplyPose();
    }


    // ============================================================
    // ROOT MOVEMENT
    // ============================================================

    private Vector3 rootMovementVelocity;

    private void ApplyRootMovement()
    {
        Vector3 currentHip =
            Mid(HumanTrackingPoint.LeftHip, HumanTrackingPoint.RightHip);


        /*
         * Difference between the position
         * where we calibrated and where
         * the user is now.
         */

        Vector3 movement = currentHip - initialHipPosition;


        // -----------------------------
        // Deadzone
        // -----------------------------

        if (
            Mathf.Abs(movement.x) <
            movementDeadzone
        )
        {
            movement.x = 0f;
        }


        if (
            Mathf.Abs(movement.z) <
            movementDeadzone
        )
        {
            movement.z = 0f;
        }


        /*
         * MediaPipe X:
         *
         * horizontal camera movement
         *
         * MediaPipe Z:
         *
         * distance from camera
         */


        if (hasCalibratedPlayArea)
        {
            movement.x = Mathf.Clamp(
                movement.x,
                -calibratedPlayAreaWidth * 0.5f,
                calibratedPlayAreaWidth * 0.5f
            );
        }

        Vector3 worldMovement = ConvertTrackingMovementToWorld(movement);


        // Apply individual scales

        worldMovement.x *= hasCalibratedPlayArea ? cameraAreaScale : movementScale;
        worldMovement.z = allowRootDepthMovement ? worldMovement.z * depthMovementScale : 0f;
        worldMovement.y = allowRootVerticalMovement ? worldMovement.y * verticalMovementScale : 0f;

        Vector3 targetPosition = initialRootPosition + worldMovement;

        player.modelRoot.position = Vector3.SmoothDamp(
            player.modelRoot.position,
            targetPosition,
            ref rootMovementVelocity,
            Mathf.Max(0.001f, rootMovementTime)
        );
    }

    private void SmoothLandmarks()
    {
        SmoothLandmarkList(
            targetLandmarks,
            currentLandmarks,
            landmarkSmoothingVelocities
        );
    }

    private void SmoothWorldLandmarks()
    {
        SmoothLandmarkList(
            targetWorldLandmarks,
            currentWorldLandmarks,
            worldLandmarkSmoothingVelocities
        );
    }

    private void SmoothLandmarkList(
        List<Vector3> targets,
        List<Vector3> current,
        List<Vector3> smoothingVelocities)
    {
        if (targets == null || targets.Count != current.Count ||
            smoothingVelocities.Count != current.Count)
        {
            return;
        }

        float smoothingTime = Mathf.Max(0.001f, trackingSmoothingTime);
        for (int i = 0; i < current.Count; i++)
        {
            Vector3 smoothingVelocity = smoothingVelocities[i];
            current[i] = Vector3.SmoothDamp(
                current[i],
                targets[i],
                ref smoothingVelocity,
                smoothingTime
            );
            smoothingVelocities[i] = smoothingVelocity;
        }
    }


    // ============================================================
    // CAMERA RELATIVE MOVEMENT
    // ============================================================

    private Vector3 ConvertTrackingMovementToWorld(Vector3 movement)
    {
        /*
         * Camera right.
         *
         * Positive X means movement toward
         * the right side of the camera.
         */

        Vector3 cameraRight = Vector3.right;


        /*
         * Camera forward.
         *
         * Our mapped MediaPipe Z is positive
         * when the user moves toward the camera.
         *
         * Therefore we use NEGATIVE camera.forward.
         */

        Vector3 towardCamera = -Vector3.forward;


        /*
         * Keep horizontal movement horizontal.
         */

        cameraRight.y = 0f;

        towardCamera.y = 0f;


        cameraRight.Normalize();

        towardCamera.Normalize();


        Vector3 worldMovement =
            cameraRight * movement.x;


        worldMovement +=
            towardCamera * movement.z;


        /*
         * Vertical movement remains world vertical.
         */

        worldMovement.y =
            movement.y;


        return worldMovement;
    }


    // ============================================================
    // ROOT ROTATION
    // ============================================================
    private void ApplyRootRotation()
    {
        Vector3 currentForward = CalculateBodyForwardWorld();


        if (currentForward.sqrMagnitude < 0.0001f)
        {
            return;
        }


        currentForward.y = 0f;

        currentForward.Normalize();


        Vector3 startingForward = initialBodyForward;


        startingForward.y = 0f;

        startingForward.Normalize();
        /*
         * Calculate how many degrees
         * the user turned.
         */

        float angle = Vector3.SignedAngle(startingForward, currentForward, Vector3.up);


        /*
         * Ignore tiny tracking noise.
         */

        if (Mathf.Abs(angle) < rootRotationDeadzone)
        {
            angle = 0f;
        }


        angle *= rotationMultiplier;

        //Quaternion.RotateTowards(initialRootRotation, Quaternion.Euler(0f, angle, 0f), rootRotationTime);
        Quaternion targetRotation = Quaternion.AngleAxis(angle, Vector3.up) * initialRootRotation;

        player.modelRoot.rotation = Quaternion.RotateTowards(player.modelRoot.rotation,targetRotation, Time.deltaTime * rootRotationSpeed);
    }
    // ============================================================
    // CALCULATE BODY FORWARD
    // ============================================================

    private Vector3 CalculateBodyForwardWorld()
    {
        /*
         * Get shoulders.
         */

        Vector3 leftShoulder = Lm(HumanTrackingPoint.LeftShoulder);

        Vector3 rightShoulder = Lm(HumanTrackingPoint.RightShoulder);


        /*
         * Get hips.
         */

        Vector3 leftHip = Lm(HumanTrackingPoint.LeftHip);

        Vector3 rightHip = Lm(HumanTrackingPoint.RightHip);


        /*
         * Body right direction.
         */

        Vector3 shoulderRight = rightShoulder - leftShoulder;


        Vector3 hipRight = rightHip - leftHip;


        Vector3 bodyRight = (shoulderRight + hipRight) * 0.5f;


        bodyRight.Normalize();


        /*
         * Body up direction.
         */

        Vector3 hipCenter = (leftHip + rightHip) * 0.5f;


        Vector3 shoulderCenter = (leftShoulder + rightShoulder) * 0.5f;


        Vector3 bodyUp = (shoulderCenter - hipCenter).normalized;


        /*
         * Calculate forward.
         */

        Vector3 trackingForward = Vector3.Cross(bodyRight, bodyUp).normalized;


        /*
         * Convert tracking coordinates
         * to Unity world coordinates.
         */

        Vector3 worldForward = TrackingDirectionToWorld(trackingForward);


        worldForward.y = 0f;


        if ( worldForward.sqrMagnitude < 0.0001f)
        {
            return Vector3.forward;
        }


        worldForward.Normalize();


        return worldForward;
    }


    // ============================================================
    // BODY BONE POSE
    // ============================================================

    private void ApplyPose()
    {
        if (currentWorldLandmarks == null || currentWorldLandmarks.Count < 33)
            return;

        Vector3 midHip = WorldMid(HumanTrackingPoint.LeftHip, HumanTrackingPoint.RightHip);
        Vector3 midShoulder = WorldMid(HumanTrackingPoint.LeftShoulder, HumanTrackingPoint.RightShoulder);
        Vector3 midHead = WorldLm(HumanTrackingPoint.Head) + new Vector3(0f, 0f, headOffset);


        // ========================================================
        // SPINE
        // ========================================================

        if (enableSpine)
        {
            //RotateBone(HumanBodyBones.Hips, midHip, midShoulder);


            RotateBone(HumanBodyBones.Spine, midHip, midShoulder);
        }


        // ========================================================
        // ARMS
        // ========================================================

        if (enableArms)
        {
            // Left upper arm

            RotateBone(
                HumanBodyBones.LeftUpperArm,
                WorldLm(HumanTrackingPoint.LeftShoulder),
                WorldLm(HumanTrackingPoint.LeftElbow)
            );


            // Left forearm

            RotateBone(
                HumanBodyBones.LeftLowerArm,
                WorldLm(HumanTrackingPoint.LeftElbow),
                WorldLm(HumanTrackingPoint.LeftWrist)
            );


            // Right upper arm

            RotateBone(
                HumanBodyBones.RightUpperArm,
                WorldLm(HumanTrackingPoint.RightShoulder),
                WorldLm(HumanTrackingPoint.RightElbow)
            );


            // Right forearm

            RotateBone(
                HumanBodyBones.RightLowerArm,
                WorldLm(HumanTrackingPoint.RightElbow),
                WorldLm(HumanTrackingPoint.RightWrist)
            );
        }


        // ========================================================
        // LEGS
        // ========================================================

        if (enableLegs)
        {
            // Left upper leg

            RotateBone(
                HumanBodyBones.LeftUpperLeg,
                WorldLm(HumanTrackingPoint.LeftHip),
                WorldLm(HumanTrackingPoint.LeftKnee)
            );


            // Left lower leg

            RotateBone(
                HumanBodyBones.LeftLowerLeg,
                WorldLm(HumanTrackingPoint.LeftKnee),
                WorldLm(HumanTrackingPoint.LeftAnkle)
            );


            // Right upper leg

            RotateBone(
                HumanBodyBones.RightUpperLeg,
                WorldLm(HumanTrackingPoint.RightHip),
                WorldLm(HumanTrackingPoint.RightKnee)
            );


            // Right lower leg

            RotateBone(
                HumanBodyBones.RightLowerLeg,
                WorldLm(HumanTrackingPoint.RightKnee),
                WorldLm(HumanTrackingPoint.RightAnkle)
            );
        }


        // ========================================================
        // HEAD / CHEST
        // ========================================================

        if (enableHead)
        {
            RotateBone(HumanBodyBones.Chest, midShoulder, midHead);
        }
    }
    private Vector3 TrackingDirectionToWorld(Vector3 direction)
    {

        //Vector3 worldDirection =
        //    Vector3.right * direction.x +
        //    Vector3.up * direction.y +
        //    Vector3.forward * direction.z;

        return new Vector3(direction.x, direction.y, direction.z).normalized;
    }

    // ============================================================
    // ROTATE BONE
    // ============================================================


    private void RotateBone(HumanBodyBones bone, Vector3 from, Vector3 to)
    {

        if (!boneMap.TryGetValue(bone, out Transform boneTransform))
        {
            return;
        }


        if (!bindDirections.TryGetValue(bone, out Vector3 bindDirection))
        {
            return;
        }


        if (!bindRotations.TryGetValue(bone, out Quaternion bindRotation))
        {
            return;
        }


        Vector3 targetDirection = (to - from).normalized;


        if ( targetDirection.sqrMagnitude < 0.0001f)
            return;

        if(boneTransform.parent == null)
            return;

        // Convert tracking direction into world space.
        Vector3 worldDirection = TrackingDirectionToWorld(targetDirection);

        // Convert world direction into the bone parent's local space.
        Vector3 localDirection = boneTransform.parent.InverseTransformDirection(worldDirection);

        // Initialize previous direction.
        if (!previousDirections.TryGetValue(bone, out Vector3 previousDirection))
        {
            previousDirections[bone] = localDirection;
            previousDirection = localDirection;
        }

        // Calculate change from the last accepted direction.
        float deltaAngle = Vector3.Angle(previousDirection, localDirection);

        // Ignore small tracking fluctuations.
        if (deltaAngle < boneRotationDeadZone)
            return;

        // Accept the new direction.
        previousDirections[bone] = localDirection;

        // Calculate rotation relative to the original bind direction.
        Quaternion delta = Quaternion.FromToRotation(bindDirection, localDirection);

        Quaternion targetRotation = delta * bindRotation;

        // Smooth bone rotation at a constant angular speed.
        boneTransform.localRotation = Quaternion.RotateTowards(boneTransform.localRotation, targetRotation, boneRotationSpeed * Time.deltaTime);
    }


    // ============================================================
    // LANDMARK HELPERS
    // ============================================================

    private Vector3 Lm(HumanTrackingPoint trackingPoint)
    {
        return currentLandmarks[(int)trackingPoint];
    }

    private Vector3 WorldLm(HumanTrackingPoint trackingPoint)
    {
        return currentWorldLandmarks[(int)trackingPoint];
    }

    private Vector3 Mid(HumanTrackingPoint first, HumanTrackingPoint second)
    {
        return (Lm(first) + Lm(second)) * 0.5f;
    }

    private Vector3 WorldMid(HumanTrackingPoint first, HumanTrackingPoint second)
    {
        return (WorldLm(first) + WorldLm(second)) * 0.5f;
    }


    private Vector3 Mid(int first, int second)
    {
        return (currentLandmarks[first] + currentLandmarks[second]) * 0.5f;
    }


    // ============================================================
    // DEBUG GIZMOS
    // ============================================================

    private void OnDrawGizmos()
    {
        if (
            !drawGizmos ||
            currentLandmarks == null ||
            currentLandmarks.Count < 33
        )
        {
            return;
        }


        Vector3 hip =
            Mid(23, 24);


        Vector3 shoulders =
            Mid(11, 12);


        Vector3 head =
            Mid(7, 8);


        // Hip

        Gizmos.color =
            Color.white;

        Gizmos.DrawSphere(
            transform.position +
            hip * gizmoScale,
            0.05f
        );


        // Shoulders

        Gizmos.color =
            Color.yellow;

        Gizmos.DrawSphere(
            transform.position +
            shoulders * gizmoScale,
            0.05f
        );


        // Head

        Gizmos.color =
            Color.red;

        Gizmos.DrawSphere(
            transform.position +
            head * gizmoScale,
            0.05f
        );


        // Body forward

        if (calibrated)
        {
            Vector3 forward = CalculateBodyForwardWorld();

            Gizmos.color = Color.green;
            Gizmos.DrawLine(Vector3.up, Vector3.up + forward * 2f);


            Vector3 startingForward = initialBodyForward;


            startingForward.y = 0f;

            startingForward.Normalize();
            /*
             * Calculate how many degrees
             * the user turned.
             */

            float angle = Vector3.SignedAngle(startingForward, forward, Vector3.up);

            forward.y = 0;
            /*
             * Ignore tiny tracking noise.
             */

            if (Mathf.Abs(angle) < boneRotationDeadZone)
            {
                angle = 0f;
            }


            angle *= rotationMultiplier;

            //Quaternion.RotateTowards(initialRootRotation, Quaternion.Euler(0f, angle, 0f), rootRotationTime);
            Quaternion targetRotation = initialRootRotation * Quaternion.Euler(0f, angle, 0f);

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(Vector3.up, Vector3.up + (targetRotation * Vector3.forward).normalized*3f);

            Gizmos.color = Color.blue;
            Gizmos.DrawLine(Vector3.up, Vector3.up + player.modelRoot.forward);
        }
    }
}