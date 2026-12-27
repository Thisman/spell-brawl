#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed class ModelGallery : Gallery
    {
        DressingRoom display;
        public MageAnimationSettings MageAnimation { get; set; }
        OutfitEditor editor;
        (VisualElement root, bool english, bool walk, bool replay) animationButtons;
        float death = -1, turn = -.28f;
        bool walk;

        protected override void CreateView()
        {
            MageAnimation = MageAnimationSettings.Load();
            display = new DressingRoom(view);
            editor = new OutfitEditor(ui);
        }

        public static int Change(int code, int slot, int value) => OutfitEditor.Change(code,slot,value);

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

        void PreviewDeath()
        {
            if (MageAnimation.DeathDuration <= 0) return;
            walk = false;
            death = 0;
        }

        void Update()
        {
            if (Mode != Viewport.Play || MenuActive()) { editor.StopDragging(); return; }
            if (GameInput.Down(Key.W)) ToggleRun();
            if (GameInput.Down(Key.Space)) Attack();
            if (GameInput.Down(Key.D)) PreviewDeath();
            float dt = Time.deltaTime;
            float yaw = editor.Update(ref outfit,dt,death >= 0);
            if (death >= 0)
            {
                float duration = MageAnimation.DeathDuration;
                death = duration > 0 ? death + dt / duration : -1;
                if (death >= 1) death = -1;
            }
            if (death<0) turn = yaw + Mathf.Sin(Time.time * .86f) * .067f;
            else if (editor.Dragging) turn = yaw;
            display.Tick(Time.time,dt,skin,outfit,turn,walk ? 5 : 0,death);
        }

        void Choose(int slot, int value) => editor.Choose(ref outfit,slot,value);

        void Save()
        {
            OutfitEditor.Save(skin,outfit);
            Home();
        }

        protected override void Draw(VisualElement root)
        {
            BindOutfit(root,editor,skin,outfit,value=>skin=value,Choose,Home,Save);

            bool replay = death >= 0;
            var state = (root,english,walk,replay);
            if (state == animationButtons) return;
            animationButtons = state;
            var controls = root.Q("animations");
            controls.Q("run").EnableInClassList("selected",walk);
            controls.Q("death").EnableInClassList("selected",replay);
            ActionButton(controls,"run",T("Бег","Run"),Icon.Play,ToggleRun).tooltip =
                T("Включить или выключить бег · W","Toggle run · W");
            ActionButton(controls,"attack",T("Атака","Attack"),Icon.Swords,Attack).tooltip =
                T("Атаковать · Пробел","Attack · Space");
            string label = replay ? T("Повторить","Replay") : T("Смерть","Death");
            var deathButton = ActionButton(controls,"death",label,Icon.Skull,PreviewDeath);
            deathButton.tooltip = replay ? "" : T("Показать смерть · D","Play death animation · D");
            int font = 16;
            while (font > 12 && ui.TextWidth(label,font) > 120-12-16*1.8f) font--;
            deathButton.style.fontSize = font;
            var icon = deathButton.Q("icon");
            icon.style.width = icon.style.height = font*1.28f;
        }

        protected override void ReleaseView()
        {
            display?.Dispose();
        }
    }
}
#endif
