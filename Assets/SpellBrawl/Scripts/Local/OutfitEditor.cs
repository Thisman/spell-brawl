using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SpellBrawl
{
    // The main menu saves the preset immediately. The inspection gallery only previews it.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class OutfitEditor
    {
        readonly LocalUi ui;
        readonly Action<int> select;
        internal VisualElement Preview { get; set; }
        float yaw = -.28f, target = -.28f, lastX;
        bool dragging;
        static readonly LocalUi.Icon[] portraits = Enumerable.Range(1,OutfitCode.Count)
            .Select(i => Enum.Parse<LocalUi.Icon>(OutfitCode.Hero(i).key)).ToArray();

        public static int CharacterCount => OutfitCode.Count;
        public static LocalUi.Icon Portrait(int character) => portraits[character-1];
        public static string CharacterName(bool english, int character) =>
            english ? OutfitCode.Hero(character).en : OutfitCode.Hero(character).ru;

        public OutfitEditor(LocalUi ui, Action<int> select)
        {
            this.ui = ui;
            this.select = select;
        }

        internal void Choose(int character)
        {
            target = -.28f;
            select(OutfitCode.ForCharacter(character));
        }

        public bool Dragging => dragging;
        public void StopDragging() => dragging = false;

        public float Update(int outfit, float dt, bool freeze = false)
        {
            bool previous = GameInput.Down(Key.LeftArrow) || GameInput.Down(Key.UpArrow);
            bool next = GameInput.Down(Key.RightArrow) || GameInput.Down(Key.DownArrow);
            if (previous || next)
            {
                int character = OutfitCode.Character(outfit) + (previous ? -1 : 1);
                Choose(character < 1 ? CharacterCount : character > CharacterCount ? 1 : character);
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
    }
}
