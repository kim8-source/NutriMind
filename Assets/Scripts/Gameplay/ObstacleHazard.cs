using System.Collections.Generic;
using NutriMind.Core;
using NutriMind.Interface;
using TMPro;
using UnityEngine;

namespace NutriMind.Gameplay
{
    public enum ObstacleType
    {
        FallingBlock,
        FlyingAcross,
        StaticCrate,
        ChemicalPuddle,
        EnergyBarrier,
        BouncingBall,
        RollingRock
    }

    /// <summary>
    /// Unified 3D obstacle hazard supporting LiteraQuest, SciVenture, and PE & Health obstacles.
    /// Deducts points when the player collides with an active hazard and drives per-obstacle VFX/motion.
    /// </summary>
    public class ObstacleHazard : MonoBehaviour
    {
        [Header("Obstacle Type")]
        [SerializeField] ObstacleType obstacleType = ObstacleType.FallingBlock;
        [SerializeField] int penaltyPoints = 3;
        [SerializeField] float hitCooldown = 2.0f;

        [Header("Motion Settings")]
        [SerializeField] float moveSpeed = 3.5f;
        [SerializeField] float moveDistance = 4.0f;
        [SerializeField] Vector3 moveAxis = Vector3.right;
        [SerializeField] float bounceHeight = 1.6f;
        [SerializeField] float fallHeight = 5.0f;
        [SerializeField] float fallPauseSeconds = 1.2f;

        [Header("Energy Barrier Toggle")]
        [SerializeField] float activeDuration = 2.2f;
        [SerializeField] float inactiveDuration = 2.0f;
        [SerializeField] GameObject[] barrierVisuals;

        struct MaterialState
        {
            public Material mat;
            public Color baseColor;
            public Color emissionColor;
            public bool hasBaseColor;
            public bool hasColor;
            public bool hasEmission;
        }

        Vector3 startPos;
        float lastHitTime = -10f;
        float cycleTimer;
        bool barrierActive = true;

        // Falling block state
        enum FallPhase { WaitingTop, Falling, RestingOnGround, FadingOut, FadingIn }
        FallPhase fallPhase = FallPhase.Falling;
        float fallProgress;
        float fallPhaseTimer;
        float currentAlpha = 1f;

        // Rolling rock state
        float rollProgress;

        // Bouncing ball state
        float prevBounceSin;

        Collider[] allColliders;
        Renderer[] cachedRenderers;
        TMP_Text[] cachedTmpTexts;
        readonly List<MaterialState> materialStates = new List<MaterialState>();

        ParticleSystem puddleBubbles;
        Light puddleLight;
        Color puddleGlowTint = new Color(0.25f, 1f, 0.45f, 1f);

        TrailRenderer ballWindTrail;
        ParticleSystem ballBounceWind;
        ParticleSystem rockResidueVfx;
        Material rockResidueMat;
        ParticleSystem fallSmokeVfx;
        Transform playerTransform;

        static Texture2D softCircleTex;
        static Texture2D bubbleTex;

        void Awake()
        {
            startPos = transform.position;
            allColliders = GetComponentsInChildren<Collider>(true);

            // Ensure there is at least one trigger collider to detect the player
            bool hasTrigger = false;
            for (int i = 0; i < allColliders.Length; i++)
            {
                if (allColliders[i].isTrigger) { hasTrigger = true; break; }
            }
            if (!hasTrigger && obstacleType != ObstacleType.StaticCrate)
            {
                var trigger = gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 0.85f;
                allColliders = GetComponentsInChildren<Collider>(true);
            }

            CacheMaterials();
            SetupObstacleEffects();
        }

        void OnEnable()
        {
            if (puddleBubbles != null) puddleBubbles.Play();
            if (rockResidueVfx != null) rockResidueVfx.Play();
            if (ballWindTrail != null) ballWindTrail.Clear();
        }

        void OnDisable()
        {
            if (obstacleType == ObstacleType.RollingRock)
            {
                ThirdPersonCamera.SetContinuousShake(this, 0f);
            }
        }

        void OnDestroy()
        {
            if (obstacleType == ObstacleType.RollingRock)
            {
                ThirdPersonCamera.SetContinuousShake(this, 0f);
            }
        }

