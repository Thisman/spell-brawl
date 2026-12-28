using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SpellBrawl
{
    // The main menu and the model inspection scene share selection and rotation.
    internal sealed class OutfitEditor
    {
        readonly LocalUi ui;
        internal VisualElement Preview { get; set; }
        float yaw = -.28f, target = -.28f, lastX;
        int activeSlot;
        bool dragging;
        static readonly string[][] ru = {
            new[] { "Звездочёт", "Корона", "Мухомор", "Цилиндр" },
            new[] { "Шарф", "Мантия", "Без плаща", "Северный" },
            new[] { "Кристалл", "Полумесяц", "Фонарь", "Солнце" }
        };
        static readonly string[][] en = {
            new[] { "Stargazer", "Crown", "Toadstool", "Top Hat" },
            new[] { "Scarf", "Mantle", "No cloak", "Northern" },
            new[] { "Crystal", "Crescent", "Lantern", "Sun" }
        };

        public static string StyleName(bool english, int slot, int value) => (english ? en : ru)[slot][value];
        public OutfitEditor(LocalUi ui) => this.ui = ui;

        public static int Change(int code, int slot, int value)
        {
            int shift = slot * 2;
            return (code & ~(3 << shift)) | ((value & 3) << shift);
        }

        internal void Choose(ref int outfit, int slot, int value)
        {
            activeSlot = slot;
            outfit = Change(outfit,slot,value);
            target = slot == 1 ? Mathf.PI-.17f : -.28f;
        }

        internal void Turn(float radians) => target+=radians;
        public bool Dragging => dragging;
        public void StopDragging() => dragging = false;

        public float Update(ref int outfit, float dt, bool freeze = false)
        {
            if (GameInput.Down(Key.UpArrow)) activeSlot = (activeSlot+2)%3;
            if (GameInput.Down(Key.DownArrow)) activeSlot = (activeSlot+1)%3;
            if (GameInput.Down(Key.LeftArrow) || GameInput.Down(Key.RightArrow))
            {
                Choose(ref outfit,activeSlot,(outfit >> activeSlot*2) + (GameInput.Down(Key.LeftArrow) ? -1 : 1));
                ui.Audio.Play("click");
            }
            var pointer = GameInput.Position;
            if (GameInput.Pressed && Preview?.panel != null &&
                Preview.worldBound.Contains(ui.ScreenToUi(pointer) + Preview.parent.worldBound.position))
            {
                lastX = pointer.x;
                dragging = true;
            }
            if (!GameInput.Holding) dragging = false;
            if (dragging)
            {
                target += (pointer.x - lastX) * .012f * ui.Settings.Sensitivity;
                lastX = pointer.x;
            }
            if (!freeze || dragging)
                yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, target * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 9)) * Mathf.Deg2Rad;
            return yaw;
        }

        public static void Save(int skin,int outfit)
        {
            PlayerPrefs.SetInt("spellbrawl.skin",skin);
            PlayerPrefs.SetInt("spellbrawl.outfit",outfit);
            PlayerPrefs.Save();
        }
    }
}
