using System;
using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        // The combat overlay and aiming ray use the same physical screen pixels.
        static float HudSize(float width, float height) => width <= 1080
            ? Clamp(.0142f*width,12,Max(14,.0205f*height))
            : Clamp(Min(.0125f*width,.021f*height),14,20);

        static Rect SpellTile(int i, float width, float height, bool touch)
        {
            float em = HudSize(width,height);
            float x = width*.5f+(-12.6f+i*5.15f+(i == 4 ? .45f : 0))*em;
            return new Rect(x,height-(touch ? 6.15f : 6.7f)*em,4.15f*em,4.15f*em);
        }

        static Rect Shift(Rect r,float x,float y) => new Rect(r.x+x,r.y+y,r.width,r.height);

        void Hud()
        {
            if (frame == null) return;
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            float w = Screen.width, h = Screen.height, em = HudSize(w,h);
            if (Dying)
            {
                Defeat(w,h,em,DeathProgress);
                GUI.matrix = saved;
                return;
            }
            var player = Actor;
            if (player.outside || Time.unscaledTime-hurtAt < .24f)
                Vignette(w,h,player.outside ? .68f : .55f*(1-(Time.unscaledTime-hurtAt)/.24f));
            WorldLabels(w,h,Max(14,em));
            Overview(w,em);
            Radar(em);
            Notices(w,em);

            if (Room.phase == "countdown" && count > 0)
            {
                float font = 6.4f*em;
                float scale = Lerp(1.3f,1,(count-(float)Remaining)/.33f);
                var rect = new Rect(0,h*.27f-.65f*font*(scale-1),w,1.3f*font*scale);
                string digits = count.ToString();
                int size = RoundToInt(font*scale);
                ui.Label(Shift(rect,0,8*scale),digits,size,Hex("#371638"));
                ui.Label(Shift(rect,0,4*scale),digits,size,Hex("#d76124"));
                ui.Label(rect,digits,size,Hex("#ffda46"));
            }
            if (look && Me.alive) Target(w*.5f,h*.41f);
            float impact = (Time.unscaledTime-hitAt)/.19f;
            if (impact < 1) Contact(new Vector2(contact.x,h-contact.y),impact);
            string danger = Status(player);
            if (danger.Length > 0)
            {
                float font = 1.12f*em;
                float textWidth = ui.TextWidth(danger,RoundToInt(font),false);
                float width = Min(w-2*em,textWidth+1.44f*font);
                float height = textWidth > width ? 3.4f*font : 1.96f*font;
                var rect = new Rect((w-width)*.5f,h-11.2f*font-height,width,height);
                ui.Bevel(rect,3,Hex(player.outside ? "#bd343aea" : "#2c173dc9"));
                HudText(rect,danger,font,Hex("#ffeab3"));
            }
            if (!Me.alive)
            {
                string text = T("Вы выбыли · Наблюдаете за ", "Eliminated · Watching ") + PlayerName(player);
                float font = .94f*em;
                float width = ui.TextWidth(text,RoundToInt(font),false)+1.8f*font;
                var rect = new Rect((w-width)*.5f,5.7f*font,width,2.4f*font);
                ui.Bevel(rect,3,Hex("#140b31ad"));
                HudText(rect,text,font,Cream);
            }
            bool touch = ShowTouchHud;
            Equipment(player,w,h,em,touch);
            if (touch) ShowTouchControls(w,h);
            GUI.matrix = saved;
        }

        void Defeat(float w,float h,float em,float progress)
        {
            float enter = SmoothStep(0,1,progress/.09f);
            Vignette(w,h,Lerp(.64f,.22f,enter));
            string text = T("Проиграл","Defeat");
            int font = RoundToInt(em*Lerp(4.2f,3.55f,enter));
            var title = new Rect(0,h*.19f-font*.75f,w,font*1.5f);
            ui.Label(Shift(title,0,em*.46f),text,font,Ink);
            ui.Label(Shift(title,0,em*.23f),text,font,Hex("#a43446"));
            ui.Label(title,text,font,Hex("#ffe2aa"));
            var bar = new Rect(w*.5f-7*em,title.yMax+em*.45f,14*em,.62f*em);
            ui.Bevel(bar,3,Ink);
            ui.Fill(new Rect(bar.x+2,bar.y+2,(bar.width-4)*(1-progress),bar.height-4),Gold);
        }

        void HudPanel(Rect box,Color rim,Color body,float edge=2)
        {
            // Draw the border strips separately to retain the scene behind translucent panels.
            ui.Fill(new Rect(box.x+6,box.y,box.width-12,edge),rim);
            ui.Fill(new Rect(box.x+6,box.yMax-edge,box.width-12,edge),rim);
            ui.Fill(new Rect(box.x,box.y+6,edge,box.height-12),rim);
            ui.Fill(new Rect(box.xMax-edge,box.y+6,edge,box.height-12),rim);
            ui.Bevel(new Rect(box.x+edge,box.y+edge,box.width-2*edge,box.height-2*edge),6-edge,body);
            ui.Fill(new Rect(box.x+3,box.y+3,3,3),body);
            ui.Fill(new Rect(box.xMax-6,box.y+3,3,3),body);
            ui.Fill(new Rect(box.x+3,box.yMax-6,3,3),body);
            ui.Fill(new Rect(box.xMax-6,box.yMax-6,3,3),body);
        }

        void Vignette(float w, float h, float strength)
        {
            float step = Min(w,h)*.24f/24;
            for (int i=0; i<24; ++i)
            {
                float edge = i*step;
                Color c = Hex("#ff371d");
                c.a = strength*Pow(1-i/24f,2);
                ui.Frame(new Rect(edge,edge,w-2*edge,h-2*edge),c,step);
            }
        }

        void Target(float x,float y)
        {
            var box = new Rect(Round(x-8.5f),Round(y-8.5f),17,17);
            Color border = Hex(locked ? "#ff5049" : "#fffdf6");
            if (locked) ui.Bevel(box,3,Hex("#ff63575c"));
            ui.Fill(new Rect(box.x+3,box.y,11,2),border);
            ui.Fill(new Rect(box.x+3,box.y+15,11,2),border);
            ui.Fill(new Rect(box.x,box.y+3,2,11),border);
            ui.Fill(new Rect(box.x+15,box.y+3,2,11),border);
            ui.Frame(new Rect(box.x+2,box.y+2,13,13),Hex("#19063388"),1);
            ui.Fill(new Rect(box.x+7,box.y+8,3,3),Hex("#100a30"));
            ui.Fill(new Rect(box.x+7,box.y+7,3,3),Color.white);
        }

        void Contact(Vector2 center,float progress)
        {
            float scale = progress < .46f ? Lerp(1.24f,1,progress/.46f) : Lerp(1,.84f,(progress-.46f)/.54f);
            for (int i=1; i>=0; --i)
            {
                var c = Hex(i == 1 ? "#361c3d" : "#ffe966");
                c.a = Clamp01((1-progress)/.54f);
                Vector2 pos = center+Vector2.up*(2*i);
                GUIUtility.RotateAroundPivot(45,pos);
                for (int side=0; side<2; ++side)
                {
                    float d = (side == 0 ? -18 : 10.44f)*scale;
                    ui.Fill(new Rect(pos.x+d,pos.y-scale,7.56f*scale,2*scale),c);
                    ui.Fill(new Rect(pos.x-scale,pos.y+d,2*scale,7.56f*scale),c);
                }
                GUI.matrix = Matrix4x4.identity;
            }
        }

        void HudText(Rect rect,string text,float size,Color color,bool bold=false)
        {
            int font = RoundToInt(size);
            if (!bold) rect.y -= 1;
            Color shadow = Hex("#201334");
            shadow.a = color.a;
            if (bold)
            {
                ui.Label(Shift(rect,0,2),text,font,shadow);
                ui.Label(rect,text,font,color);
            }
            else
            {
                ui.Plain(Shift(rect,0,2),text,font,shadow);
                ui.Plain(rect,text,font,color);
            }
        }

        void Outline(Rect rect,string text,float size,Color shadeColor,bool name)
        {
            int font = RoundToInt(size);
            rect.y -= 1;
            ui.Plain(Shift(rect,0,2),text,font,shadeColor);
            ui.Plain(Shift(rect,-1,0),text,font,shadeColor);
            ui.Plain(Shift(rect,1,0),text,font,shadeColor);
            if (name) ui.Plain(Shift(rect,0,-1),text,font,shadeColor);
            ui.Plain(rect,text,font);
        }

        void Equipment(PlayerState player,float w,float h,float em,bool touch)
        {
            float y = SpellTile(0,w,h,touch).y;
            float width = 25.2f*.93f*em;
            var hp = new Rect((w-width)*.5f,y-2.81f*em,width,1.85f*em);
            ui.Bevel(hp,3,Hex("#221336"));
            var fill = new Rect(hp.x+3,hp.y+3,hp.width-6,hp.height-6);
            ui.Fill(fill,Hex("#2c1c44"));
            fill.width *= Clamp01((float)(player.hp/player.maxHp));
            ui.Fill(fill,Hex("#239c60"));
            float height = fill.height;
            fill.height = .76f*height; ui.Fill(fill,Hex("#44c36c"));
            fill.height = .42f*height; ui.Fill(fill,Hex("#75e278"));
            fill.height = .16f*height; ui.Fill(fill,Hex("#c0ff99"));
            string health = player.hp+" / "+player.maxHp+(player.shield > 0 ? " + "+player.shield+T(" щит"," shield") : "");
            Outline(hp,health,Max(14,em),Hex("#092729"),false);

            float edge = touch ? 1.6f : w <= 1080 ? 1.15f : 1.55f;
            float scale = Scale;
            for (int i=0; i<8; ++i)
            {
                bool skill = i < 5;
                var tile = skill ? SpellTile(i,w,h,touch) :
                    new Rect(w-(edge+4.15f+(7-i)*5.15f)*em,y,4.15f*em,4.15f*em);
                var card = Cards.Get(i == 0 ? "bolt" : player.picks[i-1]);
                // HUD tiles use screen pixels, while tooltips use menu coordinates.
                if (!touch && Cursor.visible)
                    ui.Hint(new Rect(tile.position/scale,tile.size/scale),T(card.descRu,card.descEn),above:hp.y/scale);
                double cd = skill ? player.cd[i] : 0;
                Color color = Hex(card.color);
                bool ult = i == 4;
                Color ink = ult ? Hex("#6b361e") : Ink;
                ui.Bevel(new Rect(tile.x,tile.y,tile.width,tile.height+3),6,ink);
                ui.Fill(new Rect(tile.x+3,tile.y+3,tile.width-6,tile.height-3),ink);
                var inside = new Rect(tile.x+3,tile.y+3,tile.width-6,tile.height-6);
                ui.Bevel(inside,3,cd>0 ? Hex("#6c6084") : ult ? Hex("#ffda68") : color);
                var face = new Rect(inside.x+2,inside.y+2,inside.width-4,inside.height-4);
                ui.Fill(face,Hex("#221535"));
                face.yMax = inside.y+.84f*inside.height; ui.Fill(face,Hex("#291d42"));
                face.yMax = inside.y+.52f*inside.height; ui.Fill(face,Hex("#35234d"));
                face.yMax = inside.y+.14f*inside.height;
                ui.Fill(face,ult ? Hex("#ab5e31") : Color.Lerp(Hex("#2d2046"),color,.2f));
                ui.Fill(new Rect(face.x,face.y,face.width,3),Hex("#140b2e99"));
                ui.Art(new Rect(tile.x+.095f*tile.width,tile.y+.071f*tile.height,.81f*tile.width,.81f*tile.height),card.id);
                if (cd > 0)
                {
                    ui.Bevel(inside,3,Hex("#19102dbb"));
                    string time = cd < 1 ? cd.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)
                        .Replace('.',english ? '.' : ',') : Math.Ceiling(cd).ToString();
                    HudText(inside,time,1.48f*em,Color.white,true);
                }
                if (skill && !touch)
                {
                    float font = Clamp(.84f*em,12,16);
                    string key = KeyLabel(i);
                    float keyWidth = Max(2.08f*font,ui.TextWidth(key,RoundToInt(font),false)+12);
                    float keyHeight = 1.6f*font+4;
                    ui.Keycap(new Rect(tile.center.x-keyWidth*.5f,tile.yMax-.46f*keyHeight,keyWidth,keyHeight),key,RoundToInt(font));
                }
            }
        }

        void WorldLabels(float w,float h,float em)
        {
            Vector3 Project(Vector3 point)
            {
                var v = view.WorldToViewportPoint(point);
                return new Vector3(v.x*w,(1-v.y)*h,v.z);
            }
            foreach (var q in frame.players)
            {
                if (!q.alive || q == Actor) continue;
                var head = Project(WorldView.LabelPosition(q));
                if (head.z <= view.nearClipPlane || head.z >= view.farClipPlane) continue;
                string name = PlayerName(q);
                Outline(new Rect(head.x-w*.5f,head.y-2.04f*em,w,1.3f*em),name,em,Hex("#150c32"),true);
                var hp = new Rect(head.x-2.55f*em,head.y-.54f*em,5.1f*em,.54f*em);
                Color edge = Hex("#291934");
                ui.Frame(hp,edge,1);
                ui.Fill(new Rect(hp.x,hp.yMax,hp.width,1),edge);
                var fill = new Rect(hp.x+1,hp.y+1,hp.width-2,hp.height-2);
                ui.Fill(fill,Hex("#1b112cc7"));
                fill.width *= Clamp01((float)(q.hp/q.maxHp));
                ui.Fill(fill,PlayerColor(q));
                fill.height = 2;
                ui.Fill(fill,new Color(1,1,1,.267f));
            }
            foreach (var (e,start) in numbers)
            {
                float t = (Time.unscaledTime-start)/.82f;
                var v = Project(WorldView.Position(e)+Vector3.up*(1.5f+2*t));
                if (v.z <= view.nearClipPlane || v.z >= view.farClipPlane) continue;
                bool heal = e.kind == "heal", absorbed = e.blocked>0 && e.damage == 0;
                Color color = Hex(heal ? "#86ff87" : absorbed ? "#7fdcff" : "#fff496");
                color.a = Clamp01(1-t*t);
                string text = heal ? "+"+e.amount : absorbed ? T("Щит","Shield") : "−"+e.damage;
                HudText(new Rect(v.x-90,v.y,180,1.625f*em),text,1.25f*em,color,true);
            }
        }

        void Overview(float w,float em)
        {
            int blue = 0, red = 0, alive = 0;
            foreach (var q in frame.players)
            {
                if (!q.alive) continue;
                ++alive;
                if (q.team == 1) ++blue;
                if (q.team == 2) ++red;
            }
            bool teams = Me.team != 0, small = w<=960 || Screen.height<=680, narrow = w<=900;
            float size = small ? 13 : Max(14,em);
            int font = RoundToInt(size);
            string left = teams ? T("Синие ","Blue ")+blue : alive+" / "+frame.players.Length;
            string right = red+T(" Красные"," Red");
            string until = frame.time<90 ? T("До сужения ", "Shrinks in ")+Timer(90-frame.time) :
                T("Круг сужается","Shrinking");
            string kills = Me.kills.ToString();
            float pad = (narrow && teams ? .65f : small ? .92f : 1.24f)*size;
            float gap = (narrow && teams ? .52f : small ? .7f : 1)*size;
            float zonePad = (narrow ? .56f : small ? .72f : 1.13f)*size+2;
            float textOffset = 18+.56f*size;
            float leftWidth = ui.TextWidth(left,font,teams);
            float teamWidth = (narrow ? 1.05f : 1.45f)*size;
            float group = leftWidth+(teams ? teamWidth+ui.TextWidth(right,font) : textOffset);
            float zone = 2*zonePad+textOffset+ui.TextWidth(until,font,false);
            float frags = textOffset+ui.TextWidth(kills,font,false);
            float width = 2*pad+group+2*gap+zone+frags;
            var panel = new Rect((w-width)*.5f-(narrow && teams ? 40 : 0),1.45f*size,width,(small ? 2.88f : 3.1f)*size);
            HudPanel(panel,Hex("#9074aa"),Hex("#211532ec"));
            ui.Fill(new Rect(panel.x+6,panel.yMax-5,panel.width-12,3),Hex("#160f29"));
            float mid = panel.center.y;
            Rect Line(float x,float length) => new Rect(x,mid-.65f*size,length,1.3f*size);
            void Stat(float x,float length,Icon icon,string text,Color color)
            {
                ui.Stamp(new Rect(x,mid-9,18,18),icon,color);
                HudText(Line(x+textOffset,length-textOffset),text,size,color);
            }
            float x = panel.x+pad;
            if (teams)
            {
                HudText(Line(x,leftWidth),left,size,Hex("#6de3ff"),true);
                HudText(Line(x+leftWidth+teamWidth,group-leftWidth-teamWidth),right,size,Hex("#ff7495"),true);
            }
            else Stat(x,group,Icon.Users,left,Cream);
            x += group+gap;
            ui.Fill(Line(x,2),Hex("#bca9ea66"));
            ui.Fill(Line(x+zone-2,2),Hex("#bca9ea66"));
            Stat(x+zonePad,zone-2*zonePad,frame.time<90 ? Icon.Timer : Icon.Flame,until,Hex("#ffdd6e"));
            Stat(x+zone+gap,frags,Icon.Skull,kills,Cream);
        }

        void Notices(float w,float em)
        {
            if (online != null && online.PeerTotal>0)
            {
                bool direct = online.PeerCount>0;
                string label = RelayPlay.Enabled ? "Unity Relay" : direct ? T("Ускорено","Fast relay")+(online.PeerTotal>1 ?
                    " "+online.PeerCount+"/"+online.PeerTotal : "") : T("Обычный режим","Standard");
                if (!RelayPlay.Enabled && online.Rtt>0) label += " · "+online.Rtt+T(" мс"," ms");
                float size = ui.TextWidth(label,RoundToInt(em),false);
                var rect = new Rect(1.55f*em,10.65f*em,size+2.27f*em,2*em);
                ui.Bevel(rect,3,Hex("#1a1038d9"));
                var dot = new Rect(rect.x+.62f*em,rect.center.y-.275f*em,.55f*em,.55f*em);
                if (direct) ui.Fill(Shift(dot,0,2),Hex("#195748"));
                ui.Fill(dot,direct ? Hex("#75f5c5") : Hex("#ffcf52"));
                HudText(new Rect(rect.x+1.65f*em,rect.y,size,rect.height),label,em,Hex("#eee9ff"));
            }
            for (int i=0; i<feed.Count; ++i)
            {
                var e = feed[feed.Count-1-i].death;
                string from = PlayerName(Array.Find(frame.players,q=>q.id == e.owner));
                string target = PlayerName(Array.Find(frame.players,q=>q.id == e.target));
                float size = Max(14,.97f*em);
                float first = ui.TextWidth(from,RoundToInt(size),false), last = ui.TextWidth(target,RoundToInt(size),false);
                float width = first+last+16+2.52f*size;
                var row = new Rect(w-1.6f*em-width,5.1f*em+i*(2.3f*size+.4f*em),width,2.3f*size);
                ui.Bevel(row,3,Hex("#251442bf"));
                HudText(new Rect(row.x+.7f*size,row.y,first,row.height),from,size,Cream);
                ui.Stamp(new Rect(row.x+1.26f*size+first,row.center.y-8,16,16),Icon.Skull,Hex("#ffb984"));
                HudText(new Rect(row.xMax-.7f*size-last,row.y,last,row.height),target,size,Cream);
            }
        }

        string Status(PlayerState p)
        {
            if (p.outside) return T("Вернитесь в безопасную зону!", "Get back to the safe zone!");
            string label = "";
            void Add(string status) => label += (label.Length == 0 ? "" : " · ")+status;
            if (p.stun) Add(T("Оглушение","Stunned"));
            if (p.frozen) Add(T("Заморозка","Frozen"));
            if (p.poisoned) Add(T("Отравление","Poisoned"));
            if (p.root) Add(T("Обездвиживание","Rooted"));
            if (p.silence) Add(T("Молчание","Silenced"));
            if (p.disarmed) Add(T("Обезоруживание","Disarmed"));
            if (p.pulled) Add(T("Притяжение","Pulled"));
            if (p.rage) Add(T("Берсерк","Berserk"));
            if (p.reflect) Add(T("Отражение","Reflecting"));
            if (p.phase) Add(T("Неуязвимость","Invulnerable"));
            if (p.ice) Add(T("Скользко!","Slippery!"));
            if (p.haste) Add(T("Ускорение","Haste"));
            return label;
        }

        void TextOnShade(Rect r, string text, Color color)
        {
            ui.Fill(r,shade);
            ui.Label(r,text,15,color);
        }

        // Match the 80x80 pixel canvas while retaining the arena's original
        // 300-unit projection. Rasterizing here keeps each minimap to one draw.
        const int RadarSize = 80;
        const float MapStep = 300f/RadarSize;
        const float MapScale = 5.34f;
        readonly Color32[] radarPixels = new Color32[RadarSize*RadarSize];
        Texture2D radar;

        void Radar(float em)
        {
            if (!radar) radar = new Texture2D(RadarSize,RadarSize,TextureFormat.RGBA32,false)
                { name = "Combat radar", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            float c = Cos(yaw), s = Sin(yaw);
            float radius = MapScale*(float)frame.radius;
            bool islands = frame.map == "isles", ruins = frame.map == "ruins";
            Color floor = Hex(islands ? "#271f48" : "#594c90"), outline = Hex("#ffda65");
            Color pillar = Hex("#b9afd0"), land = Hex("#527b73"), bridge = Hex("#cfa77d");
            for (int y=0; y<RadarSize; ++y)
            for (int x=0; x<RadarSize; ++x)
            {
                int index = (RadarSize-1-y)*RadarSize+x;
                float a = (x+.5f)*MapStep-150, b = (y+.5f)*MapStep-150;
                float d = Sqrt(a*a+b*b)-radius;
                if (d>=2+.5f*MapStep) { radarPixels[index] = default; continue; }
                Color pixel = Color.Lerp(floor,outline,.5f+(d+2)/MapStep);
                pixel.a = Clamp01(.5f+(2-d)/MapStep);
                if (d<0 && (islands || ruins))
                {
                    float u = (a*c-b*s)/MapScale, v = (b*c+a*s)/MapScale;
                    if (islands)
                    {
                        float major = Max(Abs(u),Abs(v)), minor = Min(Abs(u),Abs(v));
                        if (minor<2 && major<16) pixel = bridge;
                        float dist = Min(Sqrt(u*u+v*v)-12,Sqrt((major-19.5f)*(major-19.5f)+minor*minor)-4.5f);
                        if (dist<0) pixel = land;
                        pixel = Color.Lerp(pixel,outline,.5f+(1-Abs(dist)*MapScale)/MapStep);
                    }
                    else
                    {
                        foreach (var wall in Maps.pillars)
                            if (Abs(u-(float)wall.x)<wall.r && Abs(v-(float)wall.z)<wall.r) { pixel = pillar; break; }
                    }
                }
                radarPixels[index] = pixel;
            }
            Color edge = Hex("#221744");
            foreach (var p in frame.players)
            {
                if (!p.alive) continue;
                var pos = Vector2.ClampMagnitude(new Vector2((float)p.x,(float)p.z)*MapScale,138);
                float rx = 150+pos.x*c+pos.y*s, ry = 150+pos.y*c-pos.x*s;
                bool actor = p == Actor;
                Color ink = actor ? Color.white : PlayerColor(p);
                int r = actor ? 6 : 4;
                int cx = FloorToInt(rx/MapStep), cy = FloorToInt(ry/MapStep);
                for (int y=Max(0,cy-r); y<=Min(RadarSize-1,cy+r); ++y)
                for (int x=Max(0,cx-r); x<=Min(RadarSize-1,cx+r); ++x)
                {
                    float dx = Abs((x+.5f)*MapStep-rx), dy = (y+.5f)*MapStep-ry;
                    float dist = actor ? Max((30*dx-13*(dy+18))/32.7f,(13*(dy-7)-5*dx)/13.93f)
                        : Sqrt(dx*dx+dy*dy)-9;
                    int index = (RadarSize-1-y)*RadarSize+x;
                    Color dot = Color.Lerp(ink,edge,.5f+(dist+1)/MapStep);
                    radarPixels[index] = Color.Lerp(radarPixels[index],dot,.5f+(1-dist)/MapStep);
                }
            }
            radar.SetPixels32(radarPixels);
            radar.Apply(false);
            var box = new Rect(1.55f*em,1.55f*em,8.6f*em,8.6f*em);
            HudPanel(box,Hex("#1c102d"),Color.clear,3);
            ui.Frame(new Rect(box.x+3,box.y+3,box.width-6,box.height-6),Hex("#9274b5"));
            ui.Fill(new Rect(box.x+5,box.y+5,box.width-10,box.height-10),Hex("#241937de"));
            GUI.DrawTexture(box,radar);
        }
    }
}
