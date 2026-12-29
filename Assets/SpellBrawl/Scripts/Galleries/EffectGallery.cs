#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    // Preview the same player snapshot and renderer as a match, without
    // projectiles, damage, spell timers or other combatants.
    public sealed class EffectGallery : Gallery
    {
        enum Effect { Stun, Freeze, Poison, Root, Silence, Disarm, Pull, Haste, Veil, Rage, Shield, Reflect, Sheep, Dance }
        readonly (string ru, string en, string art)[] entries = {
            ("Оглушение", "Stun", "shuffle"),
            ("Заморозка", "Freeze", "blizzard"),
            ("Отравление", "Poison", "dart"),
            ("Обездвиживание", "Root", "rootfield"),
            ("Молчание", "Silence", "mute"),
            ("Обезоруживание", "Disarm", null),
            ("Притяжение", "Pull", "vortex"),
            ("Ускорение", "Haste", "rush"),
            ("Бесплотность", "Ghost form", "veil"),
            ("Берсерк", "Berserk", "juggernaut"),
            ("Щит", "Shield", "aegis"),
            ("Отражение", "Reflection", "mirror"),
            ("Овечка", "Sheep", "sheep"),
            ("Танец", "Dance", "dance")
        };

        [SerializeField] WorldView world;
        [SerializeField, Min(.1f)] float orbitDistance;
        Vector3 pivot;
        float pitch;
        PlayerState mage;
        MatchState frame;
        int current = (int)Effect.Root;
        int active = 1 << (int)Effect.Root;
        bool combined, paused;
        float clock, freezeStart, runTime, yaw, zoom = 1;

        protected override void BindView()
        {
            world.Bind(view, Maps.Default);
            pivot = view.transform.position + view.transform.forward * orbitDistance;
            pitch = view.transform.eulerAngles.x * Mathf.Deg2Rad;
            yaw = view.transform.eulerAngles.y * Mathf.Deg2Rad;
            mage = new PlayerState { id="preview", skin=skin, outfit=outfit, hp=120, maxHp=120 };
            frame = new MatchState {
                map=Maps.Default, radius=24, players=new[] { mage }, events=Array.Empty<BattleEvent>(),
                shots=Array.Empty<ShotState>(), zones=Array.Empty<ZoneState>()
            };
        }


        void Replay()
        {
            clock = freezeStart = runTime = 0;
            paused = false;
            world.Clear();
        }

        void Combine(bool on)
        {
            combined = on;
            if (on || active == 0) return;
            // Return to a checked effect even if the last click turned one off.
            if (!On((Effect)current))
            {
                current = 0;
                while (!On((Effect)current)) ++current;
            }
            Select(current);
        }

        void Select(int index)
        {
            current = index;
            if (combined)
            {
                active ^= 1 << index;
                if (index == (int)Effect.Freeze) freezeStart = clock;
                paused = false;
            }
            else
            {
                active = 1 << index;
                Replay();
            }
        }

        void Next(int delta)
        {
            combined = false;
            Select((current + delta + entries.Length) % entries.Length);
        }

        bool On(Effect effect) => (active & (1 << (int)effect)) != 0;

        void Update()
        {
            if (Mode != Viewport.Play) return;
            if (GameInput.Down(Key.LeftArrow)) Next(-1);
            if (GameInput.Down(Key.RightArrow)) Next(1);
            if (GameInput.Down(Key.Space)) paused = !paused;
            if (GameInput.Down(Key.R)) Replay();
            if (GameInput.Holding && OnStage)
                yaw += GameInput.Delta.x * .005f * ui.Settings.Sensitivity;
            zoom = Mathf.Clamp(zoom - StageWheel*.04f*ui.Settings.ScrollSpeed, .7f, 1.65f);

            float dt = paused ? 0 : Mathf.Min(.12f, Time.deltaTime);
            clock += dt;
            frame.time = clock;
            mage.stun = On(Effect.Stun);
            mage.frozen = On(Effect.Freeze);
            mage.freeze = mage.frozen ? Mathf.Clamp01((clock-freezeStart)/2) : 0;
            mage.poisoned = On(Effect.Poison);
            mage.poisonAge = clock%1;
            mage.root = On(Effect.Root);
            mage.silence = On(Effect.Silence);
            mage.disarmed = On(Effect.Disarm);
            mage.pulled = On(Effect.Pull);
            mage.pullX = mage.pulled ? Mathf.Cos(clock) : 0;
            mage.pullZ = mage.pulled ? Mathf.Sin(clock) : 0;
            mage.haste = On(Effect.Haste);
            mage.phase = mage.veil = On(Effect.Veil);
            mage.rage = On(Effect.Rage);
            mage.shield = On(Effect.Shield) ? 26 : 0;
            mage.reflect = On(Effect.Reflect);
            mage.sheep = On(Effect.Sheep);
            mage.dance = On(Effect.Dance);

            // Move through the arena so the actual afterimages follow the path.
            bool running = (mage.haste || mage.sheep) && !mage.dance;
            if (running) runTime += dt;
            mage.x = 7 * Mathf.Sin(runTime);
            mage.vx = running ? 7 * Mathf.Cos(runTime) : 0;
            mage.ax = running ? mage.vx : .28;
            mage.az = 1;
            var rotation = Quaternion.Euler(pitch*Mathf.Rad2Deg, yaw*Mathf.Rad2Deg, 0);
            bool icons = WorldView.IconCount(mage)>0;
            bool overhead = icons || mage.stun || mage.poisoned;
            float lift = mage.rage ? (overhead ? 1.56f : .87f) : 0;
            if (mage.stun && icons) lift += mage.rage ? .55f : .35f;
            float framing = mage.rage ? (overhead ? 11.6f : 8.3f) : orbitDistance;
            var focus = WorldView.Position(mage) + pivot + Vector3.up*lift;
            float distance = Mathf.Max(framing,mage.haste ? 8.3f : 0) * zoom / Mathf.Min(1,view.aspect/1.55f);
            var eye = focus - rotation * Vector3.forward * distance;
            world.Render(frame,clock,dt,mage.id,"",eye,yaw,pitch,false,Vector3.zero,false);
        }

        (VisualElement root, int current, int active, bool combined, bool english, bool paused) displayed;

        protected override void Draw(VisualElement root)
        {
            var state = (root,current,active,combined,english,paused);
            if (displayed == state) return;
            var panel = root.Q("trials");
            Text(panel,"title",T("Эффекты","Effects"));
            ActionButton(panel,"clear",T("Снять все","Clear all"),Icon.X,() => active = 0);
            panel.Q("single").EnableInClassList("primary",!combined);
            panel.Q("combine").EnableInClassList("primary",combined);
            ActionButton(panel,"single",T("По одному","Single"),null,() => Combine(false));
            ActionButton(panel,"combine",T("Вместе","Combine"),null,() => Combine(true)).tooltip =
                T("Выберите несколько эффектов","Select multiple effects");

            var rows = panel.Q("effects");
            rows.EnableInClassList("combined",combined);
            for (int i = 0; i < entries.Length; ++i)
            {
                int index = i;
                var (ru, en, art) = entries[i];
                var row = rows[i];
                row.EnableInClassList("checked",On((Effect)i));
                var button = ActionButton(row,"select",english ? en : ru,art == null ? Icon.Swords : null,() => Select(index));
                if (art == null) continue;
                var icon = button.Q("icon");
                Show(icon,true);
                Picture(icon,Icons.Card(art));
            }

            if (displayed.root != root || displayed.current != current) RevealSelection(rows[current]);
            var playback = root.Q("playback");
            ActionButton(playback,"previous","",Icon.ChevronLeft,() => Next(-1)).tooltip =
                T("Показать предыдущий эффект отдельно","Show the previous effect alone");
            ActionButton(playback,"pause",paused ? T("Продолжить","Resume") : T("Пауза","Pause"),null,() => paused = !paused);
            ActionButton(playback,"replay",T("Повторить","Replay"),null,Replay);
            ActionButton(playback,"next","",Icon.ChevronRight,() => Next(1)).tooltip =
                T("Показать следующий эффект отдельно","Show the next effect alone");
            displayed = state;
        }
    }
}
#endif
