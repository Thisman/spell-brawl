using System;
using UnityEngine;

namespace SpellBrawl
{
    // Pixel UI shared by the standalone game and inspection scenes.
    public sealed partial class LocalUi : IDisposable
    {
        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;

        public static readonly Color Ink = Hex("#210f32"), Gold = Hex("#ffd865"),
            Pale = Hex("#e0d2ff"), Purple = Hex("#7655a5");
        static readonly Color border = Hex("#9d7ec2"), plum = Hex("#302152");
        readonly Texture2D art;
        public static readonly Color Cream=Hex("#fff6e9");
        readonly Font heavy,regular;
        readonly Texture2D sheen;
        readonly GUIStyle type;
        Matrix4x4 previous;

        public float Width { get; private set; }
        public float Height { get; private set; }
        internal bool TouchMode { get; set; } = Mobile;
        internal float TouchSize { get; private set; }
        internal int TouchFont(int minimum,int pixels) =>
            Mathf.Max(minimum,Mathf.RoundToInt(TouchSize*pixels/48));
        // Fit the same logical layout to every render target, including native
        // resolution. Drawing and pointer input both use this transform.
        // The Web player already insets its canvas with CSS. Native phones
        // report their usable area in bottom-left screen coordinates.
        internal static Rect ScreenArea
        {
            get
            {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
                return Screen.safeArea;
#else
                return new Rect(0,0,Screen.width,Screen.height);
#endif
            }
        }
        public float Scale => DisplayScale(ScreenArea.width,ScreenArea.height);
        internal static float DisplayScale(float width,float height) =>
            Mathf.Min(width/980f,height/720f);
        // Convert 48 dp (CSS pixels in the Web player) to layout units. Keep
        // the smallest supported landscape layout below 480 x 270 as well.
        internal static float TouchTarget(float width,float height) =>
            Mathf.Min(128,48 / DisplayScale(width,height));

        static float TouchTarget(Rect area)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Screen.width/height describe the selected graphics resolution.
            SpellBrawl_GetViewport(out int width,out int height);
            return TouchTarget(width,height);
#else
            float density = Screen.dpi > 0 ? Screen.dpi/160f : 1;
            return TouchTarget(area.width/density,area.height/density);
#endif
        }
        internal static Vector2 ScreenToUi(Vector2 point,Rect area,float scale) =>
            new Vector2(point.x-area.x,area.yMax-point.y)/scale;
        internal Vector2 ScreenToUi(Vector2 point) => ScreenToUi(point,ScreenArea,Scale);

        internal LocalAudio Audio { get; }
        public GameSettings Settings { get; } = new GameSettings();
        public LocalUi(GameObject camera = null)
        {
            Settings.ApplyResolution();
            if (!camera && Camera.main) camera = Camera.main.gameObject;
            if (camera) Audio = new LocalAudio(camera,Settings);
            heavy=Resources.Load<Font>("SpellBrawl");
            regular=Resources.Load<Font>("SpellBrawlRegular");
            sheen=Sheen();
            type = new GUIStyle
            {
                font = heavy, wordWrap = true, richText = false
            };
            art = LoadArt("CardArt", "Spell and item icons", CardSheet, CardSheet);
            menuArt = LoadArt("MenuArt", "Controls and outfit icons", 256, 160);
            pointerButton.performed+=CaptureButton;
            pointerButton.Enable();
        }

