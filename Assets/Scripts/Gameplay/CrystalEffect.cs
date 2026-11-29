using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Attached to a crystal mesh (e.g. URP_Ruby Crystal H).
    /// Makes it spin continuously, bob up and down, and pulse its emission glow.
    /// All parameters are exposed in the Inspector so you can tune without recompiling.
    /// </summary>
    public class CrystalEffect : MonoBehaviour
    {
        [Header("Spin")]
        [Tooltip("Degrees per second the crystal rotates around its Y axis.")]
        [SerializeField] float spinSpeed = 60f;

        [Header("Float / Bob")]
        [Tooltip("Peak height of the sine-wave bob, in world units.")]
        [SerializeField] float bobAmplitude = 0.12f;
        [Tooltip("How many full bobs per second.")]
        [SerializeField] float bobFrequency = 0.9f;

        [Header("Glow Pulse")]
        [Tooltip("Base emission colour. Alpha is ignored.")]
        [SerializeField] Color baseEmission = new Color(0.9f, 0.1f, 0.3f); // ruby red
        [Tooltip("How much brighter the peak glow is compared to the base (multiplier on top of base).")]
        [SerializeField] float glowPeakMultiplier = 3f;
        [Tooltip("How many full glow pulses per second.")]
        [SerializeField] float glowFrequency = 1.1f;

        // cached so we do not call GetComponent every frame
        Renderer[] m_Renderers;
        static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");

        Vector3 m_OriginLocalY;

        void Awake()
        {
            m_Renderers = GetComponentsInChildren<Renderer>(true);
            m_OriginLocalY = transform.localPosition;

            // Ensure emission is flagged on every material so the shader uses it
            for (int r = 0; r < m_Renderers.Length; r++)
            {
                for (int m = 0; m < m_Renderers[r].materials.Length; m++)
                {
                    m_Renderers[r].materials[m].EnableKeyword("_EMISSION");
                }
            }
        }

        void Update()
        {
            float t = Time.time;

            // ── Spin ─────────────────────────────────────────────────────────
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);

            // ── Float / Bob ───────────────────────────────────────────────────
            float bobOffset = Mathf.Sin(t * bobFrequency * Mathf.PI * 2f) * bobAmplitude;
            Vector3 lp = m_OriginLocalY;
            lp.y += bobOffset;
            transform.localPosition = lp;

            // ── Glow Pulse ────────────────────────────────────────────────────
            float pulse = (Mathf.Sin(t * glowFrequency * Mathf.PI * 2f) + 1f) * 0.5f; // 0..1
            float intensity = Mathf.Lerp(1f, glowPeakMultiplier, pulse);
            Color emissionColor = baseEmission * intensity;

            for (int r = 0; r < m_Renderers.Length; r++)
            {
                // Use sharedMaterial only if we don't need per-instance variation;
                // since each crystal is a unique GameObject this is safe.
                Material[] mats = m_Renderers[r].materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    mats[m].SetColor(EmissionColorID, emissionColor);
                }
            }
        }

        void OnDestroy()
        {
            // Restore emission to avoid affecting shared materials if any
            for (int r = 0; r < m_Renderers.Length; r++)
            {
                if (m_Renderers[r] == null) continue;
                Material[] mats = m_Renderers[r].materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null)
                        mats[m].SetColor(EmissionColorID, Color.black);
                }
            }
        }
    }
}
