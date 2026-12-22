using UnityEngine;
using UnityEngine.InputSystem;

namespace SpellBrawl
{
    internal readonly struct TouchOutfitLayout
    {
        public readonly Rect Panel, Preview, Cancel, Save, TurnLeft, Turn, TurnRight;
        readonly float size, gap, rowGap;
        public float CaptionHeight => Mathf.Max(34,size/3);

        public TouchOutfitLayout(float width, float height, float touchSize)
        {
            // Six controls in each equipment row, three under the preview.
            size = Mathf.Min(Mathf.Max(68,touchSize),(width-84)/9);
            gap = Mathf.Min(size/6,(width-24-9*size)/10);
            rowGap = Mathf.Min(size/6,(height-30-5*size)/6);
            float w = Mathf.Max(Mathf.Min(width*.5f,940),6*size+7*gap);
            float bottom = height-18-size;
            Panel = new Rect(12,12+size+rowGap,w,bottom-12-size-2*rowGap);
            Preview = new Rect(Panel.xMax+gap,Panel.y,width-24-w-gap,Panel.height);
            Cancel = new Rect(Panel.x,bottom,(w-gap)*.44f,size);
            Save = new Rect(Cancel.xMax+gap,bottom,w-Cancel.width-gap,size);
            TurnLeft = new Rect(Preview.x,bottom,size,size);
            TurnRight = new Rect(Preview.xMax-size,bottom,size,size);
            Turn = new Rect(TurnLeft.xMax+gap,bottom,Preview.width-2*(size+gap),size);
        }

        public Rect Close(Rect navigation) =>
            new Rect(Mathf.Min(Panel.xMax,navigation.x-gap)-size,12,size,size);

        public Rect Row(int slot)
        {
            float h = (Panel.height-4*rowGap)/3;
            return new Rect(Panel.x+gap,Panel.y+rowGap+slot*(h+rowGap),Panel.width-2*gap,h);
        }

        public Rect Item(int slot, int column)
        {
            var row = Row(slot);
            float w = (row.width-5*gap)/6;
            // On a short screen extend the hit area into the caption strip.
            float h = Mathf.Max(size,row.height-CaptionHeight);
            return new Rect(row.x+column*(w+gap),row.yMax-h,w,h);
        }
    }

    // The main menu and the model inspection scene share selection and rotation.
    internal sealed class OutfitEditor
    {
        readonly LocalUi ui;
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
            if (GameInput.Pressed && (ui.TouchMode
                ? new TouchOutfitLayout(ui.Width,ui.Height,ui.TouchSize).Preview.Contains(ui.ScreenToUi(pointer))
                : pointer.x > Screen.width * .49f && pointer.y > Screen.height * .2f))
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
