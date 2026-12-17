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

        LineRenderer primaryArc;
        LineRenderer glowArc;
        Material coreMat;
        Material arcMat;
        Material glowMat;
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
                    coreMat = CreateUnlitMaterial(coreColor * 1.4f);
                    if (coreMat != null) rend.sharedMaterial = coreMat;
                }
            }

            arcMat = CreateUnlitMaterial(Color.white);
            glowMat = CreateUnlitMaterial(arcColor);

            primaryArc = CreateArcRenderer("ZapArc_Core", arcWidth * 0.55f, Color.white, arcMat);
            glowArc = CreateArcRenderer("ZapArc_Glow", arcWidth * 1.4f, arcColor, glowMat);

            RegenerateArc(primaryArc, jitterAmount);
            RegenerateArc(glowArc, jitterAmount * 1.25f);
        }

        void OnEnable()
        {
            nextFlickerTime = 0f;
        }

        void Update()
        {
            if (Time.time < nextFlickerTime) return;
            nextFlickerTime = Time.time + Mathf.Max(0.02f, flickerInterval);

            RegenerateArc(primaryArc, jitterAmount);
            RegenerateArc(glowArc, jitterAmount * 1.25f);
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
    }
}
