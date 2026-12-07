using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Ambient kid character built from primitive shapes (cylinder torso, sphere head,
    /// capsule arms/legs) that wanders and plays around its spawn area in world maps.
    /// </summary>
    public class WanderingKidNPC : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] float wanderRadius = 7f;
        [SerializeField] float moveSpeed = 2.1f;
        [SerializeField] float turnSpeed = 8f;
        [SerializeField] float minPauseSeconds = 0.6f;
        [SerializeField] float maxPauseSeconds = 2.2f;
        [SerializeField] bool buildPrimitiveVisualsIfEmpty = true;
        [SerializeField] Color shirtColor = new Color(0.25f, 0.65f, 0.95f);

        Vector3 homePos;
        Vector3 targetPos;
        float waitUntil;
        bool isWaiting;
        float stridePhase;

        Transform leftArm;
        Transform rightArm;
        Transform leftLeg;
        Transform rightLeg;
        Transform bodyRoot;

        bool isRidingSeat;
        bool isSliding;
        Transform slideRoot;
        float slideTimer;

        void Awake()
        {
            homePos = transform.position;
            if (buildPrimitiveVisualsIfEmpty && transform.childCount == 0)
            {
                BuildPrimitiveKid();
            }
            PickNextTarget();
        }

        public void ConfigureColor(Color color)
        {
            shirtColor = color;
            Transform torso = transform.Find("KidVisual/Torso");
            if (torso != null)
            {
                var rend = torso.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = PlaygroundBuilder.CreateColoredMaterial(color, rend.sharedMaterial);
                }
            }
        }

        public void ConfigureSittingRide(Transform seat, Vector3 localOffset)
        {
            isRidingSeat = true;
            isSliding = false;
            transform.SetParent(seat, false);
            transform.localPosition = localOffset;
            transform.localRotation = Quaternion.identity;

            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(-75f, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-75f, 0f, 0f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-35f, 0f, 0f);
        }

        public void ConfigureSlideRide(Transform slide)
        {
            isSliding = true;
            isRidingSeat = false;
            slideRoot = slide;
            slideTimer = Random.Range(0f, 4f);
            transform.SetParent(slideRoot, false);
        }

        void BuildPrimitiveKid()
        {
            var root = new GameObject("KidVisual");
            root.transform.SetParent(transform, false);
            bodyRoot = root.transform;

            Color skinColor = new Color(0.95f, 0.78f, 0.64f);
            Color pantsColor = new Color(0.2f, 0.28f, 0.45f);
            Color hairColor = new Color(0.18f, 0.12f, 0.08f);

            // Torso (Cylinder)
            CreatePart("Torso", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.58f, 0f), new Vector3(0.36f, 0.28f, 0.26f), shirtColor);

            // Head (Sphere)
            CreatePart("Head", PrimitiveType.Sphere, root.transform, new Vector3(0f, 1.04f, 0f), new Vector3(0.36f, 0.36f, 0.36f), skinColor);

            // Hair / Cap (Sphere)
            CreatePart("HairCap", PrimitiveType.Sphere, root.transform, new Vector3(0f, 1.12f, -0.02f), new Vector3(0.37f, 0.26f, 0.37f), hairColor);

            // Arms (Capsules)
            leftArm = CreatePart("LeftArm", PrimitiveType.Capsule, root.transform, new Vector3(-0.25f, 0.62f, 0f), new Vector3(0.11f, 0.2f, 0.11f), skinColor).transform;
            rightArm = CreatePart("RightArm", PrimitiveType.Capsule, root.transform, new Vector3(0.25f, 0.62f, 0f), new Vector3(0.11f, 0.2f, 0.11f), skinColor).transform;

            // Legs (Cylinders)
            leftLeg = CreatePart("LeftLeg", PrimitiveType.Cylinder, root.transform, new Vector3(-0.1f, 0.2f, 0f), new Vector3(0.12f, 0.2f, 0.12f), pantsColor).transform;
            rightLeg = CreatePart("RightLeg", PrimitiveType.Cylinder, root.transform, new Vector3(0.1f, 0.2f, 0f), new Vector3(0.12f, 0.2f, 0.12f), pantsColor).transform;
        }

        static GameObject CreatePart(string partName, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);

            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = PlaygroundBuilder.CreateColoredMaterial(color, rend.sharedMaterial);
            }
            return go;
        }

        static bool IsBlocked(Vector3 origin, float radius, Vector3 dir, float distance, Transform selfRoot)
        {
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, distance, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.transform.IsChildOf(selfRoot)) continue;
                // Block on any solid wall/boundary/crate OR any ObstacleHazard trigger collider
                if (!col.isTrigger || col.GetComponentInParent<ObstacleHazard>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        void PickNextTarget()
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector2 rnd = Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = homePos + new Vector3(rnd.x, 0f, rnd.y);
                if (Physics.Raycast(candidate + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                {
                    candidate.y = hit.point.y;
                }
                else
                {
                    candidate.y = homePos.y;
                }

                Vector3 from = transform.position + Vector3.up * 0.6f;
                Vector3 to = candidate + Vector3.up * 0.6f;
                Vector3 span = to - from;
                float dist = span.magnitude;
                if (dist > 0.2f && IsBlocked(from, 0.38f, span / dist, dist, transform))
                {
                    continue; // Blocked by a wall/boundary/obstacle collider — try another point
                }

                targetPos = candidate;
                isWaiting = false;
                return;
            }

            targetPos = homePos;
            isWaiting = true;
            waitUntil = Time.time + Random.Range(minPauseSeconds, maxPauseSeconds);
        }

        void Update()
        {
            if (isRidingSeat)
            {
                return;
            }

            if (isSliding && slideRoot != null)
            {
                UpdateSlideRide();
                return;
            }

            if (isWaiting)
            {
                AnimateLimbs(false);
                if (Time.time >= waitUntil)
                {
                    PickNextTarget();
                }
                return;
            }

            Vector3 toTarget = targetPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist < 0.25f)
            {
                isWaiting = true;
                waitUntil = Time.time + Random.Range(minPauseSeconds, maxPauseSeconds);
                return;
            }

            Vector3 dir = toTarget / dist;
            float step = moveSpeed * Time.deltaTime;

            // Stop and turn away before walking into boundaries, walls, or obstacle colliders
            Vector3 castOrigin = transform.position + Vector3.up * 0.6f;
            if (IsBlocked(castOrigin, 0.38f, dir, step + 0.5f, transform))
            {
                isWaiting = true;
                waitUntil = Time.time + 0.3f;
                PickNextTarget();
                return;
            }

            Vector3 nextPos = transform.position + dir * step;

            if (Physics.Raycast(nextPos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                nextPos.y = hit.point.y;
            }
            transform.position = nextPos;

            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));

            AnimateLimbs(true);
        }

        void UpdateSlideRide()
        {
            // 0..1.5s: sit at top, 1.5..3.0s: slide down chute, 3.0..4.5s: wait at bottom before climbing back
            slideTimer = Mathf.Repeat(slideTimer + Time.deltaTime, 4.5f);
            Vector3 topPos = new Vector3(0f, 1.82f, -0.35f);
            Vector3 bottomPos = new Vector3(0f, 0.16f, 1.75f);

            if (slideTimer < 1.2f)
            {
                transform.localPosition = topPos;
                transform.localRotation = Quaternion.identity;
            }
            else if (slideTimer < 2.8f)
            {
                float t = (slideTimer - 1.2f) / 1.6f;
                transform.localPosition = Vector3.Lerp(topPos, bottomPos, t * t);
                transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            }
            else
            {
                transform.localPosition = bottomPos;
                transform.localRotation = Quaternion.identity;
            }

            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(-70f, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-70f, 0f, 0f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-45f, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-45f, 0f, 0f);
        }

        void AnimateLimbs(bool moving)
        {
            if (bodyRoot == null) return;

            if (!moving)
            {
                bodyRoot.localPosition = Vector3.zero;
                if (leftArm != null) leftArm.localRotation = Quaternion.identity;
                if (rightArm != null) rightArm.localRotation = Quaternion.identity;
                if (leftLeg != null) leftLeg.localRotation = Quaternion.identity;
                if (rightLeg != null) rightLeg.localRotation = Quaternion.identity;
                return;
            }

            stridePhase += Time.deltaTime * 10f;
            float swing = Mathf.Sin(stridePhase) * 28f;
            float hop = Mathf.Abs(Mathf.Sin(stridePhase)) * 0.08f;

            bodyRoot.localPosition = new Vector3(0f, hop, 0f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
        }
    }
}
