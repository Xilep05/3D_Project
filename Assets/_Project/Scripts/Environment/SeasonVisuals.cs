using System.Collections.Generic;
using UnityEngine;

namespace GardenWise
{
    // the garden changes with the season: sun height and colour, sky, fog, leaf and grass colours,
    // falling petals / leaves / snow, a snow cover in winter, no flowers in the cold.
    // Works on runtime copies of the materials, so the assets of the project are never modified
    public class SeasonVisuals : MonoBehaviour
    {
        [System.Serializable]
        public class Look
        {
            public Color sunColor = Color.white;
            public float sunIntensity = 1.15f;
            public float sunHeight = 42f;
            public Color skyTint = new Color(0.55f, 0.66f, 0.86f);
            public Color fogColor = new Color(0.76f, 0.84f, 0.9f);
            public Color ambientSky = new Color(0.62f, 0.74f, 0.9f);
            public Color foliageTint = Color.white;
            public Color groundTint = Color.white;
            public Color particleColor = Color.white;
            public float particleRate;
            public float particleFallSpeed = 0.6f;
            public float snowCover;
            public bool flowers = true;
        }

        [SerializeField] private Transform environmentRoot;
        [Tooltip("Soft round dot, alpha blended (Art/Environment/Mat_FX_Particle)")]
        [SerializeField] private Material particleMaterial;
        [SerializeField] private float transitionSeconds = 2.5f;

        [Header("One look per season")]
        [SerializeField] private Look spring = new Look
        {
            sunColor = new Color(1f, 0.95f, 0.85f), sunIntensity = 1.15f, sunHeight = 45f,
            skyTint = new Color(0.52f, 0.68f, 0.9f), fogColor = new Color(0.78f, 0.86f, 0.92f), ambientSky = new Color(0.62f, 0.75f, 0.92f),
            foliageTint = new Color(1.05f, 1.1f, 0.95f), groundTint = new Color(1f, 1.05f, 0.95f),
            particleColor = new Color(1f, 0.82f, 0.9f, 0.9f), particleRate = 6f, particleFallSpeed = 0.35f, flowers = true
        };
        [SerializeField] private Look summer = new Look
        {
            sunColor = new Color(1f, 0.92f, 0.74f), sunIntensity = 1.35f, sunHeight = 62f,
            skyTint = new Color(0.48f, 0.64f, 0.92f), fogColor = new Color(0.85f, 0.86f, 0.82f), ambientSky = new Color(0.66f, 0.76f, 0.92f),
            foliageTint = new Color(1.05f, 1f, 0.72f), groundTint = new Color(1.08f, 1f, 0.72f),
            particleColor = new Color(1f, 0.95f, 0.6f, 0.6f), particleRate = 3f, particleFallSpeed = 0.15f, flowers = true
        };
        [SerializeField] private Look autumn = new Look
        {
            sunColor = new Color(1f, 0.76f, 0.52f), sunIntensity = 0.95f, sunHeight = 26f,
            skyTint = new Color(0.62f, 0.62f, 0.7f), fogColor = new Color(0.8f, 0.74f, 0.66f), ambientSky = new Color(0.66f, 0.64f, 0.7f),
            foliageTint = new Color(1.45f, 0.72f, 0.3f), groundTint = new Color(1.05f, 0.85f, 0.55f),
            particleColor = new Color(0.95f, 0.5f, 0.15f, 1f), particleRate = 10f, particleFallSpeed = 0.8f, flowers = true
        };
        [SerializeField] private Look winter = new Look
        {
            sunColor = new Color(0.85f, 0.9f, 1f), sunIntensity = 0.8f, sunHeight = 18f,
            skyTint = new Color(0.7f, 0.74f, 0.82f), fogColor = new Color(0.86f, 0.89f, 0.94f), ambientSky = new Color(0.75f, 0.8f, 0.9f),
            foliageTint = new Color(0.75f, 0.85f, 0.85f), groundTint = new Color(0.85f, 0.9f, 0.95f),
            particleColor = new Color(1f, 1f, 1f, 0.95f), particleRate = 45f, particleFallSpeed = 1f, snowCover = 0.85f, flowers = false
        };

        private readonly List<Material> foliage = new List<Material>();
        private readonly List<Color> foliageBase = new List<Color>();
        private readonly List<Material> ground = new List<Material>();
        private readonly List<Color> groundBase = new List<Color>();
        private readonly List<Material> evergreen = new List<Material>();
        private readonly List<Color> evergreenBase = new List<Color>();
        private readonly List<GameObject> flowerObjects = new List<GameObject>();

        private Light sun;
        private float sunYaw;
        private Material sky;
        private ParticleSystem fall;
        private Material snowMaterial;
        private Renderer snowCover;

        private Look current;
        private Look from;
        private Look to;
        private float blend = 1f;

