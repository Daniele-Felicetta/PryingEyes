using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PryingEyes.Deserto;

namespace PryingEyes.Pista
{
    /// <summary>The showroom of the garage: a bike with its rider on a dark plate, turning slowly under three lights, photographed by a camera of its own into a texture the menu shows. It stands far from everything
    /// else (nothing of the stage is in the picture of the game and nothing of the game in the stage's), is built when the garage is first opened and is switched off when it closes. The camera is never left to
    /// draw by itself: the stage draws it by hand every frame it is on (a window that is hidden, as in the automated runs, does not draw the cameras of its own accord).</summary>
    public sealed class GarageStage : MonoBehaviour
    {
        public const int Width = 960, Height = 640;
        /// <summary>Degrees a second: a bit more than a turn in a quarter of a minute.</summary>
        public const float TurnRate = 24f;
        static readonly Vector3 Far = new Vector3(0f, -3000f, 0f);
        static readonly Color Backdrop = new Color(0.030f, 0.034f, 0.041f);
        const int StudioVolumeLayer = 11;

        public RenderTexture Picture { get; private set; }
        public float Spin { get; private set; }
        /// <summary>The bike and the livery on the plate (-1 when empty).</summary>
        public int Bike { get; private set; } = -1;
        public int Skin { get; private set; } = -1;
        /// <summary>The outfit of the rider on the plate (-1 for the leathers and the helmet of the bike's livery).</summary>
        public int Outfit { get; private set; } = -1;
        /// <summary>The bike on the plate has its rider (false: the bike alone, as the desert's store shows it).</summary>
        public bool Rider { get; private set; } = true;
        /// <summary>For the tests: the bike put together and how many parts it has.</summary>
        public PistaBikeRig Rig { get; private set; }
        public string DisplayModel { get; private set; }
        public Camera Cam { get; private set; }
        /// <summary>The garage is open: the lights are on and the picture is drawn every frame.</summary>
        public bool Active { get; private set; }

        GameObject bike;
        Light key, rim, fill;
        ReflectionProbe reflections;
        Material wallMat;
        Material plinthMat, rimMat;
        Mesh plinthMesh, rimMesh;
        VolumeProfile studioGrade;

        /// <summary>'xOffset' puts a second stage beside the first (the lights reach 18 m: the desert's store has one for every seat of a shared screen, 60 m apart).</summary>
        public static GarageStage Create(float xOffset = 0f)
        {
            var go = new GameObject("Garage - vetrina");
            go.transform.position = Far + new Vector3(xOffset, 0f, 0f);
            var stage = go.AddComponent<GarageStage>();
            stage.Build();
            stage.SetActive(false);
            return stage;
        }

        void Build()
        {
            Picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "Vetrina del garage", antiAliasing = 4, useMipMap = false };

            plinthMat = PistaTex.Detail(PistaTex.Plain("Piatto", new Color(0.17f, 0.17f, 0.18f), 0.40f, 0.27f),
                "BrushedAlloy", 0.36f, 0.00006f);
            plinthMesh = Disc("Piatto", new[] {
                new Vector2(0f, -0.076f), new Vector2(1.47f, -0.076f), new Vector2(1.51f, -0.044f),
                new Vector2(1.51f, -0.020f), new Vector2(1.506f, -0.011f), new Vector2(1.493f, -0.003f),
                new Vector2(1.466f, 0f), Vector2.zero
            }, plinthMat, true);
            rimMat = PistaTex.Lit("Anello satinato", new Color(0.23f, 0.24f, 0.26f), 0.49f, 0.72f);
            rimMesh = Disc("Anello", new[] {
                new Vector2(1.505f, -0.043f), new Vector2(1.512f, -0.041f),
                new Vector2(1.512f, -0.028f), new Vector2(1.505f, -0.026f)
            }, rimMat, false);

            // The backdrop. The desert's sky dome has enormous bounds and is drawn for every camera, so without a wall behind the plate the desert's sky (and its hour of the day) would stand behind the
            // bike in the store of the desert. An opaque wall in the colour of the studio hides it; in the track mode nothing is there to hide and the wall is the colour the camera clears to anyway.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.name = "Fondale";
            var wallCollider = wall.GetComponent<Collider>();
            if (wallCollider != null) Destroy(wallCollider);
            wall.transform.SetParent(transform, false);
            wall.transform.localPosition = new Vector3(0f, -0.5f, -9f);
            wall.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);                       // a Quad faces -z: turned to face the camera, which stands on the +z side
            wall.transform.localScale = new Vector3(70f, 50f, 1f);
            wallMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Pista_Fondale" };
            wallMat.SetColor("_BaseColor", Backdrop);
            var backdrop = Resources.Load<Texture2D>("Moto/GarageBackdrop");
            if (backdrop != null)
            {
                wallMat.SetTexture("_BaseMap", backdrop);
                wallMat.SetColor("_BaseColor", new Color(0.88f, 0.91f, 0.95f));
                wallMat.SetTextureScale("_BaseMap", new Vector2(6f, 6f));
                wallMat.SetTextureOffset("_BaseMap", new Vector2(-2.5f, -2.5f));
            }
            var wallRenderer = wall.GetComponent<MeshRenderer>();
            wallRenderer.sharedMaterial = wallMat; wallRenderer.shadowCastingMode = ShadowCastingMode.Off; wallRenderer.receiveShadows = false;

