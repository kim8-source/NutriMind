using UnityEngine;
using UnityEngine.Rendering;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Animates a 3D seesaw plank gently rocking back and forth.
    /// </summary>
    public class SeesawAnimator : MonoBehaviour
    {
        [SerializeField] float maxAngle = 14f;
        [SerializeField] float speed = 1.6f;

        void Update()
        {
            float angle = Mathf.Sin(Time.time * speed) * maxAngle;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    /// <summary>
    /// Animates a 3D swing seat gently swinging forward and back.
    /// </summary>
    public class SwingAnimator : MonoBehaviour
    {
        [SerializeField] float maxAngle = 22f;
        [SerializeField] float speed = 2.0f;
        [SerializeField] float phaseOffset = 0f;

        public void SetPhase(float offset) => phaseOffset = offset;

        void Update()
        {
            float angle = Mathf.Sin(Time.time * speed + phaseOffset) * maxAngle;
            transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }
    }

    /// <summary>
    /// Animates a playground carousel / merry-go-round rotating continuously.
    /// </summary>
    public class SpinnerAnimator : MonoBehaviour
    {
        [SerializeField] float spinSpeed = 30f;

        void Update()
        {
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
        }
    }

    /// <summary>
    /// Builds an enlarged 3D rendered playground (Seesaw, Slide, Swing Set, Carousel, and Monkey Bars)
    /// from Unity primitives.
    /// </summary>
    public static class PlaygroundBuilder
    {
        public static GameObject CreatePlayground(Vector3 center, float yRotation = 0f)
        {
            var root = new GameObject("NutriMind_Playground");
            root.transform.position = center;
            root.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);

            // Enlarged soft playground ground pad (18m x 14m)
            var pad = CreatePart("Playground_Base", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(18f, 0.06f, 14f), new Color(0.92f, 0.86f, 0.68f));
            var padCol = pad.GetComponent<Collider>();
            if (padCol != null) Object.DestroyImmediate(padCol);

            // Spread out all 5 playground rides
            var seesaw = CreateSeesaw(Vector3.zero, 15f);
            seesaw.transform.SetParent(root.transform, false);
            seesaw.transform.localPosition = new Vector3(-5.2f, 0f, -3.5f);
            seesaw.transform.localScale = Vector3.one * 1.2f;

            var slide = CreateSlide(Vector3.zero, -20f);
            slide.transform.SetParent(root.transform, false);
            slide.transform.localPosition = new Vector3(5.2f, 0f, -3.2f);
            slide.transform.localScale = Vector3.one * 1.25f;

            var swings = CreateSwingSet(Vector3.zero, 0f);
            swings.transform.SetParent(root.transform, false);
            swings.transform.localPosition = new Vector3(-4.8f, 0f, 3.6f);
            swings.transform.localScale = Vector3.one * 1.2f;

            var carousel = CreateCarousel(Vector3.zero);
            carousel.transform.SetParent(root.transform, false);
            carousel.transform.localPosition = new Vector3(0f, 0f, 0.2f);

            var monkeyBars = CreateMonkeyBars(Vector3.zero, 10f);
            monkeyBars.transform.SetParent(root.transform, false);
            monkeyBars.transform.localPosition = new Vector3(5.0f, 0f, 3.6f);

            return root;
        }

        public static GameObject CreateSeesaw(Vector3 position, float yRotation = 0f)
        {
            var root = new GameObject("Playground_Seesaw");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);

            Color woodColor = new Color(0.82f, 0.56f, 0.25f);
            Color baseColor = new Color(0.22f, 0.56f, 0.88f);
            Color seatColor = new Color(0.95f, 0.32f, 0.28f);

            var fulcrum = CreatePart("Fulcrum", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.26f, 0f), new Vector3(0.44f, 0.34f, 0.44f), baseColor);
            fulcrum.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart("FulcrumBase", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.8f, 0.1f, 0.8f), baseColor);

            var pivot = new GameObject("SeesawPivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            pivot.AddComponent<SeesawAnimator>();

            CreatePart("Plank", PrimitiveType.Cube, pivot.transform, Vector3.zero, new Vector3(3.6f, 0.12f, 0.58f), woodColor);
            CreatePart("SeatLeft", PrimitiveType.Cube, pivot.transform, new Vector3(-1.45f, 0.1f, 0f), new Vector3(0.5f, 0.08f, 0.54f), seatColor);
            CreatePart("SeatRight", PrimitiveType.Cube, pivot.transform, new Vector3(1.45f, 0.1f, 0f), new Vector3(0.5f, 0.08f, 0.54f), seatColor);
            CreatePart("HandleLeft", PrimitiveType.Cylinder, pivot.transform, new Vector3(-1.1f, 0.24f, 0f), new Vector3(0.06f, 0.18f, 0.06f), baseColor);
            CreatePart("HandleRight", PrimitiveType.Cylinder, pivot.transform, new Vector3(1.1f, 0.24f, 0f), new Vector3(0.06f, 0.18f, 0.06f), baseColor);

            return root;
        }

        public static GameObject CreateSlide(Vector3 position, float yRotation = 0f)
        {
            var root = new GameObject("Playground_Slide");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);

            Color frameColor = new Color(0.2f, 0.62f, 0.9f);
            Color chuteColor = new Color(0.98f, 0.78f, 0.18f);
            Color stepColor = new Color(0.92f, 0.35f, 0.32f);

            CreatePart("Post_FL", PrimitiveType.Cylinder, root.transform, new Vector3(-0.45f, 0.9f, -0.45f), new Vector3(0.11f, 0.9f, 0.11f), frameColor);
            CreatePart("Post_FR", PrimitiveType.Cylinder, root.transform, new Vector3(0.45f, 0.9f, -0.45f), new Vector3(0.11f, 0.9f, 0.11f), frameColor);
            CreatePart("Post_BL", PrimitiveType.Cylinder, root.transform, new Vector3(-0.45f, 0.9f, -1.25f), new Vector3(0.11f, 0.9f, 0.11f), frameColor);
            CreatePart("Post_BR", PrimitiveType.Cylinder, root.transform, new Vector3(0.45f, 0.9f, -1.25f), new Vector3(0.11f, 0.9f, 0.11f), frameColor);

            CreatePart("TopPlatform", PrimitiveType.Cube, root.transform, new Vector3(0f, 1.75f, -0.85f), new Vector3(1.0f, 0.12f, 0.9f), frameColor);

            var ladL = CreatePart("Ladder_L", PrimitiveType.Cylinder, root.transform, new Vector3(-0.4f, 0.9f, -1.55f), new Vector3(0.08f, 0.98f, 0.08f), frameColor);
            ladL.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            var ladR = CreatePart("Ladder_R", PrimitiveType.Cylinder, root.transform, new Vector3(0.4f, 0.9f, -1.55f), new Vector3(0.08f, 0.98f, 0.08f), frameColor);
            ladR.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);

            for (int i = 0; i < 4; i++)
            {
                float y = 0.36f + i * 0.38f;
                float z = -1.72f + i * 0.13f;
                CreatePart("Step_" + i, PrimitiveType.Cube, root.transform, new Vector3(0f, y, z), new Vector3(0.76f, 0.08f, 0.18f), stepColor);
            }

            var chute = CreatePart("Chute", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.9f, 0.72f), new Vector3(0.86f, 0.09f, 2.75f), chuteColor);
            chute.transform.localRotation = Quaternion.Euler(36f, 0f, 0f);

            var railL = CreatePart("Rail_L", PrimitiveType.Cube, root.transform, new Vector3(-0.43f, 1.03f, 0.72f), new Vector3(0.08f, 0.22f, 2.75f), frameColor);
            railL.transform.localRotation = Quaternion.Euler(36f, 0f, 0f);
            var railR = CreatePart("Rail_R", PrimitiveType.Cube, root.transform, new Vector3(0.43f, 1.03f, 0.72f), new Vector3(0.08f, 0.22f, 2.75f), frameColor);
            railR.transform.localRotation = Quaternion.Euler(36f, 0f, 0f);

            return root;
        }

        public static GameObject CreateSwingSet(Vector3 position, float yRotation = 0f)
        {
            var root = new GameObject("Playground_SwingSet");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);

            Color frameColor = new Color(0.24f, 0.72f, 0.48f);
            Color ropeColor = new Color(0.85f, 0.85f, 0.85f);
            Color seatColor = new Color(0.96f, 0.45f, 0.22f);

            var topBar = CreatePart("TopBar", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 2.55f, 0f), new Vector3(0.11f, 1.9f, 0.11f), frameColor);
            topBar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            float[] sideX = { -1.75f, 1.75f };
            for (int s = 0; s < sideX.Length; s++)
            {
                var legF = CreatePart("LegF_" + s, PrimitiveType.Cylinder, root.transform, new Vector3(sideX[s], 1.28f, 0.55f), new Vector3(0.1f, 1.4f, 0.1f), frameColor);
                legF.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                var legB = CreatePart("LegB_" + s, PrimitiveType.Cylinder, root.transform, new Vector3(sideX[s], 1.28f, -0.55f), new Vector3(0.1f, 1.4f, 0.1f), frameColor);
                legB.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            }

            float[] swingX = { -0.7f, 0.7f };
            for (int i = 0; i < swingX.Length; i++)
            {
                var pivot = new GameObject("SwingPivot_" + i);
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localPosition = new Vector3(swingX[i], 2.55f, 0f);
                var anim = pivot.AddComponent<SwingAnimator>();
                anim.SetPhase(i * 1.4f);

                CreatePart("RopeL", PrimitiveType.Cylinder, pivot.transform, new Vector3(-0.26f, -0.95f, 0f), new Vector3(0.03f, 0.95f, 0.03f), ropeColor);
                CreatePart("RopeR", PrimitiveType.Cylinder, pivot.transform, new Vector3(0.26f, -0.95f, 0f), new Vector3(0.03f, 0.95f, 0.03f), ropeColor);
                CreatePart("Seat", PrimitiveType.Cube, pivot.transform, new Vector3(0f, -1.9f, 0f), new Vector3(0.65f, 0.08f, 0.34f), seatColor);
            }

            return root;
        }

        public static GameObject CreateCarousel(Vector3 position)
        {
            var root = new GameObject("Playground_Carousel");
            root.transform.position = position;

            Color deckColor = new Color(0.62f, 0.36f, 0.88f);
            Color roofColor = new Color(0.95f, 0.32f, 0.45f);
            Color poleColor = new Color(0.98f, 0.82f, 0.22f);
            Color seatColor = new Color(0.22f, 0.76f, 0.92f);

            var spinRoot = new GameObject("CarouselSpinner");
            spinRoot.transform.SetParent(root.transform, false);
            spinRoot.AddComponent<SpinnerAnimator>();

            CreatePart("Deck", PrimitiveType.Cylinder, spinRoot.transform, new Vector3(0f, 0.16f, 0f), new Vector3(3.6f, 0.12f, 3.6f), deckColor);
            CreatePart("CenterColumn", PrimitiveType.Cylinder, spinRoot.transform, new Vector3(0f, 1.5f, 0f), new Vector3(0.32f, 1.35f, 0.32f), poleColor);
            CreatePart("Canopy", PrimitiveType.Cylinder, spinRoot.transform, new Vector3(0f, 2.85f, 0f), new Vector3(3.9f, 0.18f, 3.9f), roofColor);
            CreatePart("CanopyTop", PrimitiveType.Sphere, spinRoot.transform, new Vector3(0f, 3.15f, 0f), new Vector3(0.65f, 0.55f, 0.65f), poleColor);

            for (int i = 0; i < 6; i++)
            {
                float rad = i * (Mathf.PI * 2f / 6f);
                Vector3 polePos = new Vector3(Mathf.Cos(rad) * 1.35f, 1.5f, Mathf.Sin(rad) * 1.35f);
                CreatePart("Pole_" + i, PrimitiveType.Cylinder, spinRoot.transform, polePos, new Vector3(0.07f, 1.3f, 0.07f), poleColor);

                Vector3 seatPos = new Vector3(Mathf.Cos(rad) * 1.35f, 0.72f, Mathf.Sin(rad) * 1.35f);
                CreatePart("Seat_" + i, PrimitiveType.Cube, spinRoot.transform, seatPos, new Vector3(0.48f, 0.14f, 0.48f), seatColor);
            }

            return root;
        }

        public static GameObject CreateMonkeyBars(Vector3 position, float yRotation = 0f)
        {
            var root = new GameObject("Playground_MonkeyBars");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);

            Color frameColor = new Color(0.92f, 0.38f, 0.25f);
            Color rungColor = new Color(0.98f, 0.82f, 0.2f);

            // 4 corner posts
            float[] xs = { -0.65f, 0.65f };
            float[] zs = { -2.0f, 2.0f };
            for (int x = 0; x < xs.Length; x++)
            {
                for (int z = 0; z < zs.Length; z++)
                {
                    CreatePart($"Post_{x}_{z}", PrimitiveType.Cylinder, root.transform, new Vector3(xs[x], 1.25f, zs[z]), new Vector3(0.11f, 1.25f, 0.11f), frameColor);
                }
            }

            // 2 top side rails
            var railL = CreatePart("TopRail_L", PrimitiveType.Cylinder, root.transform, new Vector3(-0.65f, 2.45f, 0f), new Vector3(0.09f, 2.1f, 0.09f), frameColor);
            railL.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var railR = CreatePart("TopRail_R", PrimitiveType.Cylinder, root.transform, new Vector3(0.65f, 2.45f, 0f), new Vector3(0.09f, 2.1f, 0.09f), frameColor);
            railR.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Overhead rungs
            for (int i = 0; i < 7; i++)
            {
                float z = -1.65f + i * 0.55f;
                var rung = CreatePart("Rung_" + i, PrimitiveType.Cylinder, root.transform, new Vector3(0f, 2.45f, z), new Vector3(0.06f, 0.65f, 0.06f), rungColor);
                rung.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            return root;
        }

        static GameObject CreatePart(string partName, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = CreateColoredMaterial(color, rend.sharedMaterial);
            }
            return go;
        }

        static Material s_BaseUrpMat;

        /// <summary>
        /// Creates a mobile-safe URP material from Assets/Resources/Materials/RuntimeColorMat
        /// so procedural objects never turn pink on Android/iOS builds.
        /// </summary>
        public static Material CreateColoredMaterial(Color color, Material fallback = null)
        {
            if (s_BaseUrpMat == null)
            {
                s_BaseUrpMat = Resources.Load<Material>("Materials/RuntimeColorMat");
            }

            Material baseMat = s_BaseUrpMat;
            if (baseMat == null && GraphicsSettings.currentRenderPipeline != null)
            {
                baseMat = GraphicsSettings.currentRenderPipeline.defaultMaterial;
            }
            if (baseMat == null) baseMat = fallback;

            Material mat = baseMat != null
                ? new Material(baseMat)
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            return mat;
        }
    }
}
