#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed class ModelGallery : Gallery
    {
        [SerializeField] DressingRoom display;
        public MageAnimationSettings MageAnimation { get; set; }
        OutfitEditor editor;
        (VisualElement root, bool english, bool walk, bool jumping, bool replay) animationButtons;
        float death = -1, turn = -.28f, jumpPhase = 1;
        bool walk;

        protected override void BindView()
        {
            MageAnimation = MageAnimationSettings.Load();
            display.Bind(view);
            editor = new OutfitEditor(ui,code =>
            {
                outfit = code;
                skin = OutfitCode.Palette(outfit);
            });
        }

        void ToggleRun()
        {
            death = -1;
            walk = !walk;
        }

        void Attack()
        {
            death = -1;
            display.Cast();
        }

        void Jump()
        {
            death = -1;
            jumpPhase = 0;
        }

        void PreviewDeath()
        {
            if (MageAnimation.DeathDuration <= 0) return;
            walk = false;
            jumpPhase = 1;
            death = 0;
        }

        void Update()
        {
            if (Mode != Viewport.Play) { editor.StopDragging(); return; }
            if (GameInput.Down(Key.W)) ToggleRun();
            if (GameInput.Down(Key.J)) Jump();
            if (GameInput.Down(Key.Space)) Attack();
            if (GameInput.Down(Key.D)) PreviewDeath();
            float dt = Time.deltaTime;
            float yaw = editor.Update(outfit,dt,death >= 0);
            if (death >= 0)
            {
                float duration = MageAnimation.DeathDuration;
                death = duration > 0 ? death + dt / duration : -1;
                if (death >= 1) death = -1;
            }
            if (death<0) turn = yaw + Mathf.Sin(Time.time * .86f) * .067f;
            else if (editor.Dragging) turn = yaw;
            // Same flight time as an unmodified jump, normalized to the preview stage.
            jumpPhase = Mathf.Min(1,jumpPhase + dt * (12f/9.5f));
            display.Tick(Time.time,dt,skin,outfit,turn,walk ? 5 : 0,death,
                air:4*jumpPhase*(1-jumpPhase),deathDuration:MageAnimation.DeathDuration);
        }

        protected override void Draw(VisualElement root)
        {
            BindOutfit(root,editor,outfit);

            bool replay = death >= 0;
            bool jumping = jumpPhase < 1;
            var state = (root,english,walk,jumping,replay);
            if (state == animationButtons) return;
            animationButtons = state;
            var controls = root.Q("animations");
            controls.Q("run").EnableInClassList("selected",walk);
            controls.Q("jump").EnableInClassList("selected",jumping);
            controls.Q("death").EnableInClassList("selected",replay);
            ActionButton(controls,"run",T("Бег","Run"),Icon.Play,ToggleRun).tooltip =
                T("Включить или выключить бег · W","Toggle run · W");
            ActionButton(controls,"jump",T("Прыжок","Jump"),Icon.Jump,Jump).tooltip =
                T("Прыгнуть · J","Jump · J");
            ActionButton(controls,"attack",T("Атака","Attack"),Icon.Swords,Attack).tooltip =
                T("Атаковать · Пробел","Attack · Space");
            string label = replay ? T("Повторить","Replay") : T("Смерть","Death");
            var deathButton = ActionButton(controls,"death",label,Icon.Skull,PreviewDeath);
            deathButton.tooltip = replay ? "" : T("Показать смерть · D","Play death animation · D");
        }
    }
}
#endif
