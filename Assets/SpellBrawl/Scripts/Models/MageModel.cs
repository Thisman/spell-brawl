using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
#if UNITY_EDITOR
    [ExecuteAlways]
#endif
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MageModel : MonoBehaviour
    {
        [SerializeField] internal bool detail;
        [SerializeField] internal Transform body, shadow;
        [SerializeField] internal MageCharacter[] characters = System.Array.Empty<MageCharacter>();
        [SerializeField] internal MeshRenderer[] trailRenderers = System.Array.Empty<MeshRenderer>();

        public int Skin { get; private set; }
        public int Outfit { get; private set; } = -1;
        public bool Detail => detail;
        public float IdlePhase { get; private set; }
        public int Character => OutfitCode.Character(Outfit);
        internal int Stage { get; private set; }
        internal const int PoseRate = 12;
        const float Frame = 1f/PoseRate, VeilOpacity = .2f;
        static readonly System.Random idle = new();
        MageCharacter hero;
        SheepModel lamb;
        internal MageCharacter Current => hero;
        internal float StandingHeight { get; private set; }
        Vector3 normalScale, shadowScale;
        float remainder, lastAir;
        int stride, attack = -1;
        bool running, jumping, dancing, dying, poseDirty, transparent, enlarged;
        Vector3 glow;
        Material solid, ghost;
        MageAfterimages afterimages;
        MaterialPropertyBlock appearance;

        internal static float VisualScale(bool rage) => rage ? 2f : 1f;
        internal static float DeathFall(float progress) => Clamp01((progress-.085f)/.42f);

#if UNITY_EDITOR
        [Header("Scene preview")]
        [Range(1,OutfitCode.Count)] public int previewCharacter = 1;
        public bool previewDaylight;

        void OnEnable()
        {
            if (!Application.isPlaying) OnValidate();
        }

        void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall -= RefreshPreview;
            UnityEditor.EditorApplication.delayCall += RefreshPreview;
        }

        public void RefreshPreview()
        {
            if (!this || Application.isPlaying || !isActiveAndEnabled || !gameObject.scene.IsValid() || !body || Outfit >= 0 ||
                characters.Length != OutfitCode.Count ||
                System.Array.Exists(characters, c => !c || !c.surface || !c.motion)) return;
            Select(Clamp(previewCharacter,1,characters.Length)-1,previewDaylight);
            hero.Pose(hero.motion.clips[0].frames[0]);
        }