        void CacheMaterials()
        {
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            cachedTmpTexts = GetComponentsInChildren<TMP_Text>(true);
            materialStates.Clear();
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                var r = cachedRenderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.GetComponent<TMP_Text>() != null) continue;

                var mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    var state = new MaterialState
                    {
                        mat = mat,
                        hasBaseColor = mat.HasProperty("_BaseColor"),
                        hasColor = mat.HasProperty("_Color"),
                        hasEmission = mat.HasProperty("_EmissionColor")
                    };
                    state.baseColor = state.hasBaseColor ? mat.GetColor("_BaseColor")
                        : (state.hasColor ? mat.GetColor("_Color") : Color.white);
                    state.emissionColor = state.hasEmission ? mat.GetColor("_EmissionColor") : Color.black;
                    materialStates.Add(state);
                }
            }
        }

        void SetupObstacleEffects()
        {
            switch (obstacleType)
            {
                case ObstacleType.ChemicalPuddle:
                    SetupChemicalPuddleEffects();
                    break;
                case ObstacleType.BouncingBall:
                    SetupBouncingBallEffects();
                    break;
                case ObstacleType.RollingRock:
                    SetupRollingRockEffects();
                    break;
                case ObstacleType.FallingBlock:
                    SetupFallingBlockEffects();
                    break;
            }
        }

        void SetupChemicalPuddleEffects()
        {
            if (materialStates.Count > 0)
            {
                Color c = materialStates[0].baseColor;
                if (c.r + c.g + c.b > 0.15f)
                {
                    puddleGlowTint = new Color(
                        Mathf.Clamp01(c.r * 1.35f),
                        Mathf.Clamp01(c.g * 1.35f),
                        Mathf.Clamp01(c.b * 1.35f),
                        1f);
                }
            }

            // Ensure the trigger covers the full puddle footprint including edges
            EnsureFullPuddleEdgeTrigger();

            var lightGo = new GameObject("PuddleGlow_Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            puddleLight = lightGo.AddComponent<Light>();
            puddleLight.type = LightType.Point;
            puddleLight.color = puddleGlowTint;
            puddleLight.range = 3.4f;
            puddleLight.intensity = 1.2f;
            puddleLight.shadows = LightShadows.None;

            var go = new GameObject("ChemicalBubbles_VFX");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            puddleBubbles = go.AddComponent<ParticleSystem>();
            puddleBubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = puddleBubbles.main;
            main.loop = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                Color.Lerp(puddleGlowTint, Color.white, 0.45f),
                puddleGlowTint);
            main.gravityModifier = -0.12f;
            // Limit to 2-3 bubbles visible at a time, staggered
            main.maxParticles = 3;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = puddleBubbles.emission;
            emission.rateOverTime = 1.6f;

            var shape = puddleBubbles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.65f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sol = puddleBubbles.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.75f, 1.05f),
                new Keyframe(1f, 0f)));

            var col = puddleBubbles.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(puddleGlowTint, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                rend.sharedMaterial = CreateParticleMaterial(puddleGlowTint * 1.4f, GetBubbleTexture(), false);
            }
        }

        void EnsureFullPuddleEdgeTrigger()
        {
            if (cachedRenderers == null || cachedRenderers.Length == 0) return;

            Bounds worldBounds = default;
            bool hasBounds = false;
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                var r = cachedRenderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!hasBounds) { worldBounds = r.bounds; hasBounds = true; }
                else worldBounds.Encapsulate(r.bounds);
            }
            if (!hasBounds) return;

            // Remove tiny fallback sphere triggers so a full-footprint BoxCollider handles all edges
            for (int i = 0; i < allColliders.Length; i++)
            {
                if (allColliders[i] is SphereCollider sc && sc.isTrigger && sc.gameObject == gameObject)
                {
                    sc.enabled = false;
                }
            }

            var box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            Vector3 lossy = transform.lossyScale;
            float sx = Mathf.Max(0.01f, Mathf.Abs(lossy.x));
            float sy = Mathf.Max(0.01f, Mathf.Abs(lossy.y));
            float sz = Mathf.Max(0.01f, Mathf.Abs(lossy.z));
            box.center = transform.InverseTransformPoint(worldBounds.center) + new Vector3(0f, 0.35f / sy, 0f);
            box.size = new Vector3(
                Mathf.Max(1.0f, worldBounds.size.x) / sx,
                Mathf.Max(1.1f, worldBounds.size.y + 0.9f) / sy,
                Mathf.Max(1.0f, worldBounds.size.z) / sz);
            allColliders = GetComponentsInChildren<Collider>(true);
        }

        void SetupBouncingBallEffects()
        {
            var trailGo = new GameObject("BallWind_Trail");
            trailGo.transform.SetParent(transform, false);
            ballWindTrail = trailGo.AddComponent<TrailRenderer>();
            ballWindTrail.time = 0.35f;
            ballWindTrail.minVertexDistance = 0.08f;
            ballWindTrail.startWidth = 0.48f;
            ballWindTrail.endWidth = 0.02f;
            ballWindTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ballWindTrail.receiveShadows = false;
            ballWindTrail.sharedMaterial = CreateTransparentTrailMaterial(new Color(0.85f, 0.96f, 1f, 0.55f));

            var trailGrad = new Gradient();
            trailGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.96f, 1f), 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) });
            ballWindTrail.colorGradient = trailGrad;

            var puffGo = new GameObject("BounceWind_VFX");
            puffGo.transform.SetParent(transform, false);
            ballBounceWind = puffGo.AddComponent<ParticleSystem>();
            ballBounceWind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ballBounceWind.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startColor = new Color(0.9f, 0.97f, 1f, 0.65f);
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ballBounceWind.emission;
            emission.enabled = false;

            var shape = ballBounceWind.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sol = ballBounceWind.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(1f, 1.65f)));

            var col = ballBounceWind.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.82f, 0.96f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = puffGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                rend.sharedMaterial = CreateParticleMaterial(new Color(0.92f, 0.98f, 1f, 0.55f), GetSoftCircleTexture(), false);
            }
        }

        void SetupRollingRockEffects()
        {
            // Stagger starting phase slightly by world position so multiple rocks don't roll in lockstep
            rollProgress = Mathf.Repeat((startPos.x + startPos.z) * 0.13f, 1f);

            var go = new GameObject("RockResidue_VFX");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            rockResidueVfx = go.AddComponent<ParticleSystem>();
            rockResidueVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = rockResidueVfx.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.36f, 0.30f, 0.9f),
                new Color(0.62f, 0.56f, 0.48f, 0.85f));
            main.gravityModifier = 0.85f;
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = rockResidueVfx.emission;
            emission.rateOverTime = 16f;

            var shape = rockResidueVfx.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            var col = rockResidueVfx.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.55f, 0.48f, 0.4f), 0f), new GradientColorKey(new Color(0.45f, 0.4f, 0.35f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                rockResidueMat = CreateParticleMaterial(new Color(0.58f, 0.5f, 0.42f, 1f), GetSoftCircleTexture(), false);
                rend.sharedMaterial = rockResidueMat;
            }
        }

        void SetupFallingBlockEffects()
        {
            var go = new GameObject("FallSmoke_VFX");
            go.transform.SetParent(transform, false);
            fallSmokeVfx = go.AddComponent<ParticleSystem>();
            fallSmokeVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = fallSmokeVfx.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.85f, 0.85f, 0.85f, 0.7f),
                new Color(0.65f, 0.65f, 0.68f, 0.55f));
            main.gravityModifier = -0.05f;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = fallSmokeVfx.emission;
            emission.enabled = false;

            var shape = fallSmokeVfx.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.55f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sol = fallSmokeVfx.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.4f, 1.15f),
                new Keyframe(1f, 1.4f)));

            var col = fallSmokeVfx.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.72f), 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                rend.sharedMaterial = CreateParticleMaterial(new Color(0.84f, 0.84f, 0.86f, 0.75f), GetSoftCircleTexture(), false);
            }
        }

        void Update()
        {
            switch (obstacleType)
            {
                case ObstacleType.FallingBlock:
                    UpdateFallingBlock();
                    break;
                case ObstacleType.FlyingAcross:
                    UpdateFlyingAcross();
                    break;
                case ObstacleType.EnergyBarrier:
                    UpdateEnergyBarrier();
                    break;
                case ObstacleType.BouncingBall:
                    UpdateBouncingBall();
                    break;
                case ObstacleType.RollingRock:
                    UpdateRollingRock();
                    break;
                case ObstacleType.ChemicalPuddle:
                    UpdateChemicalPuddle();
                    break;
            }
        }

        void UpdateChemicalPuddle()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.8f);
            float emissionIntensity = Mathf.Lerp(0.4f, 2.2f, pulse);
            SetGlowIntensity(puddleGlowTint, emissionIntensity);

            if (puddleLight != null)
            {
                puddleLight.intensity = Mathf.Lerp(0.65f, 1.75f, pulse);
            }
        }

        void UpdateFallingBlock()
        {
            switch (fallPhase)
            {
                case FallPhase.Falling:
                    fallProgress += Time.deltaTime * (moveSpeed / Mathf.Max(0.5f, fallHeight));
                    if (fallProgress >= 1f)
                    {
                        fallProgress = 1f;
                        fallPhase = FallPhase.RestingOnGround;
                        fallPhaseTimer = Mathf.Max(0.25f, fallPauseSeconds * 0.45f);
                        OnFallingBlockImpact();
                    }
                    break;

                case FallPhase.RestingOnGround:
                    fallPhaseTimer -= Time.deltaTime;
                    if (fallPhaseTimer <= 0f)
                    {
                        fallPhase = FallPhase.FadingOut;
                        fallPhaseTimer = 0.35f;
                    }
                    break;

                case FallPhase.FadingOut:
                    fallPhaseTimer -= Time.deltaTime;
                    SetFadeAlpha(Mathf.Clamp01(fallPhaseTimer / 0.35f));
                    if (fallPhaseTimer <= 0f)
                    {
                        fallProgress = 0f;
                        fallPhase = FallPhase.FadingIn;
                        fallPhaseTimer = 0.25f;
                    }
                    break;

                case FallPhase.FadingIn:
                    fallPhaseTimer -= Time.deltaTime;
                    SetFadeAlpha(1f - Mathf.Clamp01(fallPhaseTimer / 0.25f));
                    if (fallPhaseTimer <= 0f)
                    {
                        SetFadeAlpha(1f);
                        fallPhase = FallPhase.WaitingTop;
                        fallPhaseTimer = 0.35f;
                    }
                    break;

                case FallPhase.WaitingTop:
                    fallPhaseTimer -= Time.deltaTime;
                    if (fallPhaseTimer <= 0f)
                    {
                        fallPhase = FallPhase.Falling;
                    }
                    break;
            }

            float y = Mathf.Lerp(startPos.y + fallHeight, startPos.y, fallProgress * fallProgress);
            transform.position = new Vector3(startPos.x, y, startPos.z);
        }

        void OnFallingBlockImpact()
        {
            TriggerProximityShake(0.32f, 0.18f, 24f);
            if (fallSmokeVfx != null)
            {
                fallSmokeVfx.transform.position = new Vector3(startPos.x, startPos.y + 0.1f, startPos.z);
                fallSmokeVfx.Emit(18);
            }
        }

        void UpdateFlyingAcross()
        {
            Vector3 axis = moveAxis.sqrMagnitude > 0.001f ? moveAxis.normalized : Vector3.right;
            float offset = Mathf.Sin(Time.time * moveSpeed) * moveDistance;
            float bob = Mathf.Sin(Time.time * moveSpeed * 2f) * 0.25f;
            transform.position = startPos + axis * offset + Vector3.up * bob;
            transform.Rotate(Vector3.up, 120f * Time.deltaTime, Space.Self);
        }

        void UpdateEnergyBarrier()
        {
            cycleTimer += Time.deltaTime;
            float limit = barrierActive ? activeDuration : inactiveDuration;
            if (cycleTimer >= limit)
            {
                cycleTimer = 0f;
                barrierActive = !barrierActive;

                if (barrierVisuals != null)
                {
                    for (int i = 0; i < barrierVisuals.Length; i++)
                    {
                        if (barrierVisuals[i] != null) barrierVisuals[i].SetActive(barrierActive);
                    }
                }
                for (int i = 0; i < allColliders.Length; i++)
                {
                    if (allColliders[i] != null && allColliders[i].isTrigger)
                        allColliders[i].enabled = barrierActive;
                }
            }
        }

        void UpdateBouncingBall()
        {
            Vector3 axis = moveAxis.sqrMagnitude > 0.001f ? moveAxis.normalized : Vector3.right;
            float offset = Mathf.Sin(Time.time * (moveSpeed * 0.6f)) * moveDistance;
            float rawSin = Mathf.Sin(Time.time * moveSpeed * 1.4f);
            float bounce = Mathf.Abs(rawSin) * bounceHeight;
            transform.position = startPos + axis * offset + Vector3.up * bounce;
            transform.Rotate(Vector3.forward, 180f * Time.deltaTime, Space.Self);

            // Detect bounce bottom crossing (sign flip of sin) to emit wind burst
            if ((prevBounceSin < 0f && rawSin >= 0f) || (prevBounceSin > 0f && rawSin <= 0f))
            {
                if (ballBounceWind != null)
                {
                    ballBounceWind.transform.position = new Vector3(transform.position.x, startPos.y + 0.08f, transform.position.z);
                    ballBounceWind.Emit(10);
                }
            }
            prevBounceSin = rawSin;
        }

        void UpdateRollingRock()
        {
            Vector3 axis = moveAxis.sqrMagnitude > 0.001f ? moveAxis.normalized : Vector3.right;
            float span = Mathf.Max(1f, moveDistance * 2f);
            float step = (Time.deltaTime * Mathf.Max(0.5f, moveSpeed)) / span;
            rollProgress += step;
            if (rollProgress >= 1f) rollProgress -= 1f;

            float offset = Mathf.Lerp(-moveDistance, moveDistance, rollProgress);
            transform.position = startPos + axis * offset;

            float worldDelta = step * span;
            Vector3 rollAxis = Vector3.Cross(Vector3.up, axis);
            transform.Rotate(rollAxis, worldDelta * 95f, Space.World);

            // Fade in at start (0..0.15) and fade out as it rolls past the path (0.78..1.0)
            float alpha = 1f;
            if (rollProgress < 0.15f)
                alpha = rollProgress / 0.15f;
            else if (rollProgress > 0.78f)
                alpha = (1f - rollProgress) / 0.22f;

            SetFadeAlpha(Mathf.Clamp01(alpha));

            if (rockResidueVfx != null)
            {
                var emission = rockResidueVfx.emission;
                emission.enabled = alpha > 0.25f;
            }
            if (rockResidueMat != null)
            {
                Color rc = new Color(0.58f, 0.5f, 0.42f, alpha);
                if (rockResidueMat.HasProperty("_BaseColor")) rockResidueMat.SetColor("_BaseColor", rc);
                if (rockResidueMat.HasProperty("_Color")) rockResidueMat.SetColor("_Color", rc);
            }

            // Smooth continuous rumble while rolling nearby; fades out slowly when cleared/disabled
            float shakeWeight = alpha > 0.25f ? GetProximityFactor(20f) * 0.08f : 0f;
            ThirdPersonCamera.SetContinuousShake(this, shakeWeight);
        }

        void SetGlowIntensity(Color tint, float intensity)
        {
            for (int i = 0; i < materialStates.Count; i++)
            {
                var state = materialStates[i];
                if (state.mat == null) continue;

                if (state.hasEmission)
                {
                    state.mat.EnableKeyword("_EMISSION");
                    state.mat.SetColor("_EmissionColor", tint * intensity);
                }
                else
                {
                    Color lit = state.baseColor * Mathf.Lerp(0.9f, 1.55f, Mathf.Clamp01(intensity / 2.2f));
                    lit.a = state.baseColor.a;
                    if (state.hasBaseColor) state.mat.SetColor("_BaseColor", lit);
                    if (state.hasColor) state.mat.SetColor("_Color", lit);
                }
            }
        }

        void SetFadeAlpha(float alpha)
        {
            currentAlpha = Mathf.Clamp01(alpha);
            bool visible = currentAlpha > 0.02f;

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                var r = cachedRenderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.GetComponent<TMP_Text>() != null) continue;
                r.enabled = visible;
            }

            if (cachedTmpTexts != null)
            {
                for (int i = 0; i < cachedTmpTexts.Length; i++)
                {
                    var tmp = cachedTmpTexts[i];
                    if (tmp == null) continue;
                    tmp.enabled = visible;
                    tmp.alpha = currentAlpha;
                }
            }

            bool transparent = currentAlpha < 0.99f;
            for (int i = 0; i < materialStates.Count; i++)
            {
                var state = materialStates[i];
                if (state.mat == null) continue;

                if (transparent)
                {
                    if (state.mat.HasProperty("_Surface")) state.mat.SetFloat("_Surface", 1f);
                    state.mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    state.mat.EnableKeyword("_ALPHABLEND_ON");
                    state.mat.DisableKeyword("_ALPHATEST_ON");
                    state.mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    state.mat.SetOverrideTag("RenderType", "Transparent");
                    state.mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    state.mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    state.mat.SetInt("_ZWrite", 0);
                    state.mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                else
                {
                    if (state.mat.HasProperty("_Surface")) state.mat.SetFloat("_Surface", 0f);
                    state.mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    state.mat.DisableKeyword("_ALPHABLEND_ON");
                    state.mat.SetOverrideTag("RenderType", "Opaque");
                    state.mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    state.mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    state.mat.SetInt("_ZWrite", 1);
                    state.mat.renderQueue = -1;
                }

                Color c = state.baseColor;
                c.a = state.baseColor.a * currentAlpha;
                if (state.hasBaseColor) state.mat.SetColor("_BaseColor", c);
                if (state.hasColor) state.mat.SetColor("_Color", c);
            }
        }

        float GetProximityFactor(float maxDistance)
        {
            if (playerTransform == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
            }
            if (playerTransform == null) return 0f;

            float dist = Vector3.Distance(playerTransform.position, transform.position);
            if (dist > maxDistance) return 0f;
            return 1f - Mathf.Clamp01(dist / maxDistance);
        }

        void TriggerProximityShake(float duration, float maxMagnitude, float maxDistance)
        {
            float falloff = GetProximityFactor(maxDistance);
            if (falloff <= 0f) return;
            ThirdPersonCamera.TriggerShake(duration, maxMagnitude * falloff);
        }

        static Material CreateParticleMaterial(Color color, Texture2D tex, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        static Texture2D GetSoftCircleTexture()
        {
            if (softCircleTex != null) return softCircleTex;
            const int size = 64;
            softCircleTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            softCircleTex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a * (3f - 2f * a);
                    softCircleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            softCircleTex.Apply();
            return softCircleTex;
        }

        static Texture2D GetBubbleTexture()
        {
            if (bubbleTex != null) return bubbleTex;
            const int size = 64;
            bubbleTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            bubbleTex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= 1f)
                    {
                        bubbleTex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    // Thin glowing rim + soft translucent interior + top-left specular dot
                    float rim = Mathf.Clamp01((dist - 0.55f) / 0.35f) * Mathf.Clamp01((1f - dist) / 0.15f);
                    float specDist = Mathf.Sqrt((dx + 0.35f) * (dx + 0.35f) + (dy - 0.35f) * (dy - 0.35f));
                    float spec = Mathf.Clamp01(1f - specDist / 0.25f);
                    float a = Mathf.Clamp01(0.18f + rim * 0.8f + spec * 0.9f);
                    bubbleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            bubbleTex.Apply();
            return bubbleTex;
        }

        static Material CreateTransparentTrailMaterial(Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        void OnTriggerEnter(Collider other) => TryApplyPenalty(other);
        void OnTriggerStay(Collider other) => TryApplyPenalty(other);

        void TryApplyPenalty(Collider other)
        {
            if (obstacleType == ObstacleType.EnergyBarrier && !barrierActive) return;
            if (obstacleType == ObstacleType.StaticCrate) return;
            if (currentAlpha < 0.25f) return;
            if (Time.time - lastHitTime < hitCooldown) return;
            if (other.GetComponentInParent<PlayerController>() == null) return;

            lastHitTime = Time.time;

            if (penaltyPoints > 0 && GameSession.Instance != null)
            {
                int delta = GameSession.Instance.AddMindChallengePoints(-penaltyPoints);
                var hud = FindAnyObjectByType<HUDController>();
                if (hud != null)
                {
                    if (GameSession.Instance.CurrentMission != null)
                    {
                        hud.Refresh(GameSession.Instance.CurrentMission);
                    }
                    hud.Toast(delta < 0 ? $"Hit Obstacle! {delta} Points!" : "Watch out for obstacles!");
                }
            }
        }
    }
}
