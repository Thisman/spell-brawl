using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpellBrawl
{
    // Match coordinates are right-handed. Convert once at the rendering boundary.
    public sealed class WorldView : IDisposable
    {
        readonly Camera camera;
        readonly string map;
        readonly Dictionary<string, MageModel> models = new Dictionary<string, MageModel>();
        readonly Dictionary<string, float> deaths = new Dictionary<string, float>();
        readonly ArenaView arena;
        readonly SpellView spells;
        public MageAnimationSettings MageAnimation { get; set; } = MageAnimationSettings.Load();
        public static Vector3 Position(Point p) => new Vector3((float)p.x,(float)p.y,(float)-p.z);

        // Keep the health bar clear of this mage's overhead effects.
        // Nearby mages never change the placement of the label or the effect.
        internal static Vector3 LabelPosition(PlayerState p) =>
            Position(p)+Vector3.up*(p.disarmed ? 3.38f : p.stun || p.poisoned || p.silence ? 3.18f : 2.25f)
                *MageModel.VisualScale(p.rage);

        public WorldView(Camera camera, string map)
        {
            this.camera = camera;
            this.map = map;
            camera.ResetProjectionMatrix();
            camera.fieldOfView = 56;
            camera.nearClipPlane = .1f;
            arena = ArenaView.Create(map, camera);
            spells = SpellView.Create(camera);
        }

        public void Render(MatchState state, float clock, float dt, string focus, string local,
            Vector3 position, float yaw, float pitch, bool aiming, Vector3 aim, bool locked, bool faceAim = true,
            float death = -1)
        {
            camera.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0));
            Vector3 actor = Vector3.zero;
            foreach (var p in state.players)
            {
                bool known = models.TryGetValue(p.id, out var mage);
                if (!known)
                {
                    mage = MageModel.Create(p.skin, p.outfit, false, map);
                    models.Add(p.id, mage);
                    mage.transform.rotation = Facing(p);
                }
                float progress = -1;
                if (p.alive) deaths.Remove(p.id);
                else if (p.id == local) progress = death;
                else if (known && mage.gameObject.activeSelf && MageAnimation.DeathDuration > 0)
                {
                    // A reconnect starts with the eliminated players hidden.
                    // Only animate deaths actually witnessed by this client.
                    if (!deaths.TryGetValue(p.id,out float start)) deaths[p.id] = start = clock;
                    progress = (clock-start)/MageAnimation.DeathDuration;
                }
                bool visible = p.alive || (progress >= 0 && progress < 1);
                mage.gameObject.SetActive(visible);
                if (!visible) continue;
                var location = Position(p);
                mage.transform.position = location;
                if (p.id == focus) actor = location;
                if (!p.alive)
                {
                    mage.Tick(clock, dt, death: progress);
                    continue;
                }
                Vector3 look = aim - location;
                look.y = 0;
                Quaternion rotation = p.id == local && faceAim && aiming && look.sqrMagnitude > .00001f ?
                    Quaternion.LookRotation(look) : Facing(p);
                mage.transform.rotation = Quaternion.Slerp(mage.transform.rotation, rotation, 1 - Mathf.Exp(-dt * 19));
            }
            foreach (var e in state.events)
                if ((e.kind == "cast" || e.kind == "shoot") && e.owner != null && models.TryGetValue(e.owner, out var casting))
                    casting.Cast();
            foreach (var p in state.players)
                if (p.alive) models[p.id].Tick(clock, dt, (float)Maps.Hypot(p.vx, p.vz), Mathf.Clamp01((float)p.y),
                    accelerated: p.haste || p.boost, veiled: p.veil, rage: p.rage);
            arena.Tick(clock, (float)state.radius, actor);
            spells.Reticle(aiming, aim, locked);
            spells.Push(state.events);
            spells.Tick(dt, state);
        }

        public void Clear()
        {
            spells.Clear();
            deaths.Clear();
            foreach (var mage in models.Values) mage.ClearEffects();
        }

        static Quaternion Facing(PlayerState p) =>
            Quaternion.Euler(0, Mathf.Atan2((float)p.ax, (float)-p.az) * Mathf.Rad2Deg, 0);

        public void Dispose()
        {
            foreach (var model in models.Values) if (model) Object.Destroy(model.gameObject);
            models.Clear();
            if (spells) Object.Destroy(spells.gameObject);
            if (arena) Object.Destroy(arena.gameObject);
        }
    }

    public sealed class DressingRoom : IDisposable
    {
        readonly Camera camera;
        readonly GameObject platform, backdrop;
        readonly Material sky;
        readonly Mesh screen;
        readonly Texture2D dusk;
        readonly MageModel[] previews = new MageModel[6];
        MageModel mage;
        public MageModel Hero => mage;
        public static Texture2D LoadImage(string name)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(Resources.Load<TextAsset>(name).bytes, true);
            return texture;
        }

        public DressingRoom(Camera camera)
        {
            this.camera = camera;
            camera.transform.position = new Vector3(0, 2.52f, -7);
            camera.transform.LookAt(new Vector3(0, 1.105f, 0));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 110;
            platform = MageModel.Platform();
            backdrop = new GameObject("Evening skyline", typeof(MeshFilter), typeof(MeshRenderer));
            screen = new Mesh {
                name = "Backdrop",
                vertices = new[] { new Vector3(-.5f,-.5f), new Vector3(-.5f,.5f), new Vector3(.5f,.5f), new Vector3(.5f,-.5f) },
                triangles = new[] { 0,1,2, 0,2,3 }
            };
            backdrop.GetComponent<MeshFilter>().sharedMesh = screen;
            sky = new Material(Resources.Load<Shader>("Backdrop"));
            sky.mainTexture = dusk = LoadImage("Dusk");
            backdrop.GetComponent<MeshRenderer>().sharedMaterial = sky;
            backdrop.transform.position = camera.transform.position + camera.transform.forward * 20;
            backdrop.transform.localScale = Vector3.one * 100;
        }

        public void Cast() => mage?.Cast();

        public void SetVisible(bool visible)
        {
            if (platform.activeSelf == visible) return;
            platform.SetActive(visible);
            if (mage) mage.gameObject.SetActive(visible);
        }

        public void Tick(float time, float dt, int color, int clothes, float yaw, float speed = 0, float death = -1,
            Rect preview = default)
        {
            float aspect = camera.aspect;
            float r = aspect * dusk.height / dusk.width;
            sky.mainTextureScale = new Vector2(Mathf.Min(1, r), Mathf.Min(1, 1 / r));
            sky.mainTextureOffset = (Vector2.one - sky.mainTextureScale) / 2;
            if (!platform.activeSelf) return;
            if (color < 0 || color >= previews.Length) color = 0;
            if (clothes < 0 || clothes >= 64) clothes = 0;
            if (!mage || color != mage.Skin || clothes != mage.Outfit)
            {
                // A colour has its own idle phase. Revisit it without resetting
                // the blink, scarf or stride unless the equipment has changed.
                if (mage) mage.gameObject.SetActive(false);
                mage = previews[color];
                if (!mage || mage.Outfit != clothes)
                {
                    if (mage) Release(mage.gameObject);
                    mage = previews[color] = MageModel.Create(color, clothes, true);
                }
                else mage.gameObject.SetActive(true);
            }
            float scale = Mathf.Min(.91f, aspect * .5f);
            var center = new Vector2(.73f,.49f);
            if (preview.width>0 && preview.height>0)
            {
                // At unit scale the idle mage occupies about 72% of the
                // viewport height, with the hat extending above the pivot.
                scale = Mathf.Min(preview.height/.76f,preview.width*aspect/.7f);
                center = preview.center + Vector2.up*(.07f*scale);
            }
            float fov = 2 * Mathf.Atan(Mathf.Tan(14.5f * Mathf.Deg2Rad) / scale) * Mathf.Rad2Deg;
            var projection = Matrix4x4.Perspective(fov, aspect, .05f, 110);
            projection.m02 = 1-2*center.x;
            projection.m12 = 2*center.y-1;
            camera.projectionMatrix = projection;
            mage.transform.rotation = Quaternion.Euler(0, 180 - yaw * Mathf.Rad2Deg, 0);
            mage.Tick(time, dt, speed, death: death);
        }

        static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        public void Dispose()
        {
            foreach (var model in previews) if (model) Release(model.gameObject);
            Release(platform);
            Release(backdrop);
            Release(sky);
            Release(screen);
            Release(dusk);
            if (camera) camera.ResetProjectionMatrix();
        }
    }
}