        private void Awake()
        {
            sun = RenderSettings.sun;
            if (sun != null) sunYaw = sun.transform.eulerAngles.y;

            // a copy of the sky, the project's skybox asset stays as it is
            if (RenderSettings.skybox != null)
            {
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
            }

            CollectMaterials();
            CreateFallingParticles();
            CreateSnowCover();

            current = Copy(spring);
            Apply(current);
        }

        private void OnEnable()
        {
            GameEvents.SeasonChanged += HandleSeasonChanged;
        }

        private void OnDisable()
        {
            GameEvents.SeasonChanged -= HandleSeasonChanged;
        }

        private void Update()
        {
            if (blend >= 1f) return;

            blend = Mathf.Min(1f, blend + Time.deltaTime / Mathf.Max(0.01f, transitionSeconds));
            current = Lerp(from, to, Mathf.SmoothStep(0f, 1f, blend));
            Apply(current);
            if (blend >= 1f) SetFlowers(to.flowers);
        }

        public void ShowSeason(Season season, bool instant)
        {
            from = Copy(current);
            to = GetLook(season);
            blend = 0f;
            if (instant) blend = 0.999f;
            if (to.flowers) SetFlowers(true);
        }

        private void HandleSeasonChanged(Season season)
        {
            // first day of a level: change at once, the intro panel is in front anyway
            GameManager game = GameManager.Instance;
            bool instant = game == null || game.State == GameState.LevelIntro;
            ShowSeason(season, instant);
        }

        private Look GetLook(Season season)
        {
            switch (season)
            {
                case Season.Summer: return summer;
                case Season.Autumn: return autumn;
                case Season.Winter: return winter;
                default: return spring;
            }
        }

        // ---------- materials ----------

        // one copy per material found under the environment: leaves, grass tufts and hills follow the foliage tint,
        // the lawn follows the ground tint. Rocks, wood and gravel keep their colour
        private void CollectMaterials()
        {
            if (environmentRoot == null)
            {
                GameObject found = GameObject.Find("Environment");
                if (found != null) environmentRoot = found.transform;
            }
            if (environmentRoot == null) return;

            Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
            foreach (Renderer renderer in environmentRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;

                if (IsFlower(renderer)) flowerObjects.Add(renderer.gameObject);

                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material material = shared[i];
                    if (material == null) continue;

                    int kind = Classify(material);
                    if (kind == 0) continue;

                    Material copy;
                    if (!copies.TryGetValue(material, out copy))
                    {
                        copy = new Material(material);
                        copies.Add(material, copy);
                        if (kind == 1) { foliage.Add(copy); foliageBase.Add(GetColour(copy)); }
                        else if (kind == 2) { ground.Add(copy); groundBase.Add(GetColour(copy)); }
                        else { evergreen.Add(copy); evergreenBase.Add(GetColour(copy)); }
                    }
                    shared[i] = copy;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        // flower beds (the "Flowers" group of the decor) and flowering bushes are hidden in winter
        private bool IsFlower(Renderer renderer)
        {
            for (Transform t = renderer.transform; t != null && t != environmentRoot; t = t.parent)
            {
                if (t.name.ToLower().Contains("flower")) return true;
            }
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null && material.name.ToLower().Contains("flower")) return true;
            }
            return false;
        }

        // 0 = keep, 1 = leaves (orange in autumn), 2 = lawn, grass and hills (yellower in summer), 3 = pines (stay green)
        private static int Classify(Material material)
        {
            string name = material.name.ToLower();
            string shader = material.shader != null ? material.shader.name.ToLower() : "";

            if (name.Contains("flower") || name.Contains("petal") || name.Contains("mushroom") || name.Contains("bark")) return 0;
            if (name.Contains("pine")) return 3;
            if (name.Contains("grass") || name.Contains("hill") || name.Contains("clover")) return 2;
            if (shader.Contains("foliage") || name.Contains("leaf") || name.Contains("leaves") || name.Contains("bush") || name.Contains("fern")) return 1;
            // plants of the Poly Haven decor (materials named after the model)
            if (name.Contains("shrub") || name.Contains("celandine") || name.Contains("nettle") || name.Contains("weed") ||
                name.Contains("moss") || name.Contains("periwinkle")) return 1;
            return 0;
        }

