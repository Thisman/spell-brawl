using System.Collections.Generic;
using UnityEngine;

namespace SpellBrawl
{
    // Match coordinates are right-handed. Convert once at the rendering boundary.
    public sealed class WorldView : MonoBehaviour
    {
        [SerializeField] ArenaView standard, ruins, isles;
        [SerializeField] MageModel[] actors;
        [SerializeField] SpellView spells;
        [SerializeField] MageAnimationSettings mageAnimation;

        Camera view;
        ArenaView arena;
        GroundMarks ground;
        bool preview;
        readonly Dictionary<string, MageModel> models = new();
        readonly Dictionary<string, float> deaths = new();
        public MageAnimationSettings MageAnimation { get => mageAnimation; set => mageAnimation = value; }
        internal bool PlayingDeath { get; private set; }
        public static Vector3 Position(Point p) => new Vector3((float)p.x,(float)p.y,(float)-p.z);

        // Berserk includes its own shield. The red rim already identifies it.
        internal static bool ShowShield(PlayerState p) => p.shield > 0 && !p.rage;
        internal static bool ShieldCoating(PlayerState p) => p.shield > 0 || p.sanctuary;
        internal static int IconCount(PlayerState p) =>
            (p.silence ? 1 : 0) + (p.disarmed ? 1 : 0) + (ShowShield(p) ? 1 : 0) + (p.reflect ? 1 : 0);

        // Keep the health bar clear of this mage's overhead effects.
        // Nearby mages never change the placement of the label or the effect.
        internal static Vector3 LabelPosition(PlayerState p)
        {
            bool icons = IconCount(p)>0;
            float height = p.stun && icons ? 3.6f : p.disarmed ? 3.38f :
                p.stun || p.poisoned || icons ? 3.18f : 2.25f;
            return Position(p)+Vector3.up*height*MageModel.VisualScale(p.rage);
        }

        internal void Bind(Camera camera, string map, GroundMarks confirmed = null)
        {
            ground = confirmed ?? new GroundMarks();
            preview = confirmed == null;
            view = camera;
            arena = map switch { "ruins" => ruins, "isles" => isles, _ => standard };
            standard.gameObject.SetActive(arena == standard);
            if (ruins) ruins.gameObject.SetActive(arena == ruins);
            if (isles) isles.gameObject.SetActive(arena == isles);
            foreach (var actor in actors) actor.gameObject.SetActive(false);
            models.Clear();
            deaths.Clear();
            gameObject.SetActive(true);
            arena.Bind(camera);
            spells.Bind(camera);
        }

        internal void Hide()
        {
            if (arena) Clear();
            gameObject.SetActive(false);
        }

        public void Render(MatchState state, float clock, float dt, string focus, string local,
            Vector3 position, float yaw, float pitch, bool aiming, Vector3 aim, bool locked, bool faceAim = true,
            float death = -1)
        {
            view.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0));
            PlayingDeath = false;
            Vector3 actor = Vector3.zero;
            foreach (var p in state.players)
            {
                bool known = models.TryGetValue(p.id, out var mage);
                if (!known)
                {
                    mage = actors[models.Count];
                    mage.Configure(p.skin, p.outfit, arena != standard);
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
                    PlayingDeath = true;
                    mage.Tick(clock, dt, death: progress, deathDuration: MageAnimation.DeathDuration);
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
                    accelerated: p.haste || p.boost, veiled: p.veil, rage: p.rage,
                    shielded: ShieldCoating(p), reflecting: p.reflect, freeze: p.frozen ? (float)p.freeze : -1);
            if (preview) ground.Apply(state);
            arena.Paint(ground);
            arena.Tick(clock, (float)state.radius, actor);
            spells.Reticle(aiming, aim, locked);
            spells.Push(state.events);
            spells.Tick(dt, state, models);
        }

        public void Clear()
        {
            ground?.Clear();
            if (arena) arena.Paint(ground);
            spells.Clear();
            deaths.Clear();
            foreach (var mage in models.Values) mage.ClearEffects();
        }

        static Quaternion Facing(PlayerState p) =>
            Quaternion.Euler(0, Mathf.Atan2((float)p.ax, (float)-p.az) * Mathf.Rad2Deg, 0);
    }
}
