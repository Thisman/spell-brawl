#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed class ModelGallery : Gallery
    {
        DressingRoom display;
        public MageAnimationSettings MageAnimation { get; set; }
        OutfitEditor editor;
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

        protected override void Draw()
        {
            if (editor.Draw(english,skin,ref outfit) != OutfitEditor.Result.None) Home();
            float center=ui.Width*.73f, bottom=ui.Height*.94f-46;
            Rect AnimationButton(int index) => new Rect(center-60+index*128,bottom-54,120,43);
            if(ui.Button(AnimationButton(-1),T("Бег","Run"),16,icon:Icon.Play,
                compact:true,selected:walk,hint:T("Включить или выключить бег · W","Toggle run · W")))ToggleRun();
            if(ui.Button(AnimationButton(0),T("Атака","Attack"),16,icon:Icon.Swords,
                compact:true,hint:T("Атаковать · Пробел","Attack · Space")))Attack();
            if(ui.Button(AnimationButton(1),death>=0?T("Повторить","Replay"):T("Смерть","Death"),16,icon:Icon.Skull,
                compact:true,selected:death>=0,hint:death>=0?null:T("Показать смерть · D","Play death animation · D")))PreviewDeath();
        }

        protected override void ReleaseView()
        {
            display?.Dispose();
            editor?.Dispose();
        }
    }
}
#endif
