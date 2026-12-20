#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    // Preview the same player snapshot and renderer as a match, without
    // projectiles, damage, spell timers or other combatants.
    public sealed class EffectGallery : Gallery
    {
        enum Effect { Stun, Freeze, Poison, Root, Silence, Disarm, Pull, Haste, Veil, Rage, Shield, Reflect }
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
            ("Отражение", "Reflection", "mirror")
        };

        WorldView world;
        PlayerState mage;
        MatchState frame;
        int current = (int)Effect.Root;
        int active = 1 << (int)Effect.Root;
        bool combined, paused;
        float clock, freezeStart, runTime, yaw, zoom = 1;

        protected override void CreateView()
        {
            world = new WorldView(view, Maps.Default);
            mage = new PlayerState { id="preview", skin=skin, outfit=outfit, hp=120, maxHp=120 };
            frame = new MatchState {
                map=Maps.Default, radius=24, players=new[] { mage }, events=Array.Empty<BattleEvent>(),
                shots=Array.Empty<ShotState>(), zones=Array.Empty<ZoneState>()
            };
        }

        protected override void ReleaseView() => world?.Dispose();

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
            if (Mode != Viewport.Play || MenuActive()) return;
            if (GameInput.Down(Key.LeftArrow)) Next(-1);
            if (GameInput.Down(Key.RightArrow)) Next(1);
            if (GameInput.Down(Key.Space)) paused = !paused;
            if (GameInput.Down(Key.R)) Replay();
            if (GameInput.Holding && GameInput.Position.x > Screen.width * .48f)
                yaw += GameInput.Delta.x * .005f * ui.Settings.Sensitivity;
            zoom = Mathf.Clamp(zoom - GameInput.Wheel*.04f*ui.Settings.ScrollSpeed, .7f, 1.65f);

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

            // Move through the arena so the actual afterimages follow the path.
            if (mage.haste) runTime += dt;
            mage.x = 7 * Mathf.Sin(runTime);
            mage.vx = mage.haste ? 7 * Mathf.Cos(runTime) : 0;
            mage.ax = mage.haste ? mage.vx : .28;
            mage.az = 1;
            const float pitch = .31f;
            var rotation = Quaternion.Euler(pitch*Mathf.Rad2Deg, yaw*Mathf.Rad2Deg, 0);
            bool overhead = mage.silence || mage.disarmed || mage.stun || mage.poisoned;
            float height = mage.rage ? (overhead ? 2.64f : 1.95f) : 1.08f;
            float framing = mage.rage ? (overhead ? 11.6f : 8.3f) : 6.5f;
            var focus = WorldView.Position(mage) + Vector3.up*height;
            float distance = Mathf.Max(framing,mage.haste ? 8.3f : 0) * zoom / Mathf.Min(1,view.aspect/1.55f);
            var eye = focus - rotation * Vector3.forward * distance;
            var projection = Matrix4x4.Perspective(38, view.aspect, .1f, 330);
            projection.m02 = -.43f;
            view.projectionMatrix = projection;
            world.Render(frame,clock,dt,mage.id,"",eye,yaw,pitch,false,Vector3.zero,false);
        }

        protected override void Draw()
        {
            ui.Panel(Box(0,0,400,648));
            ui.Stamp(Box(24,25,30,30),Icon.Sparkles,Gold);
            ui.Heading(Box(67,17,185,45),T("Эффекты","Effects"),26);
            if (ui.Button(Box(254,21,124,39),T("Снять все","Clear all"),14,compact:true,icon:Icon.X))
                active = 0;
            if (ui.Button(Box(21,72,176,42),T("По одному","Single"),16,!combined)) Combine(false);
            if (ui.Button(Box(203,72,176,42),T("Вместе","Combine"),16,combined,
                hint:T("Выберите несколько эффектов","Select multiple effects"))) Combine(true);
            for (int i=0; i<entries.Length; ++i)
            {
                var (ru, en, art) = entries[i];
                float y = 131 + i*41;
                var row = Box(22,y,356,39);
                bool selected = On((Effect)i);
                bool over = GUI.enabled && row.Contains(ui.Pointer);
                if (ui.Hit(row))
                {
                    ui.Audio.Play("click");
                    Select(i);
                }
                ui.Bevel(row,3,selected ? Hex("#674394") : over ? Hex("#4d3474") : Hex("#291b45"));
                if (selected) ui.Fill(Box(22,y+3,4,33),Gold);
                if (art != null) ui.Art(Box(34,y+3,33,33),art);
                else ui.Stamp(Box(37,y+6,27,27),Icon.Swords,Hex("#ff987b"));
                ui.Label(Box(80,y+4,251,31),english ? en : ru,17,selected ? Gold : Cream,TextAnchor.MiddleLeft);
                if (combined) ui.Frame(Box(341,y+9,21,21),selected ? Gold : Purple);
                if (selected) ui.Stamp(Box(342,y+10,19,19),Icon.Check,Gold);
            }
            float center = ui.Width*.715f, bottom = ui.Height-87;
            if (ui.Button(new Rect(center-208,bottom,49,48),"",19,icon:Icon.ChevronLeft,
                hint:T("Показать предыдущий эффект отдельно","Show the previous effect alone"))) Next(-1);
            if (ui.Button(new Rect(center-150,bottom,146,48),paused ? T("Продолжить","Resume") : T("Пауза","Pause"),16))
                paused = !paused;
            if (ui.Button(new Rect(center+4,bottom,146,48),T("Повторить","Replay"),16,true)) Replay();
            if (ui.Button(new Rect(center+159,bottom,49,48),"",19,icon:Icon.ChevronRight,
                hint:T("Показать следующий эффект отдельно","Show the next effect alone"))) Next(1);
        }
    }
}
#endif
