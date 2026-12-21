using UnityEngine;
using UnityEngine.InputSystem;
using static SpellBrawl.LocalUi;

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
    internal sealed class OutfitEditor : System.IDisposable
    {
        public enum Result { None, Cancel, Save }

        readonly LocalUi ui;
        readonly Texture2D shade;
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

        public OutfitEditor(LocalUi ui)
        {
            this.ui = ui;
            shade=new Texture2D(2,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            shade.SetPixels(new[]{Hex("#14092d88"),Hex("#14092d00")});
            shade.Apply(false,true);
        }

        public void Dispose() => Object.Destroy(shade);

        public static int Change(int code, int slot, int value)
        {
            int shift = slot * 2;
            return (code & ~(3 << shift)) | ((value & 3) << shift);
        }

        void Choose(ref int outfit, int slot, int value)
        {
            activeSlot = slot;
            outfit = Change(outfit,slot,value);
            target = slot == 1 ? Mathf.PI-.17f : -.28f;
        }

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

        public Result Draw(bool english, int skin, ref int outfit)
        {
            string T(string ru,string en) => english ? en : ru;
            float w=ui.Width,h=ui.Height;
            ui.HomeShade();
            GUI.DrawTextureWithTexCoords(new Rect(0,0,w*.58f,h),shade,new Rect(.25f,0,.5f,1));
            float s=Mathf.Min(1,w*.44f/449);
            float left=w*.25f-224.5f*s;
            float top=h*.5f-265*s;
            Rect Place(float x,float y,float width,float height) =>
                new Rect(left+x*s,top+y*s,width*s,height*s);
            int Size(float v)=>Mathf.RoundToInt(v*s);
            bool touch=ui.TouchMode;
            var layout=touch ? new TouchOutfitLayout(w,h,ui.TouchSize) : default;
            var close=touch ? layout.Close(ui.NavigationBounds(false)) : Place(379,27,42,42);
            ui.Panel(touch ? layout.Panel : Place(0,0,449,530));
            ui.Stamp(touch ? new Rect(24,close.center.y-20,40,40) : Place(28,34,28,28),Icon.Sparkles,Gold);
            ui.Heading(touch ? new Rect(78,close.y,close.x-90,close.height) : Place(67,23,306,51),
                T("Облик мага","Mage outfit"),touch ? ui.TouchFont(34,15) : Size(28));
            int icon=touch ? ui.TouchFont(28,15) : 16;
            int captionSize=ui.TouchFont(24,12), actionSize=ui.TouchFont(26,14);
            int arrow=touch ? ui.TouchFont(42,19) : Size(27);
            bool cancel=ui.Button(close,"",touch ? icon : Size(15),icon:Icon.X,sound:"back");
            for(int slot=0;slot<3;slot++)
            {
                float y=89+slot*117.5f;
                string label=slot==0?T("Шапка","Hat"):slot==1?T("Плащ","Cloak"):T("Посох","Staff");
                int current=(outfit>>(slot*2))&3;
                var names=(english?en:ru)[slot];
                var row=touch ? layout.Row(slot) : default;
                var caption=new Rect(row.x+10,row.y,row.width-20,layout.CaptionHeight-2);
                ui.Label(touch ? caption : Place(31,y,140,25),label,touch ? captionSize : Size(19),Cream,TextAnchor.MiddleLeft);
                ui.Plain(touch ? caption : Place(182,y,234,25),names[current],touch ? captionSize : Size(17),Gold,TextAnchor.MiddleRight);
                y+=32;
                if(ui.Arrow(touch ? layout.Item(slot,0) : Place(28,y,46,65),Icon.ChevronLeft,arrow))
                    Choose(ref outfit,slot,current-1);
                for(int j=0;j<4;j++)
                {
                    bool selected=current==j;
                    float x=82.5f+j*73.25f;
                    var cell=touch ? layout.Item(slot,j+1) : Place(x,y,65,65);
                    bool over=cell.Contains(ui.Pointer);
                    ui.Hint(cell,names[j]);
                    if(ui.Hit(cell)){Choose(ref outfit,slot,j);ui.Audio.Play("click");}
                    float side=touch ? Mathf.Min(cell.width,row.height-layout.CaptionHeight) : cell.width;
                    float scale=side/65;
                    float topEdge=(touch ? (row.y+layout.CaptionHeight+row.yMax)*.5f-side*.5f : cell.y)-(over ? 2*scale : 0);
                    Rect Tile(float dx,float dy,float width,float height) =>
                        new Rect(cell.center.x-side*.5f+dx*scale,topEdge+dy*scale,width*scale,height*scale);
                    ui.Fill(Tile(0,3,65,65),Hex("#1a112b"));
                    ui.Fill(Tile(0,0,65,65),selected?Gold:Hex("#8060ab"));
                    ui.Fill(Tile(3,3,59,59),selected?Hex("#533976"):Hex("#201434"));
                    ui.Fill(Tile(3,3,59,5),selected?Hex("#372259"):Hex("#160e29"));
                    ui.Gear(Tile(6.5f,6.5f,52,52),skin,slot,j);
                    if(selected)
                    {
                        ui.Fill(Tile(49,51,18,18),Ink);
                        ui.Fill(Tile(49,49,18,18),Gold);
                        ui.Stamp(Tile(51,51,14,14),Icon.Check,Hex("#352041"));
                    }
                }
                if(ui.Arrow(touch ? layout.Item(slot,5) : Place(375,y,46,65),Icon.ChevronRight,arrow))
                    Choose(ref outfit,slot,current+1);
            }
            cancel |= ui.Button(touch ? layout.Cancel : Place(28,446,169,53),T("Отменить","Cancel"),touch ? actionSize : Size(19),sound:"back");
            bool save=ui.Button(touch ? layout.Save : Place(210,446,211,53),T("Сохранить","Save"),touch ? actionSize : Size(19),true,icon:Icon.Check);
            float center=ui.Width*.73f, bottom=ui.Height*.94f-46;
            string turn=T("Повернуть","Turn around");
            if(touch && ui.TextWidth(turn,actionSize)+2*actionSize+12>layout.Turn.width)turn="";
            if(ui.Button(touch ? layout.TurnLeft : new Rect(center-140,bottom,46,46),"",icon,icon:Icon.ChevronLeft))target-=Mathf.PI/2;
            if(ui.Button(touch ? layout.Turn : new Rect(center-84,bottom,168,46),turn,touch ? (turn=="" ? icon : actionSize) : 16,
                icon:Icon.RotateCw,iconColor:Gold))target+=Mathf.PI;
            if(ui.Button(touch ? layout.TurnRight : new Rect(center+94,bottom,46,46),"",icon,icon:Icon.ChevronRight))target+=Mathf.PI/2;
            if (!save) return cancel ? Result.Cancel : Result.None;
            PlayerPrefs.SetInt("spellbrawl.skin",skin);
            PlayerPrefs.SetInt("spellbrawl.outfit",outfit);
            PlayerPrefs.Save();
            return Result.Save;
        }
    }
}
