using System;
using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        // Logical UI units shared by the HUD, its hit targets and tooltips.
        const float HudEm = 15.12f;

        static Rect DesktopTile(int i, float width, float height)
        {
            const float em = HudEm;
            const float size = 4.15f*em;
            float edge = width<=1080 ? 1.15f : 1.55f;
            float x = i<5
                ? width*.5f+(-12.6f+i*5.15f+(i==4 ? .45f : 0))*em
                : width-(edge+4.15f+(7-i)*5.15f)*em;
            return new Rect(x,height-6.7f*em,size,size);
        }

        static Rect Shift(Rect r,float x,float y) => new Rect(r.x+x,r.y+y,r.width,r.height);

        void Hud()
        {
            if (frame == null) return;
            bool mobile = ShowTouchHud;
            float w = W, h = H, em = mobile ? Min(20,w/60) : HudEm;
            var layout = new TouchLayout(w,h);
            if (Dying)
            {
                Defeat(w,h,em,DeathProgress);
                return;
            }
            var player = Actor;
            if (player.outside || Time.unscaledTime-hurtAt < .24f)
                Vignette(w,h,player.outside ? .68f : .55f*(1-(Time.unscaledTime-hurtAt)/.24f));
            WorldLabels(w,Max(14,em));
            Overview(w,em,layout);
            KillFeed(w,em);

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
            if ((look || mobile) && Me.alive)
            {
                var cursor = ui.ScreenToUi(AimCursor);
                Target(cursor.x,cursor.y);
            }
            float impact = (Time.unscaledTime-hitAt)/.19f;
            if (impact < 1) Contact(ui.ScreenToUi(contact),impact);
            string danger = Status(player);
            if (danger.Length > 0)
            {
                float font = 1.12f*em;
                float textWidth = ui.TextWidth(danger,RoundToInt(font),false);
                float width = Min(mobile ? layout.Health.width : w-2*em,textWidth+1.44f*font);
                float height = textWidth > width ? 3.4f*font : 1.96f*font;
                float bottom = mobile ? layout.Health.y-12 : h-11.2f*font;
                var rect = new Rect((w-width)*.5f,bottom-height,width,height);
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
            Equipment(player,w,h,em,mobile,layout);
            if (mobile && Me.alive && !overlay && !leaving && popup==Popup.None && !ui.SettingsVisible)
                ShowTouchControls(layout);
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
            var saved = GUI.matrix;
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
                GUI.matrix = saved;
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

        void Equipment(PlayerState player,float w,float h,float em,bool mobile,TouchLayout layout)
        {
            float y = DesktopTile(0,w,h).y;
            float width = 25.2f*.93f*em;
            var hp = mobile ? layout.Health : new Rect((w-width)*.5f,y-2.81f*em,width,1.85f*em);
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

            for (int i=0; i<8; ++i)
            {
                bool skill = i < 5;
                var tile = mobile ? layout.Tile(i) : DesktopTile(i,w,h);
                var card = Cards.Get(i == 0 ? "bolt" : player.picks[i-1]);
                if (!mobile && Cursor.visible)
                    ui.Hint(tile,T(card.descRu,card.descEn),above:hp.y);
                if (mobile && skill && (touch.Cast==i || (i==0 && touch.Firing)))
                    ui.Bevel(new Rect(tile.x-4,tile.y-4,tile.width+8,tile.height+11),7,Gold);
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
                if (skill && !mobile)
                {
                    float font = Clamp(.84f*em,12,16);
                    string key = KeyLabel(i);
                    float keyWidth = Max(2.08f*font,ui.TextWidth(key,RoundToInt(font),false)+12);
                    float keyHeight = 1.6f*font+4;
                    ui.Keycap(new Rect(tile.center.x-keyWidth*.5f,tile.yMax-.46f*keyHeight,keyWidth,keyHeight),key,RoundToInt(font));
                }
            }
        }

        void WorldLabels(float w,float em)
        {
            Vector3 Project(Vector3 point)
            {
                var v = view.WorldToScreenPoint(point);
                var pos = ui.ScreenToUi(v);
                return new Vector3(pos.x,pos.y,v.z);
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

        void Overview(float w,float em,TouchLayout layout)
        {
            int blue = 0, red = 0, alive = 0;
            foreach (var q in frame.players)
            {
                if (!q.alive) continue;
                ++alive;
                if (q.team == 1) ++blue;
                if (q.team == 2) ++red;
            }
            bool teams = Me.team != 0, small = w<=1080, narrow = w<=1000;
            float size = em;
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
            if (ShowTouchHud)
            {
                var nav = ui.NavigationBounds(true);
                panel.x = Min(panel.x,nav.x-12-width);
                if (panel.x < layout.Tile(5).xMax+8)
                {
                    panel.x = (w-width)*.5f;
                    panel.y = nav.yMax+8;
                }
            }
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

        void KillFeed(float w,float em)
        {
            int count = ShowTouchHud ? Min(feed.Count,2) : feed.Count;
            float top = ShowTouchHud ? Max(5.1f*em,ui.NavigationBounds(true).yMax+10) : 5.1f*em;
            for (int i=0; i<count; ++i)
            {
                var e = feed[feed.Count-1-i].death;
                string from = PlayerName(Array.Find(frame.players,q=>q.id == e.owner));
                string target = PlayerName(Array.Find(frame.players,q=>q.id == e.target));
                float size = Max(14,.97f*em);
                float first = ui.TextWidth(from,RoundToInt(size),false), last = ui.TextWidth(target,RoundToInt(size),false);
                float width = first+last+16+2.52f*size;
                var row = new Rect(w-1.6f*em-width,top+i*(2.3f*size+.4f*em),width,2.3f*size);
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

    }
}