        private static Color GetColour(Material material)
        {
            if (material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
            if (material.HasProperty("_Color")) return material.GetColor("_Color");
            if (material.HasProperty("baseColorFactor")) return material.GetColor("baseColorFactor"); // glTF models
            return Color.white;
        }

        private static void SetColour(Material material, Color colour)
        {
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
            if (material.HasProperty("_Color")) material.SetColor("_Color", colour);
            if (material.HasProperty("baseColorFactor")) material.SetColor("baseColorFactor", colour); // glTF models
        }

        private void SetFlowers(bool visible)
        {
            foreach (GameObject flower in flowerObjects)
            {
                if (flower != null) flower.SetActive(visible);
            }
        }

        // ---------- particles and snow ----------

        // petals in spring, pollen in summer, leaves in autumn, snow in winter, falling around the garden
        private void CreateFallingParticles()
        {
            GameObject fallObject = new GameObject("SeasonParticles");
            fallObject.transform.SetParent(transform, false);
            fallObject.transform.position = new Vector3(0f, 9f, 4f);

            fall = fallObject.AddComponent<ParticleSystem>();
            fall.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = fall.main;
            main.loop = true;
            main.startLifetime = 14f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;

            ParticleSystem.ShapeModule shape = fall.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 1f, 22f);

            ParticleSystem.VelocityOverLifetimeModule velocity = fall.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.6f, -0.6f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

            ParticleSystem.NoiseModule noise = fall.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.25f;

            ParticleSystem.RotationOverLifetimeModule rotation = fall.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);

            ParticleSystemRenderer renderer = fall.GetComponent<ParticleSystemRenderer>();
            if (particleMaterial != null) renderer.sharedMaterial = particleMaterial;

            fall.Play();
        }

        // a big flat white sheet just above the lawn, faded in during winter
        private void CreateSnowCover()
        {
            GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Plane);
            cover.name = "SnowCover";
            Destroy(cover.GetComponent<Collider>());
            cover.transform.SetParent(transform, false);
            cover.transform.position = new Vector3(0f, 0.012f, 4f);
            cover.transform.localScale = new Vector3(9f, 1f, 9f);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            snowMaterial = new Material(shader);
            if (shader.name.Contains("Universal"))
            {
                snowMaterial.SetFloat("_Surface", 1f);
                snowMaterial.SetFloat("_Blend", 0f);
                snowMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                snowMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                snowMaterial.SetFloat("_ZWrite", 0f);
                snowMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                snowMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            snowCover = cover.GetComponent<Renderer>();
            snowCover.sharedMaterial = snowMaterial;
            snowCover.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- apply ----------

        private void Apply(Look look)
        {
            if (sun != null)
            {
                sun.color = look.sunColor;
                sun.intensity = look.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(look.sunHeight, sunYaw, 0f);
            }

            if (sky != null && sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", look.skyTint);
            else if (sky != null && sky.HasProperty("_Tint")) sky.SetColor("_Tint", look.skyTint); // HDRI sky: 0.5 grey = no tint
            RenderSettings.fogColor = look.fogColor;
            RenderSettings.ambientSkyColor = look.ambientSky;

            for (int i = 0; i < foliage.Count; i++) SetColour(foliage[i], Multiply(foliageBase[i], look.foliageTint));
            for (int i = 0; i < ground.Count; i++) SetColour(ground[i], Multiply(groundBase[i], look.groundTint));
            Color pineTint = Color.Lerp(Color.white, look.foliageTint, 0.2f);
            for (int i = 0; i < evergreen.Count; i++) SetColour(evergreen[i], Multiply(evergreenBase[i], pineTint));

            if (fall != null)
            {
                ParticleSystem.MainModule main = fall.main;
                main.startColor = look.particleColor;
                ParticleSystem.EmissionModule emission = fall.emission;
                emission.rateOverTime = look.particleRate;
                ParticleSystem.VelocityOverLifetimeModule velocity = fall.velocityOverLifetime;
                velocity.y = new ParticleSystem.MinMaxCurve(-look.particleFallSpeed, -look.particleFallSpeed);
            }

            if (snowCover != null)
            {
                snowCover.enabled = look.snowCover > 0.01f;
                Color white = new Color(0.96f, 0.97f, 1f, look.snowCover);
                SetColour(snowMaterial, white);
            }
        }

        private static Color Multiply(Color colour, Color tint)
        {
            return new Color(colour.r * tint.r, colour.g * tint.g, colour.b * tint.b, colour.a);
        }

        private static Look Copy(Look look)
        {
            return Lerp(look, look, 0f);
        }

        private static Look Lerp(Look a, Look b, float t)
        {
            return new Look
            {
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                sunHeight = Mathf.Lerp(a.sunHeight, b.sunHeight, t),
                skyTint = Color.Lerp(a.skyTint, b.skyTint, t),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                foliageTint = Color.Lerp(a.foliageTint, b.foliageTint, t),
                groundTint = Color.Lerp(a.groundTint, b.groundTint, t),
                particleColor = Color.Lerp(a.particleColor, b.particleColor, t),
                particleRate = Mathf.Lerp(a.particleRate, b.particleRate, t),
                particleFallSpeed = Mathf.Lerp(a.particleFallSpeed, b.particleFallSpeed, t),
                snowCover = Mathf.Lerp(a.snowCover, b.snowCover, t),
                flowers = t < 0.5f ? a.flowers : b.flowers
            };
        }
    }
}