#endif

        internal void Configure(int skin, int outfit, bool daylight)
        {
            if (Outfit < 0)
            {
                normalScale = transform.localScale;
                if (shadow) shadowScale = shadow.localScale;
            }
            else ClearEffects();
            afterimages?.Dispose();
            afterimages = null;
            Outfit = OutfitCode.Normalize(outfit);
            Skin = OutfitCode.Palette(Outfit);
            IdlePhase = (float)idle.NextDouble() * 2 * PI;
            Select(Character-1,daylight);
            Tick(0,0);
        }

        void Select(int index, bool daylight)
        {
            Stage = detail ? 2 : daylight ? 1 : 0;
            // The serialized entries are shared prefab references. A preview slot
            // normally visits just one entry, while a battle slot can be reused.
            // Find also recovers a preview already present after an editor reload.
            var source = characters[index];
            var cached = body.Find(source.name);
            if (!cached)
            {
                var added = Instantiate(source,body,false);
                added.name = source.name;
                cached = added.transform;
#if UNITY_EDITOR
                if (!Application.isPlaying) added.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.HideInHierarchy;
#endif
            }
            if (!hero)
            {
                foreach (Transform child in body)
                    if (child != cached) child.gameObject.SetActive(false);
            }
            else if (hero.transform != cached) hero.gameObject.SetActive(false);
            hero = cached.GetComponent<MageCharacter>();
            hero.gameObject.SetActive(true);
            solid = hero.surface.sharedMaterial;
            StandingHeight = hero.surface.sharedMesh.bounds.size.y * transform.localScale.y;
            SetAppearance(false,false,1);
            if (shadow)
            {
                appearance.Clear();
                appearance.SetFloat("_Stage",Stage);
                shadow.GetComponent<MeshRenderer>().SetPropertyBlock(appearance);
            }
        }

        void SetAppearance(bool veil, bool rage, float opacity, Vector3 effects = default)
        {
            if (enlarged != rage) transform.localScale = normalScale * VisualScale(rage);
            enlarged = rage;
            glow = effects;
            if (transparent != veil)
            {
                transparent = veil;
                if (veil)
                {
                    if (!ghost) ghost = new Material(Resources.Load<Shader>("VeiledHero"));
                    ghost.CopyPropertiesFromMaterial(solid);
                    ghost.renderQueue = 3007; // After ground marks and echoes, before spell flashes.
                }
                hero.surface.sharedMaterial = veil ? ghost : solid;
            }
            appearance ??= new MaterialPropertyBlock();
            appearance.Clear();
            appearance.SetFloat("_Stage",Stage);
            appearance.SetFloat("_Rage",rage ? 1 : 0);
            appearance.SetVector("_StatusGlow",glow);
            appearance.SetFloat("_Opacity",veil ? VeilOpacity : opacity);
            hero.surface.SetPropertyBlock(appearance);
            if (lamb?.Visible == true) lamb.SetAppearance(hero.surface.sharedMaterial,appearance);
        }

        bool SetSheep(bool active)
        {
            if (active == (lamb?.Visible == true)) return false;
            lamb ??= new SheepModel(body);
            float ratio = active ? SheepModel.HeightRatio : 1;
            float height = hero.surface.sharedMesh.bounds.size.y * ratio;
            lamb.Show(active,Skin,height);
            hero.gameObject.SetActive(!active);
            StandingHeight = height * normalScale.y;
            if (shadow) shadow.localScale = shadowScale * ratio;
            // Baked echoes retain both the source rig and its texture.
            afterimages?.Dispose();
            afterimages = null;
            if (active) attack = -1;
            poseDirty = true;
            return true;
        }

        public void Cast()
        {
            attack = 0;
            poseDirty = true;
        }

        public void Tick(float t, float dt, float speed = 0, float air = 0, float death = -1f,
            bool accelerated = false, bool veiled = false, bool rage = false, float deathDuration = 3,
            bool shielded = false, bool reflecting = false, float freeze = -1,
            bool dance = false, bool sheep = false)
        {
            bool changedForm = SetSheep(sheep && death < 0);
            if (death >= 0)
            {
                if (!dying)
                {
                    afterimages?.Clear();
                    attack = -1;
                    dancing = false;
                    dying = true;
                }
                float count = Max(1,deathDuration*PoseRate);
                float progress = death >= 1 ? 1 : Floor(death*count+.0001f)/count;
                var fall = hero.motion.clips[4].frames;
                hero.Pose(fall[RoundToInt(progress*(fall.Length-1))]);
                body.gameObject.SetActive(progress < 1);
                SetAppearance(false,false,1-SmoothStep(0,1,(progress-.65f)/.35f));
                if (!detail)
                {
                    float drop = DeathFall(progress);
                    // The snapshot keeps the point of impact. Only the visible
                    // body descends, with the same trajectory as the camera.
                    body.localPosition = Vector3.down * (Max(0,transform.position.y)*drop*drop/transform.lossyScale.y);
                }
            }
            else
            {
                // Berserk grants its own shield. Only the red rim represents that pair.
                // Zero chill is already an active freeze when entering a blizzard.
                var effects = new Vector3(shielded && !rage ? 1 : 0, reflecting ? 1 : 0,
                    freeze < 0 ? 0 : Lerp(.65f,1,freeze));
                if (dying)
                {
                    dying = false;
                    body.localPosition = Vector3.zero;
                    body.gameObject.SetActive(true);
                    poseDirty = true;
                    SetAppearance(veiled,rage,1,effects);
                }
                else if (changedForm || veiled != transparent || rage != enlarged || effects != glow)
                    SetAppearance(veiled,rage,1,effects);
                if (sheep) lamb.Pose(t,speed,air,dance);
                else Animate(t,dt,speed,air,dance);
                if (!detail)
                {
                    if (accelerated) afterimages ??= new MageAfterimages(this,sheep ? lamb : null);
                    afterimages?.Tick(dt,accelerated,veiled ? VeilOpacity : 1);
                }
            }
            if (shadow) shadow.localPosition = Vector3.up * ((.032f-transform.position.y)/transform.localScale.y);
        }

        void Animate(float t, float dt, float speed, float air, bool dance)
        {
            var clips = hero.motion.clips;
            // Older local OpenGame imports have only the first five clips.
            dance &= clips.Length > 5;
            bool moving = !dance && speed>.1f, airborne = !dance && air>.001f;
            bool start = dancing!=dance || (!dance && poseDirty) || running!=moving || jumping!=airborne;
            if (dancing!=dance) stride = 0;
            dancing = dance;
            if (dance) attack = -1;
            poseDirty = false;
            running = moving;
            jumping = airborne;
            remainder = start ? 0 : remainder+dt;
            int steps = FloorToInt(remainder*PoseRate+.0001f);
            if (!start && steps == 0 && dt > 0) return;
            remainder = Max(0,remainder-steps*Frame);

            if (dance)
            {
                var frames = clips[5].frames;
                stride = (stride+steps)%frames.Length;
                hero.Pose(frames[stride]);
                return;
            }
            stride = moving ? (stride+steps)%clips[1].frames.Length : 0;
            var idle = clips[0].frames;
            int key = FloorToInt((t-remainder+IdlePhase/2.7f)*PoseRate+.0001f);
            var pose = moving ? clips[1].frames[stride] : idle[(key%idle.Length+idle.Length)%idle.Length];
            if (airborne)
            {
                // Invert the match's parabolic jump, leaving world altitude to the simulation.
                float half = .5f*Sqrt(1-Clamp01(air));
                float phase = air >= lastAir ? .5f-half : .5f+half;
                var jump = clips[2].frames;
                pose = jump[RoundToInt(Lerp(.18f,.82f,phase)*(jump.Length-1))];
            }
            lastAir = air;

            HeroMotion.Frame strike = null;
            if (attack >= 0)
            {
                attack += steps;
                // Compress the long wind-up and recovery around contact at keys 14–15.
                int sample = attack switch { 0=>8, 1=>12, 2=>14, 3=>15, 4=>18, 5=>22, _=>-1 };
                if (sample < 0) attack = -1;
                else if (airborne || moving) strike = clips[3].frames[sample];
                else pose = clips[3].frames[sample];
            }
            hero.Pose(pose,strike);
        }

        internal void ClearEffects()
        {
            SetSheep(false);
            body.localPosition = Vector3.zero;
            body.gameObject.SetActive(true);
            dying = running = jumping = dancing = poseDirty = false;
            attack = -1;
            stride = 0;
            lastAir = remainder = 0;
            if (hero) SetAppearance(false,false,1);
            afterimages?.Clear();
        }

        void OnDisable() => afterimages?.Clear();
        void OnDestroy()
        {
            afterimages?.Dispose();
            lamb?.Dispose();
            if (!ghost) return;
            if (Application.isPlaying) Destroy(ghost);
            else DestroyImmediate(ghost);
        }
    }
}
