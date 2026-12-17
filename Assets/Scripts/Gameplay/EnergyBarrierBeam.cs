using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Turns a thin-scaled Cylinder (or any mesh) into an animated, crackling electric barrier beam
    /// with URP-safe glowing core + jagged LineRenderer arcs. Works with ObstacleHazard's ON/OFF toggle.
    /// </summary>
    public class EnergyBarrierBeam : MonoBehaviour
    {
        [Header("Electric Appearance")]
        [SerializeField] Color coreColor = new Color(0.55f, 0.95f, 1f, 1f);
        [SerializeField] Color arcColor = new Color(0.2f, 0.85f, 1f, 1f);
        [SerializeField] float arcWidth = 0.08f;
        [SerializeField] int arcSegments = 14;
        [SerializeField] float jitterAmount = 0.14f;
        [SerializeField] float flickerInterval = 0.045f;
        [SerializeField] bool applyElectricMaterialToCylinder = true;
        [SerializeField] bool enableGlowAndSparks = true;

        LineRenderer primaryArc;
        LineRenderer glowArc;
        LineRenderer outerGlowArc;
        Light beamLight;
        ParticleSystem sparkParticles;
        Material coreMat;
        Material arcMat;
        Material glowMat;
        Material outerGlowMat;
        float nextFlickerTime;
        Vector3[] pointsBuffer;

        void Awake()
        {
            pointsBuffer = new Vector3[Mathf.Max(4, arcSegments)];

            if (applyElectricMaterialToCylinder)
            {
                var rend = GetComponent<Renderer>();
                if (rend != null)
                {
                    coreMat = CreateUnlitMaterial(coreColor * 2.4f);
                    if (coreMat != null) rend.sharedMaterial = coreMat;
                }
            }

            arcMat = CreateUnlitMaterial(Color.white * 2.2f);
            glowMat = CreateUnlitMaterial(arcColor * 2.0f);

            primaryArc = CreateArcRenderer("ZapArc_Core", arcWidth * 0.55f, Color.white, arcMat);
            glowArc = CreateArcRenderer("ZapArc_Glow", arcWidth * 1.4f, arcColor, glowMat);

            if (enableGlowAndSparks)
            {
                Color outerColor = new Color(arcColor.r, arcColor.g, arcColor.b, 0.45f);
                outerGlowMat = CreateTransparentUnlitMaterial(outerColor * 1.8f);
                outerGlowArc = CreateArcRenderer("ZapArc_OuterGlow", arcWidth * 3.0f, outerColor, outerGlowMat);

                CreateBeamLight();
                CreateSparkParticles();
            }

            RegenerateArc(primaryArc, jitterAmount);
            RegenerateArc(glowArc, jitterAmount * 1.25f);
            if (outerGlowArc != null) RegenerateArc(outerGlowArc, jitterAmount * 0.85f);
        }

        void OnEnable()
        {
            nextFlickerTime = 0f;
            if (sparkParticles != null) sparkParticles.Play();
        }

        void Update()
        {
            if (coreMat != null)
            {
                float glowPulse = 1.9f + 0.7f * Mathf.Sin(Time.time * 18f);
                Color c = coreColor * glowPulse;
                if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", c);
                if (coreMat.HasProperty("_Color")) coreMat.SetColor("_Color", c);
            }

            if (beamLight != null)
            {
                beamLight.intensity = 1.4f + 0.9f * Mathf.Abs(Mathf.Sin(Time.time * 14f));
            }

            if (Time.time < nextFlickerTime) return;
            nextFlickerTime = Time.time + Mathf.Max(0.02f, flickerInterval);

            RegenerateArc(primaryArc, jitterAmount);
            RegenerateArc(glowArc, jitterAmount * 1.25f);
            if (outerGlowArc != null) RegenerateArc(outerGlowArc, jitterAmount * 0.85f);
        }

        void CreateBeamLight()
        {
            var go = new GameObject("ZapGlow_Light");
            go.transform.SetParent(transform, false);
            beamLight = go.AddComponent<Light>();
            beamLight.type = LightType.Point;
            beamLight.color = arcColor;
            beamLight.range = 4.5f;
            beamLight.intensity = 1.8f;
            beamLight.shadows = LightShadows.None;
        }

        static Texture2D softSparkTex;

        void CreateSparkParticles()
        {
            var go = new GameObject("ZapSparks_VFX");
            go.transform.SetParent(transform, false);
            sparkParticles = go.AddComponent<ParticleSystem>();
            sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = sparkParticles.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, arcColor);
            main.gravityModifier = 0f;
            main.maxParticles = 45;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = sparkParticles.emission;
            emission.rateOverTime = 34f;

            // Span the full cylinder length (-1..+1 local Y) and keep a clean ~0.35m radius around it
            float scaleX = Mathf.Max(0.02f, Mathf.Abs(transform.localScale.x));
            float scaleZ = Mathf.Max(0.02f, Mathf.Abs(transform.localScale.z));
            var shape = sparkParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.35f / scaleX, 1.95f, 0.35f / scaleZ);

            var col = sparkParticles.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(arcColor, 0.45f), new GradientColorKey(arcColor, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.06f;
                renderer.lengthScale = 3.2f;
                renderer.sharedMaterial = CreateParticleMaterial(arcColor * 2.4f);
            }
        }

        LineRenderer CreateArcRenderer(string childName, float width, Color color, Material mat)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = pointsBuffer.Length;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = color;
            lr.endColor = color;
            if (mat != null) lr.sharedMaterial = mat;
            return lr;
        }

        void RegenerateArc(LineRenderer lr, float jitter)
        {
            if (lr == null || pointsBuffer == null) return;

            int count = pointsBuffer.Length;
            // Unity's default Cylinder spans local Y from -1 to +1.
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float y = Mathf.Lerp(-1f, 1f, t);

                // Keep endpoints anchored inside the pillars (t == 0 and t == 1).
                float edgeFade = Mathf.Sin(t * Mathf.PI);
                float offsetX = Random.Range(-jitter, jitter) * edgeFade;
                float offsetZ = Random.Range(-jitter, jitter) * edgeFade;

                // Compensate for thin X/Z scale on the cylinder so jitter stays visible in world space.
                float scaleX = Mathf.Max(0.05f, Mathf.Abs(transform.localScale.x));
                float scaleZ = Mathf.Max(0.05f, Mathf.Abs(transform.localScale.z));
                pointsBuffer[i] = new Vector3(offsetX / scaleX, y, offsetZ / scaleZ);
            }

            lr.SetPositions(pointsBuffer);
        }

        static Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        static Material CreateTransparentUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        static Material CreateParticleMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            var tex = GetSoftCircleTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        static Texture2D GetSoftCircleTexture()
        {
            if (softSparkTex != null) return softSparkTex;
            const int size = 32;
            softSparkTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            softSparkTex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a;
                    softSparkTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            softSparkTex.Apply();
            return softSparkTex;
        }
    }
}
