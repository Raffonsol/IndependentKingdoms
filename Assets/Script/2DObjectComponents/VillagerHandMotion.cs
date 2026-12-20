using System.Collections.Generic;
using UnityEngine;

public class VillagerHandMotion : MonoBehaviour
{
    private sealed class BodyPartState
    {
        public Transform transform;
        public SpriteRenderer spriteRenderer;
        public Vector3 originalLocalPosition;
        public Quaternion originalLocalRotation;
        public bool originalFlipX;
        public bool originalFlipY;
    }

    private Transform arm;
    private Vector3 startingLocalPosition;
    private Quaternion startingLocalRotation;
    private ArmMotionPoint[] hitPositions;
    private float hitDuration;
    private float hitTimer;
    private bool isHoldingPose;
    private bool isPaused;
    private readonly List<BodyPartState> bodyParts = new List<BodyPartState>();
    private readonly Dictionary<string, int> bodyPartIndices =
        new Dictionary<string, int>(System.StringComparer.Ordinal);
    private Vector3[][] bodyFramePositions;
    private float[][] bodyFrameRotations;
    private bool[][] bodyFrameFlipX;
    private bool[][] bodyFrameFlipY;
    private bool[] bodyControlledParts;
    private float bodyHitDuration;
    private float bodyHitTimer;

    public void Configure(Transform villagerArm)
    {
        if (villagerArm == null)
        {
            Debug.LogError("Cannot configure hand motion without an arm transform.", this);
            return;
        }

        arm = villagerArm;
        startingLocalPosition = arm.localPosition;
        startingLocalRotation = arm.localRotation;
        isPaused = false;
    }

    public void PlayHit(ArmMotionPoint[] positions, float duration)
    {
        if (arm == null || positions == null || positions.Length == 0 || duration <= 0f)
        {
            return;
        }

        StopBodyHit();
        isHoldingPose = false;
        hitPositions = positions;
        hitDuration = duration;
        hitTimer = duration;
    }

    public void ConfigureBodyParts(Transform bodyRoot)
    {
        if (bodyRoot == null)
        {
            Debug.LogError("Cannot configure body-part motion without a villager root.", this);
            return;
        }

        bodyParts.Clear();
        bodyPartIndices.Clear();
        SpriteRenderer[] renderers = bodyRoot.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer.transform == bodyRoot
                || renderer.gameObject.name == "CarriedResourceIcon"
                || renderer.GetComponentInParent<GroundShadow>() != null)
            {
                continue;
            }

            if (bodyPartIndices.ContainsKey(renderer.gameObject.name))
            {
                Debug.LogError(
                    "Villager body-part object names must be unique for work animation.",
                    renderer);
                bodyParts.Clear();
                bodyPartIndices.Clear();
                return;
            }