        static Texture2D LoadArt(string asset, string name, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point
            };
            texture.LoadRawTextureData(Resources.Load<TextAsset>(asset).bytes);
            texture.Apply(false, true);
            return texture;
        }

        public void Begin()
        {
            tooltip = null;
            tooltipAbove = null;
            ReadPointer();
            previous = GUI.matrix;
            Rect area = ScreenArea;
            float scale = DisplayScale(area.width,area.height);
            Width = area.width / scale;
            Height = area.height / scale;
            TouchSize = TouchMode ? TouchTarget(area) : 0;
            GUI.matrix = Matrix4x4.TRS(new Vector3(area.x,Screen.height-area.yMax),Quaternion.identity,
                new Vector3(scale,scale,1));
        }

        public void End()
        {
            if (tooltip != null && !TouchMode && Event.current.type == EventType.Repaint)
            {
                var mouse=Pointer;
                type.font=heavy;
                type.wordWrap=true;
                type.fontSize = 15;
                var content = new GUIContent(tooltip);
                float w = Mathf.Min(350,type.CalcSize(content).x + 24);
                float h = type.CalcHeight(content,w - 24) + 22;
                float anchor = tooltipAbove ?? mouse.y;
                var rect = new Rect(Mathf.Clamp(mouse.x-w*.5f,6,Width-w-6),
                    anchor > h+22 ? anchor-h-12 : mouse.y+20,w,h);
                Panel(rect,null,Ink);
                Label(Inset(rect,8),tooltip,15,Pale);
            }
            GUI.matrix = previous;
        }
        public void Dispose()
        {
            Settings.Save();
            pointerButton.Dispose();
            Audio?.Dispose();
            Focus(null);
            UnityEngine.Object.Destroy(sheen);
            UnityEngine.Object.Destroy(art);
            UnityEngine.Object.Destroy(menuArt);
            if (noticeLogo) UnityEngine.Object.Destroy(noticeLogo);
        }

        public void Fill(Rect r, Color color)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0 || r.height <= 0) return;
            Color saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        static Rect Inset(Rect r, float d) =>
            new Rect(r.x + d, r.y + d, r.width - 2*d, r.height - 2*d);

        public void Bevel(Rect r, float notch, Color color)
        {
            Fill(new Rect(r.x + notch,r.y,r.width - 2*notch,r.height),color);
            Fill(new Rect(r.x,r.y + notch,notch,r.height - 2*notch),color);
            Fill(new Rect(r.xMax - notch,r.y + notch,notch,r.height - 2*notch),color);
        }

        public void Frame(Rect r,Color color,float thickness=2)
        {
            Fill(new Rect(r.x,r.y,r.width,thickness),color);
            Fill(new Rect(r.x,r.yMax-thickness,r.width,thickness),color);
            Fill(new Rect(r.x,r.y+thickness,thickness,r.height-thickness*2),color);
            Fill(new Rect(r.xMax-thickness,r.y+thickness,thickness,r.height-thickness*2),color);
        }

        void Silhouette(Rect r, float depth)
        {
            r.height+=depth;
            Bevel(r,6,Ink);
            Fill(new Rect(r.x+3,r.y+3,r.width-6,r.height-6),Ink);
        }

        public void HomeShade()
        {
            Fill(new Rect(0,Height*.86f,Width,Height*.04f),Hex("#160d371a"));
            Fill(new Rect(0,Height*.9f,Width,Height*.05f),Hex("#160d3733"));
            Fill(new Rect(0,Height*.95f,Width,Height*.05f),Hex("#160d3759"));
        }

        public void Panel(Rect r, Color? rim = null, Color? fill = null)
        {
            Silhouette(r,fill.HasValue ? 3 : 6);
            Rect body=Inset(r,3);
            Color edge=rim ?? Hex("#8968aa");
            Bevel(body,3,edge);
            if(fill.HasValue)
            {
                Fill(Inset(body,2),fill.Value);
                Fill(new Rect(body.x+2,body.y+2,body.width-4,3),Hex("#140b2e99"));
                return;
            }
            Fill(new Rect(body.x+3,body.y,body.width-6,3),Color.Lerp(edge,Hex("#fff6dc"),.32f));
            var face=Inset(body,3);
            Fill(face,Hex("#38285b"));
            Fill(new Rect(face.x,face.y,face.width,7),Hex("#49316d"));
            Fill(new Rect(face.x,face.y+face.height*.24f,face.width,face.height*.52f),Hex("#322353"));
            Fill(new Rect(face.x,face.y+face.height*.76f,face.width,face.height*.24f),Hex("#2d204d"));
            Fill(new Rect(face.x,body.yMax-5,face.width,5),Hex("#231338"));
        }

        public void Choice(Rect r, Color edge)
        {
            Silhouette(r,6);
            var border=Inset(r,3);
            Bevel(border,3,edge);
            Fill(new Rect(border.x+3,border.y,border.width-6,3),Color.Lerp(edge,Hex("#fff6dc"),.32f));
            var inside=Inset(r,6);
            Fill(inside,Hex("#281c42"));
            Fill(new Rect(inside.x,inside.y+inside.height*.85f,inside.width,inside.height*.15f),Hex("#231737"));
            Fill(new Rect(inside.x,r.yMax-8,inside.width,5),Hex("#231338"));
        }

        public void Keycap(Rect rect,string text,int size=14)
        {
            Fill(new Rect(rect.x,rect.y+2,rect.width,rect.height),Ink);
            Fill(rect,Hex("#1b1436"));
            Frame(rect,Hex("#9684c3"));
            Plain(rect,text,size);
        }

        public float TextWidth(string text,int size,bool bold=true)
        {
            type.font=bold?heavy:regular;
            type.fontSize=size;
            return Mathf.Ceil(type.CalcSize(new GUIContent(text)).x);
        }

        public void Label(Rect r,string text,int size=18,Color? color=null,TextAnchor align=TextAnchor.MiddleCenter)
            => Write(r,text,size,color??Cream,align,heavy);

        public void Plain(Rect r,string text,int size=16,Color? color=null,TextAnchor align=TextAnchor.MiddleCenter)
            => Write(r,text,size,color??Cream,align,regular);

        void Write(Rect r,string text,int size,Color color,TextAnchor align,Font font)
        {
            if (Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(text))return;
            type.font=font;
            type.fontSize=size;
            type.alignment=align;
            type.normal.textColor=color;
            type.wordWrap=r.height>size*1.9f;
            GUI.Label(r,text,type);
            // The browser's pixel font rasterizer covered the edge pixels
            // more densely than Unity's dynamic font atlas at the same size.
            if(color.a>=.99f)
            {
                color.a=font==heavy?.75f:1;
                type.normal.textColor=color;
                GUI.Label(r,text,type);
            }
        }

        public void Heading(Rect r,string text,int size,TextAnchor align=TextAnchor.MiddleLeft)
        {
            r.y+=3; Label(r,text,size,Hex("#1c0c2e"),align);
            r.y-=3; Label(r,text,size,Cream,align);
        }

        // Wrap using the advance widths of the regular face. Unity's built-in
        // line spacing is too tight for the original card descriptions.
        public int Paragraph(Rect r,string text,int size,Color color,bool center=false,float line=1.47f,bool measure=false)
        {
            int lines=0, start=0;
            while(start<text.Length)
            {
                int end=text.IndexOf(' ',start);
                if(end<0)end=text.Length;
                while(end<text.Length)
                {
                    int next=text.IndexOf(' ',end+1);
                    if(next<0)next=text.Length;
                    if(TextWidth(text.Substring(start,next-start),size,false)>r.width+1)break;
                    end=next;
                }
                if(!measure)
                    Plain(new Rect(r.x,r.y+lines*size*line,r.width,size*line),
                        text.Substring(start,end-start),size,color,center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft);
                start=end+1;
                lines++;
            }
            return lines;
        }

        // Original stepped 96 x 20 highlight mask shared by both button colours.
        static Texture2D Sheen()
        {
            var image=new Texture2D(96,20,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[96*20];
            void Band(int x,int y,int width,int height,Color c)
            {
                for(int j=y;j<y+height;j++)
                    for(int i=x;i<x+width;i++)
                    {
                        int n=(19-j)*96+i;
                        Color old=pixels[n];
                        float alpha=c.a+old.a*(1-c.a);
                        Color value=(c*c.a+old*old.a*(1-c.a))/alpha;
                        value.a=alpha;
                        pixels[n]=value;
                    }
            }
            void Steps(float a,string rgb,bool up,params int[] coords)
            {
                Color color=Hex(rgb); color.a=a;
                int start=0;
                for(int i=0;i<coords.Length;i+=2)
                {
                    int stop=coords[i],h=coords[i+1];
                    Band(start,up?0:h,stop-start,up?h:20-h,color);
                    start=stop;
                }
            }
            Steps(.14f,"#ffffff",true,13,7,28,6,38,5,52,6,72,5,81,4,96,5);
            Steps(.18f,"#ffffff",true,8,4,16,2,24,3,57,2,67,3,86,2,96,3);
            var light=Hex("#fffce170");
            Band(3,1,6,1,light);Band(3,2,2,1,light);Band(11,1,2,1,light);
            Band(81,1,10,1,light);Band(81,2,5,1,light);
            Steps(.1f,"#6c1634",false,12,14,22,15,39,14,61,15,74,14,83,13,96,14);
            Steps(.13f,"#59132d",false,6,16,28,17,36,16,56,17,75,18,89,17,96,16);
            image.SetPixels32(pixels);image.Apply(false,true);
            return image;
        }

        public bool Button(Rect r,string text,int size=18,bool gold=false,Color? tint=null,string sound="click",
            Icon? icon=null,string hint=null,bool compact=false,bool selected=false,bool plain=false,Color? iconColor=null)
        {
            bool over=GUI.enabled && r.Contains(Pointer);
            if(over && hint!=null)tooltip=hint;
            bool pressed=over && GameInput.Holding;
            var box=r;
            box.y+=pressed?3:over?-2:0;
            compact|=icon.HasValue && text.Length==0;
            if(gold)text=text.ToUpperInvariant();
            Color light=Hex(gold?"#fff7c0":selected?"#ffe292":compact?"#9172ba":"#bc9de9");
            Color edge=Hex(gold?"#ffdd62":selected?"#bb8aea":compact?"#695496":"#9174c2");
            Color face=tint??Hex(gold?"#ffcd38":selected?"#8152bf":compact?"#443367":"#7655a5");
            Color low=Hex(gold?"#ffb621":selected?"#7244ad":compact?"#392a5a":"#6c4d9b");
            Color heel=Hex(gold?"#cc5618":selected?"#4e3083":compact?"#2b204a":"#382455");
            if(over) { face=Color.Lerp(face,Color.white,.12f);low=Color.Lerp(low,Color.white,.12f); }
            Silhouette(box,pressed?0:compact?3:6);
            Rect inner=Inset(box,3);
            Bevel(inner,3,heel);
            Fill(new Rect(inner.x+3,inner.y,inner.width-6,3),light);
            Fill(new Rect(inner.x,inner.y+3,3,inner.height-6),edge);
            Rect front=new Rect(inner.x+3,inner.y+3,inner.width-6,inner.height-(pressed||compact?6:9));
            Fill(front,low);
            Fill(new Rect(front.x,front.y,front.width,inner.height*.56f-3),face);
            if(!compact)GUI.DrawTexture(inner,sheen);
            float max=r.width-(icon.HasValue?size*1.8f:0)-12;
            if(text.Length>0)while(size>12 && TextWidth(text,size,!plain)>max)size--;
            Color fg=gold ? Hex("#3e1a31") : selected?Hex("#fff3ba"):Cream;
            float img=size*(text.Length==0?1.36f:icon==Icon.Play?1f:1.28f);
            float gap=text.Length==0 ? 0 : .6f*size;
            if(icon.HasValue)
            {
                float width=text.Length==0?0:TextWidth(text,size,!plain);
                Stamp(new Rect(box.center.x-(width+gap+img)*.5f,box.center.y-img*.5f-1,img,img),icon.Value,iconColor??fg);
                box.x+=img+gap;box.width-=img+gap;
            }
            if(text.Length>0)
            {
                var font=plain?regular:heavy;
                box.y+=1;
                Write(box,text,size,gold?Hex("#ffe58a"):Hex("#321940"),TextAnchor.MiddleCenter,font);
                box.y-=2;
                Write(box,text,size,fg,TextAnchor.MiddleCenter,font);
            }
            bool activated=Hit(r);
            if (activated && sound!=null)Audio?.Play(sound);
            return activated;
        }

        public bool Arrow(Rect r,Icon icon,int size=27)
        {
            float dy=r.Contains(Pointer)?-2:0;
            Stamp(new Rect(r.center.x-size/2f,r.center.y-size/2f+dy,size,size),icon,Cream);
            if(!Hit(r))return false;
            Audio?.Play("click");return true;
        }

        public bool Language(Rect box,bool english,int size)
        {
            bool change=Button(box,"",size,compact:true);
            float cx=box.center.x,cy=box.center.y-1;
            Label(new Rect(cx-2.5f*size,cy-size,1.98f*size,2*size),"RU",size,english?Pale:Gold);
            Label(new Rect(cx-.5f*size,cy-size,size,2*size),"/",size,Hex("#a38ec2"));
            Label(new Rect(cx+.48f*size,cy-size,1.98f*size,2*size),"EN",size,english?Gold:Pale);
            Fill(new Rect(cx+(english?.72f:-2.3f)*size,cy+.7f*size,1.55f*size,2),Gold);
            return change;
        }

        const int CardGrid = 8;
        internal const int CardSize = 48, CardSheet = CardGrid*CardSize;

        internal static Vector2Int CardOrigin(string id)
        {
            int index = Cards.IndexOf(id);
            return new Vector2Int(index%CardGrid,index/CardGrid)*CardSize;
        }

        public void Art(Rect r, string id)
        {
            if (Event.current.type != EventType.Repaint) return;
            var origin = CardOrigin(id);
            GUI.DrawTextureWithTexCoords(r, art,
                new Rect(origin.x/(float)CardSheet,origin.y/(float)CardSheet,1f/CardGrid,1f/CardGrid));
        }

        public void Card(Rect r, string id)
        {
            Panel(r, Hex(Cards.Get(id).color), Ink);
            Art(Inset(r, 5), id);
        }
    }
}
