using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        const float HudEm = 15.12f;

        // Shared by pointer hit tests and the visible equipment slots.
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

        // Cache instances declared in Hud.uxml once per document. Mouse and
        // multitouch both go through LocalControls, including held attacks.
        internal sealed class HudBindings
        {
            public readonly VisualElement Root;
            readonly Dictionary<string,VisualElement> nodes = new();
            public VisualElement this[string name] => nodes[name];
            public Label Text(string name) => (Label)nodes[name];
            public readonly List<(VisualElement box,VisualElement rim,VisualElement icon,Label cd,Label key)> Slots = new();
            public readonly List<(VisualElement box,Label name,VisualElement hp)> Plates = new();
            public readonly List<(VisualElement box,Label from,Label to)> Feed = new();
            public readonly List<Label> Numbers;

            public HudBindings(VisualElement root)
            {
                Root = root;
                var layer = root.Q("battle-hud");
                layer.Query<VisualElement>().ForEach(v =>
                {
                    v.pickingMode = PickingMode.Ignore;
                    v.focusable = false;
                    if (!string.IsNullOrEmpty(v.name)) nodes[v.name] = v;
                });
                nodes["battle-hud"] = layer;
                layer.Query(className:"hud-slot").ForEach(v => Slots.Add((v, v.Q("rim"), v.Q("icon"),
                    v.Q<Label>("cooldown"), v.Q<Label>("key"))));
                layer.Query(className:"hud-plate").ForEach(v => Plates.Add((v, v.Q<Label>("player-name"), v.Q("hp"))));
                layer.Query(className:"hud-feed").ForEach(v =>
                {
                    v.Q("elimination").style.backgroundImage = Icons.Menu(Icon.Skull);
                    Feed.Add((v,v.Q<Label>("attacker"),v.Q<Label>("victim")));
                });
                Numbers = layer.Query<Label>(className:"hud-number").ToList();
                this["people"].style.backgroundImage = Icons.Menu(Icon.Users);
                this["skull"].style.backgroundImage = Icons.Menu(Icon.Skull);
                BindTouchIcons(this);
            }
        }

        HudBindings hud;
        static void HudVisible(VisualElement element, bool on) =>
            element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        static void HudPlace(VisualElement element, Rect rect)
        {
            element.style.left = rect.x;
            element.style.top = rect.y;
            element.style.width = rect.width;
            element.style.height = rect.height;
        }
        static void HudMove(VisualElement element, float x, float y) =>
            element.style.translate = new Translate(Round(x),Round(y),0);
        static void HudFill(VisualElement element, double ratio) =>
            element.style.width = Length.Percent(100*Clamp01((float)ratio));

        void SyncHud(VisualElement root)
        {
            if (hud?.Root != root) hud = new HudBindings(root);
            HudVisible(hud["battle-hud"], frame != null && scores == null);
            if (frame == null || scores != null) return;
            bool mobile = ShowTouchHud;
            float em = mobile ? Min(20,W/60) : HudEm;
            hud["battle-hud"].EnableInClassList("touch",mobile);
            HudVisible(hud["playing"],!Dying);
            HudVisible(hud["defeat"],Dying);
            if (Dying)
            {
                float enter = SmoothStep(0,1,DeathProgress/.09f);
                HudVignette(Lerp(.64f,.22f,enter));
                var title = hud.Text("defeat-text");
                title.text = T("Проиграл","Defeat");
                title.style.fontSize = RoundToInt(em*Lerp(4.2f,3.55f,enter));
                HudFill(hud["defeat-time"],1-DeathProgress);
                return;
            }

            var layout = new TouchLayout(W,H);
            HudVignette(Actor.outside ? .68f : .55f*(1-(Time.unscaledTime-hurtAt)/.24f));
            WorldLabels();
            Overview(layout);
            Equipment(Actor,mobile,layout);
            SyncTouchHud(layout,mobile && Me.alive && !overlay && !leaving && popup == Popup.None && !ui.SettingsVisible);

            var countdown = hud.Text("countdown");
            bool counting = Room?.phase == "countdown" && count > 0;
            HudVisible(countdown,counting);
            if (counting)
            {
                countdown.text = count.ToString();
                countdown.style.fontSize = RoundToInt(6.4f*em*Lerp(1.3f,1,(count-(float)Remaining)/.33f));
            }
            bool aiming = (look || mobile) && Me.alive;
            var target = hud["target"];
            HudVisible(target,aiming);
            if (aiming)
            {
                var cursor = ui.ScreenToUi(AimCursor);
                HudMove(target,cursor.x-8.5f,cursor.y-8.5f);
                target.EnableInClassList("locked",locked);
            }
            float t = (Time.unscaledTime-hitAt)/.19f;
            var impact = hud["impact"];
            HudVisible(impact,t < 1);
            if (t < 1)
            {
                var center = ui.ScreenToUi(contact);
                HudMove(impact,center.x-18,center.y-18);
                float size = t < .46f ? Lerp(1.24f,1,t/.46f) : Lerp(1,.84f,(t-.46f)/.54f);
                impact.style.scale = new Scale(new Vector3(size,size,1));
                impact.style.opacity = Clamp01((1-t)/.54f);
            }
        }

        void HudVignette(float strength)
        {
            var edges = hud["danger-edges"];
            HudVisible(edges,strength > 0);
            edges.style.opacity = Clamp01(strength);
        }

        void Equipment(PlayerState player, bool mobile, TouchLayout layout)
        {
            const float width = 25.2f*.93f*HudEm;
            var hp = mobile ? layout.Health : new Rect((W-width)*.5f,H-9.51f*HudEm,width,1.85f*HudEm);
            HudPlace(hud["health-track"],hp);
            HudFill(hud["health"],player.maxHp > 0 ? player.hp/player.maxHp : 0);
            hud.Text("health-text").text = player.hp+" / "+player.maxHp+
                (player.shield > 0 ? " + "+player.shield+T(" щит"," shield") : "");
            string status = Status(player);
            HudVisible(hud["conditions"],status.Length > 0);
            hud["conditions"].style.bottom = H-hp.y+12;
            var condition = hud.Text("condition-text");
            condition.text = status;
            condition.style.maxWidth = mobile ? layout.Health.width : W-36;
            condition.EnableInClassList("outside",player.outside);

            var mouse = ui.ScreenToUi(GameInput.Position);
            var hint = hud.Text("card-tip");
            bool hovering = false;
            for (int i=0; i<hud.Slots.Count; ++i)
            {
                var slot = hud.Slots[i];
                HudVisible(slot.box,i <= player.picks.Length);
                if (i > player.picks.Length) continue;
                var tile = mobile ? layout.Tile(i) : DesktopTile(i,W,H);
                HudPlace(slot.box,tile);
                var card = Cards.Get(i == 0 ? "bolt" : player.picks[i-1]);
                if (!mobile && CanControl && UnityEngine.Cursor.visible && tile.Contains(mouse))
                {
                    hovering = true;
                    hint.text = T(card.descRu,card.descEn);
                    hint.style.left = Clamp(mouse.x-175,6,W-356);
                    hint.style.bottom = H-hp.y+12;
                }
                bool skill = i < 5;
                slot.box.EnableInClassList("engaged",mobile && skill && (touch.Cast==i || i==0 && touch.Firing));
                double cd = skill ? player.cd[i] : 0;
                slot.rim.style.backgroundColor = Hex(cd > 0 ? "#6c6084" : i == 4 ? "#ffda68" : card.color);
                slot.icon.style.backgroundImage = Icons.Card(card.id);
                HudVisible(slot.cd,cd > 0);
                if (cd > 0)
                    slot.cd.text = cd < 1 ? cd.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)
                        .Replace('.',english ? '.' : ',') : Math.Ceiling(cd).ToString();
                HudVisible(slot.key,skill && !mobile);
                if (skill && !mobile) slot.key.text = KeyLabel(i);
            }
            HudVisible(hint,hovering);
        }

        void WorldLabels()
        {
            bool Project(Vector3 point, out Vector2 position)
            {
                var v = view.WorldToScreenPoint(point);
                position = ui.ScreenToUi(v);
                return v.z > view.nearClipPlane && v.z < view.farClipPlane;
            }

            int n = 0;
            foreach (var q in frame.players)
            {
                if (!q.alive || q == Actor || !Project(WorldView.LabelPosition(q),out var pos)) continue;
                var plate = hud.Plates[n++];
                HudVisible(plate.box,true);
                HudMove(plate.box,pos.x-180,pos.y-38);
                plate.name.text = PlayerName(q);
                HudFill(plate.hp,q.maxHp > 0 ? q.hp/q.maxHp : 0);
                plate.hp.style.backgroundColor = PlayerColor(q);
            }
            for (; n<hud.Plates.Count; ++n) HudVisible(hud.Plates[n].box,false);

            n = 0;
            for (int i=numbers.Count-1; i>=0 && n<hud.Numbers.Count; --i)
            {
                var (e,start) = numbers[i];
                float t = (Time.unscaledTime-start)/.82f;
                if (!Project(WorldView.Position(e)+Vector3.up*(1.5f+2*t),out var pos)) continue;
                var label = hud.Numbers[n++];
                HudVisible(label,true);
                HudMove(label,pos.x-90,pos.y);
                bool heal = e.kind == "heal", absorbed = e.blocked>0 && e.damage == 0;
                label.style.color = Hex(heal ? "#86ff87" : absorbed ? "#7fdcff" : "#fff496");
                label.style.opacity = Clamp01(1-t*t);
                label.text = heal ? "+"+e.amount : absorbed ? T("Щит","Shield") : "−"+e.damage;
            }
            for (; n<hud.Numbers.Count; ++n) HudVisible(hud.Numbers[n],false);
        }

        void Overview(TouchLayout layout)
        {
            int blue = 0, red = 0, alive = 0;
            foreach (var q in frame.players)
            {
                if (!q.alive) continue;
                ++alive;
                if (q.team == 1) ++blue;
                if (q.team == 2) ++red;
            }
            bool teams = Me.team != 0;
            var nav = ui.NavigationBounds(true);
            float left = ShowTouchHud ? layout.Tile(5).xMax+8 : 0;
            float right = ShowTouchHud ? W-nav.x+12 : 0;
            float desired = teams ? 600 : 510;
            bool wrap = W-left-right < desired;
            var anchor = hud["overview-anchor"];
            anchor.style.top = wrap ? nav.yMax+8 : 22;
            float middle = wrap ? W*.5f : Clamp(W*.5f,left+desired*.5f,W-right-desired*.5f);
            anchor.style.left = Max(0,2*middle-W);
            anchor.style.right = Max(0,W-2*middle);
            HudVisible(hud["people"],!teams);
            HudVisible(hud["red-team"],teams);
            var survivors = hud.Text("survivors");
            survivors.EnableInClassList("blue",teams);
            survivors.text = teams ? T("Синие ","Blue ")+blue : alive+" / "+frame.players.Length;
            hud.Text("red-team").text = red+T(" Красные"," Red");
            hud["zone-icon"].style.backgroundImage = Icons.Menu(frame.time<90 ? Icon.Timer : Icon.Flame);
            hud.Text("zone-time").text = frame.time<90 ? T("До сужения ", "Shrinks in ")+Timer(90-frame.time)
                : T("Круг сужается","Shrinking");
            hud.Text("kills").text = Me.kills.ToString();
            var watching = hud.Text("watching");
            HudVisible(watching,!Me.alive);
            if (!Me.alive) watching.text = T("Вы выбыли · Наблюдаете за ", "Eliminated · Watching ")+PlayerName(Actor);

            hud["kill-feed"].style.top = Max(77,nav.yMax+10)+(wrap ? 70 : 0);
            int visible = ShowTouchHud ? Min(feed.Count,2) : feed.Count;
            for (int i=0; i<hud.Feed.Count; ++i)
            {
                var row = hud.Feed[i];
                HudVisible(row.box,i<visible);
                if (i >= visible) continue;
                var e = feed[feed.Count-1-i].death;
                row.from.text = PlayerName(Array.Find(frame.players,q=>q.id == e.owner));
                row.to.text = PlayerName(Array.Find(frame.players,q=>q.id == e.target));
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