            bodyPartIndices.Add(renderer.gameObject.name, bodyParts.Count);
            bodyParts.Add(new BodyPartState
            {
                transform = renderer.transform,
                spriteRenderer = renderer,
                originalLocalPosition = renderer.transform.localPosition,
                originalLocalRotation = renderer.transform.localRotation,
                originalFlipX = renderer.flipX,
                originalFlipY = renderer.flipY
            });
        }

        if (bodyParts.Count == 0)
        {
            Debug.LogError("Villager prefab has no body parts to animate.", bodyRoot);
        }
    }

    public void PlayBodyHit(JobAnimationFrameRecord[] frames, float duration)
    {
        if (bodyParts.Count == 0 || frames == null || frames.Length == 0 || duration <= 0f)
        {
            Debug.LogError("Villager work animation has no configured body parts or frames.", this);
            return;
        }

        StopBodyHit();
        hitTimer = 0f;
        isHoldingPose = false;
        bodyFramePositions = new Vector3[frames.Length][];
        bodyFrameRotations = new float[frames.Length][];
        bodyFrameFlipX = new bool[frames.Length][];
        bodyFrameFlipY = new bool[frames.Length][];
        bodyControlledParts = new bool[bodyParts.Count];
        Vector3[] currentPositions = new Vector3[bodyParts.Count];
        float[] currentRotations = new float[bodyParts.Count];
        bool[] currentFlipX = new bool[bodyParts.Count];
        bool[] currentFlipY = new bool[bodyParts.Count];
        for (int index = 0; index < bodyParts.Count; index++)
        {
            currentFlipX[index] = bodyParts[index].originalFlipX;
            currentFlipY[index] = bodyParts[index].originalFlipY;
        }

        for (int frameIndex = 0; frameIndex < frames.Length; frameIndex++)
        {
            JobAnimationFrameRecord frame = frames[frameIndex];
            if (frame == null || frame.bodyParts == null)
            {
                Debug.LogError("Villager work animation contains an invalid frame.", this);
                StopBodyHit();
                return;
            }

            foreach (JobAnimationPartRecord part in frame.bodyParts)
            {
                if (part != null && part.name == "all"
                    && !ApplyBodyAnimationPart(
                        part,
                        currentPositions,
                        currentRotations,
                        currentFlipX,
                        currentFlipY,
                        bodyControlledParts))
                {
                    StopBodyHit();
                    return;
                }
            }

            foreach (JobAnimationPartRecord part in frame.bodyParts)
            {
                if (part == null)
                {
                    Debug.LogError("Villager work animation contains a missing body-part entry.", this);
                    StopBodyHit();
                    return;
                }

                if (part.name != "all"
                    && !ApplyBodyAnimationPart(
                        part,
                        currentPositions,
                        currentRotations,
                        currentFlipX,
                        currentFlipY,
                        bodyControlledParts))
                {
                    StopBodyHit();
                    return;
                }
            }

            bodyFramePositions[frameIndex] = (Vector3[])currentPositions.Clone();
            bodyFrameRotations[frameIndex] = (float[])currentRotations.Clone();
            bodyFrameFlipX[frameIndex] = (bool[])currentFlipX.Clone();
            bodyFrameFlipY[frameIndex] = (bool[])currentFlipY.Clone();
        }

        bodyHitDuration = duration;
        bodyHitTimer = duration;
    }

    public void CancelBodyHit()
    {
        StopBodyHit();
    }

    public void SetHoldingPose(ArmMotionPoint position)
    {
        if (arm == null || position == null)
        {
            return;
        }

        StopBodyHit();
        isHoldingPose = true;
        hitTimer = 0f;
        ApplyArmPosition(position);
    }

    public void ClearHoldingPose()
    {
        if (arm == null || !isHoldingPose)
        {
            return;
        }

        isHoldingPose = false;
        arm.localPosition = startingLocalPosition;
        arm.localRotation = startingLocalRotation;
    }

    public void CancelArmHit()
    {
        hitTimer = 0f;
        isHoldingPose = false;
        if (arm != null)
        {
            arm.localPosition = startingLocalPosition;
            arm.localRotation = startingLocalRotation;
        }
    }

    public void SetPaused(bool paused)
    {
        isPaused = paused;
    }

    private void Update()
    {
        if (isPaused)
        {
            return;
        }

        if (arm != null && !isHoldingPose && hitTimer > 0f)
        {
            UpdateArmHit();
        }

        if (bodyHitTimer > 0f)
        {
            UpdateBodyHit();
        }
    }

    private void UpdateArmHit()
    {
        hitTimer = Mathf.Max(0f, hitTimer - Time.deltaTime);
        float progress = 1f - hitTimer / hitDuration;
        int segmentCount = hitPositions.Length + 1;
        float segmentProgress = progress * segmentCount;
        int segmentIndex = Mathf.Min(Mathf.FloorToInt(segmentProgress), segmentCount - 1);
        float interpolation = Mathf.Clamp01(segmentProgress - segmentIndex);

        ArmMotionPoint previousPoint = segmentIndex == 0 ? null : hitPositions[segmentIndex - 1];
        ArmMotionPoint nextPoint = segmentIndex < hitPositions.Length
            ? hitPositions[segmentIndex]
            : null;
        float startX = previousPoint != null ? previousPoint.x : 0f;
        float startY = previousPoint != null ? previousPoint.y : 0f;
        float startRotation = previousPoint != null ? previousPoint.z : 0f;
        float endX = nextPoint != null ? nextPoint.x : 0f;
        float endY = nextPoint != null ? nextPoint.y : 0f;
        float endRotation = nextPoint != null ? nextPoint.z : 0f;

        arm.localPosition = startingLocalPosition + new Vector3(
            Mathf.Lerp(startX, endX, interpolation),
            Mathf.Lerp(startY, endY, interpolation),
            0f);
        float rotationOffset = Mathf.LerpAngle(
            startRotation,
            endRotation,
            interpolation);
        arm.localRotation = startingLocalRotation * Quaternion.Euler(0f, 0f, rotationOffset);
        if (hitTimer <= 0f)
        {
            arm.localPosition = startingLocalPosition;
            arm.localRotation = startingLocalRotation;
        }
    }

    private void UpdateBodyHit()
    {
        bodyHitTimer = Mathf.Max(0f, bodyHitTimer - Time.deltaTime);
        float progress = 1f - bodyHitTimer / bodyHitDuration;
        int segmentCount = bodyFramePositions.Length + 1;
        float segmentProgress = progress * segmentCount;
        int segmentIndex = Mathf.Min(Mathf.FloorToInt(segmentProgress), segmentCount - 1);
        float interpolation = Mathf.Clamp01(segmentProgress - segmentIndex);
        int previousFrameIndex = segmentIndex - 1;
        int nextFrameIndex = segmentIndex < bodyFramePositions.Length ? segmentIndex : -1;

        for (int index = 0; index < bodyParts.Count; index++)
        {
            if (!bodyControlledParts[index])
            {
                continue;
            }

            Vector3 startPosition = previousFrameIndex >= 0
                ? bodyFramePositions[previousFrameIndex][index]
                : Vector3.zero;
            Vector3 endPosition = nextFrameIndex >= 0
                ? bodyFramePositions[nextFrameIndex][index]
                : Vector3.zero;
            float startRotation = previousFrameIndex >= 0
                ? bodyFrameRotations[previousFrameIndex][index]
                : 0f;
            float endRotation = nextFrameIndex >= 0
                ? bodyFrameRotations[nextFrameIndex][index]
                : 0f;
            bool flipX = nextFrameIndex >= 0
                ? bodyFrameFlipX[nextFrameIndex][index]
                : previousFrameIndex >= 0
                    ? bodyFrameFlipX[previousFrameIndex][index]
                    : bodyParts[index].originalFlipX;
            bool flipY = nextFrameIndex >= 0
                ? bodyFrameFlipY[nextFrameIndex][index]
                : previousFrameIndex >= 0
                    ? bodyFrameFlipY[previousFrameIndex][index]
                    : bodyParts[index].originalFlipY;

            BodyPartState part = bodyParts[index];
            part.transform.localPosition = part.originalLocalPosition
                + Vector3.Lerp(startPosition, endPosition, interpolation);
            part.transform.localRotation = part.originalLocalRotation
                * Quaternion.Euler(
                    0f,
                    0f,
                    Mathf.LerpAngle(startRotation, endRotation, interpolation));
            part.spriteRenderer.flipX = flipX;
            part.spriteRenderer.flipY = flipY;
        }

        if (bodyHitTimer <= 0f)
        {
            StopBodyHit();
        }
    }

    private bool ApplyBodyAnimationPart(
        JobAnimationPartRecord part,
        Vector3[] positions,
        float[] rotations,
        bool[] flipX,
        bool[] flipY,
        bool[] controlledParts)
    {
        if (part == null)
        {
            Debug.LogError("Villager work animation contains a missing body-part entry.", this);
            return false;
        }

        if (string.IsNullOrWhiteSpace(part.name))
        {
            Debug.LogError("Villager work animation contains an unnamed body-part entry.", this);
            return false;
        }

        if (part.name == "all")
        {
            for (int index = 0; index < bodyParts.Count; index++)
            {
                controlledParts[index] = true;
                ApplyBodyAnimationValues(part, index, positions, rotations, flipX, flipY);
            }

            return true;
        }

        if (!bodyPartIndices.TryGetValue(part.name, out int partIndex))
        {
            Debug.LogError("Villager work animation references missing body part '" + part.name + "'.", this);
            return false;
        }

        controlledParts[partIndex] = true;
        ApplyBodyAnimationValues(part, partIndex, positions, rotations, flipX, flipY);
        return true;
    }

    private static void ApplyBodyAnimationValues(
        JobAnimationPartRecord part,
        int index,
        Vector3[] positions,
        float[] rotations,
        bool[] flipX,
        bool[] flipY)
    {
        if (part.position != null)
        {
            positions[index] = new Vector3(
                part.position.x,
                part.position.y,
                0f);
        }

        rotations[index] = part.position != null ? part.position.z : 0f;

        if (part.flipOnAxis == "x")
        {
            flipX[index] = !flipX[index];
        }
        else if (part.flipOnAxis == "y")
        {
            flipY[index] = !flipY[index];
        }
    }

    private void StopBodyHit()
    {
        bodyHitTimer = 0f;
        RestoreBodyParts();
        bodyFramePositions = null;
        bodyFrameRotations = null;
        bodyFrameFlipX = null;
        bodyFrameFlipY = null;
        bodyControlledParts = null;
    }

    private void RestoreBodyParts()
    {
        if (bodyControlledParts == null)
        {
            return;
        }

        for (int index = 0; index < bodyParts.Count; index++)
        {
            if (!bodyControlledParts[index])
            {
                continue;
            }

            BodyPartState part = bodyParts[index];
            if (part.transform == null || part.spriteRenderer == null)
            {
                continue;
            }

            part.transform.localPosition = part.originalLocalPosition;
            part.transform.localRotation = part.originalLocalRotation;
            part.spriteRenderer.flipX = part.originalFlipX;
            part.spriteRenderer.flipY = part.originalFlipY;
        }
    }

    private void ApplyArmPosition(ArmMotionPoint position)
    {
        arm.localPosition = startingLocalPosition + new Vector3(position.x, position.y, 0f);
        arm.localRotation = startingLocalRotation * Quaternion.Euler(0f, 0f, position.z);
    }
}
