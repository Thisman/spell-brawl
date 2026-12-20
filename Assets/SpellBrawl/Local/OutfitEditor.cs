using UnityEngine;
using UnityEngine.InputSystem;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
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
            new[] { "Шарф", "Мантия", "Ласточка", "Северный" },
            new[] { "Кристалл", "Полумесяц", "Фонарь", "Солнце" }
        };
        static readonly string[][] en = {
            new[] { "Stargazer", "Crown", "Toadstool", "Top Hat" },
            new[] { "Scarf", "Mantle", "Swallowtail", "Northern" },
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
            if (GameInput.Pressed && pointer.x > Screen.width * .49f && pointer.y > Screen.height * .2f)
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
            ui.Panel(Place(0,0,449,530));
            ui.Stamp(Place(28,34,28,28),Icon.Sparkles,Gold);
            ui.Heading(Place(67,23,306,51),T("Облик мага","Mage outfit"),Size(28));
            bool cancel=ui.Button(Place(379,27,42,42),"",Size(15),icon:Icon.X,sound:"back");
            for(int slot=0;slot<3;slot++)
            {
                float y=89+slot*117.5f;
                string label=slot==0?T("Шапка","Hat"):slot==1?T("Плащ","Cloak"):T("Посох","Staff");
                int current=(outfit>>(slot*2))&3;
                var names=(english?en:ru)[slot];
                ui.Label(Place(31,y,140,25),label,Size(19),Cream,TextAnchor.MiddleLeft);
                ui.Plain(Place(182,y,234,25),names[current],Size(17),Gold,TextAnchor.MiddleRight);
                y+=32;
                if(ui.Arrow(Place(28,y,46,65),Icon.ChevronLeft,Size(27)))Choose(ref outfit,slot,current-1);
                for(int j=0;j<4;j++)
                {
                    bool selected=current==j;
                    float x=82.5f+j*73.25f;
                    var cell=Place(x,y,65,65);
                    bool over=cell.Contains(ui.Pointer);
                    ui.Hint(cell,names[j]);
                    if(ui.Hit(cell)){Choose(ref outfit,slot,j);ui.Audio.Play("click");}
                    float dy=over?-2:0;
                    ui.Fill(Place(x,y+3+dy,65,65),Hex("#1a112b"));
                    ui.Fill(Place(x,y+dy,65,65),selected?Gold:Hex("#8060ab"));
                    ui.Fill(Place(x+3,y+3+dy,59,59),selected?Hex("#533976"):Hex("#201434"));
                    ui.Fill(Place(x+3,y+3+dy,59,5),selected?Hex("#372259"):Hex("#160e29"));
                    ui.Gear(Place(x+6.5f,y+6.5f+dy,52,52),skin,slot,j);
                    if(selected)
                    {
                        ui.Fill(Place(x+49,y+51+dy,18,18),Ink);
                        ui.Fill(Place(x+49,y+49+dy,18,18),Gold);
                        ui.Stamp(Place(x+51,y+51+dy,14,14),Icon.Check,Hex("#352041"));
                    }
                }
                if(ui.Arrow(Place(375,y,46,65),Icon.ChevronRight,Size(27)))Choose(ref outfit,slot,current+1);
            }
            cancel |= ui.Button(Place(28,446,169,53),T("Отменить","Cancel"),Size(19),sound:"back");
            bool save=ui.Button(Place(210,446,211,53),T("Сохранить","Save"),Size(19),true,icon:Icon.Check);
            float center=ui.Width*.73f, bottom=ui.Height*.94f-46;
            if(ui.Button(new Rect(center-140,bottom,46,46),"",16,icon:Icon.ChevronLeft))target-=Mathf.PI/2;
            if(ui.Button(new Rect(center-84,bottom,168,46),T("Повернуть","Turn around"),16,
                icon:Icon.RotateCw,iconColor:Gold))target+=Mathf.PI;
            if(ui.Button(new Rect(center+94,bottom,46,46),"",16,icon:Icon.ChevronRight))target+=Mathf.PI/2;
            if (!save) return cancel ? Result.Cancel : Result.None;
            PlayerPrefs.SetInt("spellbrawl.skin",skin);
            PlayerPrefs.SetInt("spellbrawl.outfit",outfit);
            PlayerPrefs.Save();
            return Result.Save;
        }
    }
}