            key = MakeLight("Luce principale", LightType.Spot, new Vector3(-3.4f, 3.6f, 3.2f), 33f, new Color(1f, 0.98f, 0.95f), 18f, 62f, true);
            rim = MakeLight("Controluce", LightType.Spot, new Vector3(3.6f, 2.8f, -3.4f), 48f, new Color(0.84f, 0.92f, 1f), 18f, 60f);
            fill = MakeLight("Luce di riempimento", LightType.Point, new Vector3(2.6f, 1.1f, 3.2f), 16f, new Color(0.96f, 0.98f, 1f), 14f, 0f);

            var studio = Resources.Load<Cubemap>("Moto/GarageSoftboxes");
            if (studio != null)
            {
                reflections = gameObject.AddComponent<ReflectionProbe>();
                reflections.mode = ReflectionProbeMode.Custom;
                reflections.customBakedTexture = studio;
                reflections.center = Vector3.up;
                reflections.size = new Vector3(9f, 5f, 9f);
                reflections.importance = 10;
                reflections.intensity = 0.85f;
            }

            var cgo = new GameObject("Camera vetrina");
            cgo.transform.SetParent(transform, false);
            cgo.transform.localPosition = new Vector3(0f, 1.3f, 5.4f);
            cgo.transform.LookAt(transform.position + new Vector3(0f, 0.74f, 0f));
            Cam = cgo.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Backdrop;
            Cam.fieldOfView = 26f; Cam.nearClipPlane = 0.2f; Cam.farClipPlane = 40f;
            Cam.allowHDR = true; Cam.depth = -50f; Cam.enabled = false;
            Cam.targetTexture = Picture;
            var extra = Cam.GetUniversalAdditionalCameraData();
            // A local volume keeps the studio's highlight response independent of the desert and track grading.
            cgo.layer = StudioVolumeLayer;
            var volume = cgo.AddComponent<Volume>();
            volume.isGlobal = false;
            var volumeBounds = cgo.AddComponent<BoxCollider>();
            volumeBounds.size = Vector3.one * 22f;
            volumeBounds.isTrigger = true;
            studioGrade = ScriptableObject.CreateInstance<VolumeProfile>();
            studioGrade.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            volume.sharedProfile = studioGrade;
            extra.volumeLayerMask = 1 << StudioVolumeLayer;
            extra.renderPostProcessing = true; extra.renderShadows = true;
            var listener = cgo.GetComponent<AudioListener>();
            if (listener != null) Destroy(listener);
        }

        Mesh Disc(string name, Vector2[] profile, Material mat, bool receiveShadows)
        {
            var disc = new GameObject(name);
            disc.transform.SetParent(transform, false);
            var mesh = DesertLathe.Turn(name, profile, 112);
            disc.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = disc.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = receiveShadows;
            return mesh;
        }

        Light MakeLight(string name, LightType type, Vector3 at, float intensity, Color colour, float range, float angle, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.LookAt(transform.position + new Vector3(0f, 0.6f, 0f));
            var l = go.AddComponent<Light>();
            l.type = type; l.color = colour; l.intensity = intensity; l.range = range; l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (type == LightType.Spot) l.spotAngle = angle;
            if (shadows)
            {
                l.shadowStrength = 0.9f; l.shadowBias = 0.008f; l.shadowNormalBias = 0.24f;
                l.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
            }
            return l;
        }

        /// <summary>The stage on or off (the picture is drawn by Tick every frame it is on).</summary>
        public void SetActive(bool on)
        {
            Active = on;
            if (key != null) key.enabled = on;
            if (rim != null) rim.enabled = on;
            if (fill != null) fill.enabled = on;
            if (reflections != null) reflections.enabled = on;
        }

        /// <summary>Put this bike in this livery (a skin of Livery, or -1 for the livery the bike comes in) on the plate, its rider in the leathers and helmet of this outfit (a skin of Livery, or -1 for the bike's
        /// own); nothing is rebuilt when it is already there.</summary>
        public void Show(int bikeIndex, int skin, int outfit = -1, bool rider = true)
        {
            bikeIndex = Mathf.Clamp(bikeIndex, 0, Bikes.Count - 1);
            if (bike != null && bikeIndex == Bike && skin == Skin && outfit == Outfit && rider == Rider) return;
            if (bike != null) { bike.SetActive(false); Destroy(bike); }
            DisplayModel = null;
            var spec = Bikes.Get(bikeIndex);
            bike = new GameObject("Moto " + spec.name);
            bike.transform.SetParent(transform, false);
            var livery = Livery.For(skin >= 0 ? skin : spec.skin);
            if (outfit >= 0) livery = Livery.WithRider(livery, outfit);
            Rig = PistaBikeMesh.Build(bike.transform, spec.meshStyle, livery, rider);
            Rig.root.localScale = Vector3.one * spec.meshScale;
            // the bike casts and receives the shadow of the key light (the helmet on the shoulder, the fairing on the engine, the wheels on the plate); the windscreen is glass and casts none
            foreach (var r in bike.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = r.name == PistaBikeModel.NumberDecalNode ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            foreach (var r in Rig.screenParts) if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
            Bike = bikeIndex; Skin = skin; Outfit = outfit; Rider = rider;
            Pose(0f);
        }

        public void ShowModel(string id, System.Action<Transform> build, float scale)
        {
            if (DisplayModel == id) return;
            if (bike != null) { bike.SetActive(false); Destroy(bike); }
            bike = new GameObject(id);
            bike.transform.SetParent(transform, false);
            bike.transform.localScale = Vector3.one * scale;
            build(bike.transform);
            Bike = Skin = Outfit = -1;
            Rig = null;
            Rider = false;
            DisplayModel = id;
            Pose(0f);
        }

        void Pose(float dt, BikeView state = default)
        {
            if (Rig == null)
            {
                if (bike != null) bike.transform.localRotation = Quaternion.Euler(0f, Spin, 0f);
                return;
            }
            var p = transform.position;
            state.x = p.x; state.y = p.y; state.z = p.z; state.heading = Spin * Mathf.Deg2Rad;
            Rig.Pose(state, dt);
            Rig.Lights(false, false);
        }

        /// <summary>Every frame the garage is open: the plate turns and the picture is drawn.</summary>
        public void Tick(float dt)
        {
            Spin = Mathf.Repeat(Spin + TurnRate * dt, 360f);
            Pose(dt);
            if (Active && Cam != null) Cam.Render();
        }

        /// <summary>Turn the plate to an angle at once (the tests photograph it from the side and from the front).</summary>
        public void SetSpin(float degrees) { Spin = Mathf.Repeat(degrees, 360f); Pose(0f); }

        /// <summary>For the tests: a photograph of the bike on the plate, w x h pixels, drawn at once. The plate is turned to 'spin' degrees first (0 the bike faces the camera, 90 it shows its right side, 180 its tail), the
        /// camera stands 'dist' metres away at the height 'camY' and looks 'aim' metres above the plate or the optional focus. The camera goes back to where it was afterwards.</summary>
        public Texture2D Snapshot(float spin, float dist, float camY, float aim, float fov, int w, int h, Transform focus = null, BikeView? state = null)
        {
            SetSpin(spin);
            if (state.HasValue) Pose(0f, state.Value);
            var t = Cam.transform;
            var p0 = t.localPosition; var r0 = t.localRotation; float f0 = Cam.fieldOfView; var rt0 = Cam.targetTexture;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            Vector3 center = focus != null ? transform.InverseTransformPoint(focus.position) : Vector3.zero;
            t.localPosition = new Vector3(center.x, camY, center.z + dist);
            t.LookAt(transform.TransformPoint(center + new Vector3(0f, aim, 0f)));
            Cam.fieldOfView = fov;
            Cam.targetTexture = rt;
            Cam.Render();
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            Cam.targetTexture = rt0; t.localPosition = p0; t.localRotation = r0; Cam.fieldOfView = f0;
            RenderTexture.ReleaseTemporary(rt);
            if (state.HasValue) Pose(0f);
            return tex;
        }

        void OnDestroy()
        {
            if (Picture != null) { Picture.Release(); Destroy(Picture); }
            if (wallMat != null) Destroy(wallMat);
            if (plinthMat != null) Destroy(plinthMat);
            if (rimMat != null) Destroy(rimMat);
            if (plinthMesh != null) Destroy(plinthMesh);
            if (rimMesh != null) Destroy(rimMesh);
            if (studioGrade != null)
            {
                foreach (var component in studioGrade.components) Destroy(component);
                Destroy(studioGrade);
            }
        }
    }
}
