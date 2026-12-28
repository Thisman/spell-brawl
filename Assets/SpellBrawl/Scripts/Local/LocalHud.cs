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
        // Cache instances declared in Hud.uxml once per document. Mouse and
        // multitouch both go through LocalControls, including held attacks.
        internal sealed partial class HudBindings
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
                // Keep gameplay IDs stable if a slot is moved in UI Builder.
                foreach (string id in new[] { "attack","spell-one","spell-two","spell-three","ultimate",
                                              "item-one","item-two","item-three" })
                {
                    var v = this[id];
                    Slots.Add((v, v.Q("rim"), v.Q("icon"), v.Q<Label>("cooldown"), v.Q<Label>("key")));
                }
                layer.Query(className:"hud-plate").ForEach(v => Plates.Add((v, v.Q<Label>("player-name"), v.Q("hp"))));
                layer.Query(className:"hud-feed").ForEach(v =>
                    Feed.Add((v,v.Q<Label>("attacker"),v.Q<Label>("victim"))));
                Numbers = layer.Query<Label>(className:"hud-number").ToList();
            }
        }

        HudBindings hud;
        static void HudVisible(VisualElement element, bool on) =>
            element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        static void HudMove(VisualElement element, Vector2 position) =>
            element.style.translate = new Translate(Round(position.x),Round(position.y),0);
        static void HudZoom(VisualElement element, float factor) =>
            element.style.scale = new Scale(new Vector3(factor,factor,1));
        static void HudFill(VisualElement element, double ratio) =>
            element.style.width = Length.Percent(100*Clamp01((float)ratio));

        void SyncHud(VisualElement root)
        {
            if (hud?.Root != root) hud = new HudBindings(root);
            HudVisible(hud["battle-hud"], frame != null && scores == null);
            if (frame == null || scores != null) return;
            bool mobile = ShowTouchHud;
            HudVisible(hud["playing"],!Dying);
            HudVisible(hud["defeat"],Dying);
            if (Dying)
            {
                float enter = SmoothStep(0,1,DeathProgress/.09f);
                HudVignette(Lerp(.64f,.22f,enter));
                var title = hud.Text("defeat-text");
                title.text = T("Проиграл","Defeat");
                HudZoom(title,Lerp(1.18f,1,enter));
                HudFill(hud["defeat-time"],1-DeathProgress);
                return;
            }

            HudVignette(Actor.outside ? .68f : .55f*(1-(Time.unscaledTime-hurtAt)/.24f));
            WorldLabels();
            Overview();
            Equipment(Actor,mobile);
            SyncTouchHud(mobile && Me.alive && !overlay && !leaving && popup == Popup.None && !ui.SettingsVisible);

            var countdown = hud.Text("countdown");
            bool counting = Room?.phase == "countdown" && count > 0;
            HudVisible(countdown,counting);
            if (counting)
            {
                countdown.text = count.ToString();
                HudZoom(countdown,Lerp(1.3f,1,(count-(float)Remaining)/.33f));
            }
            bool aiming = (look || mobile) && Me.alive;
            var target = hud["target"];
            HudVisible(target,aiming);
            if (aiming)
            {
                HudMove(target,ui.ScreenToUi(AimCursor));
                target.EnableInClassList("locked",locked);
            }
            float t = (Time.unscaledTime-hitAt)/.19f;
            var impact = hud["impact"];
            HudVisible(impact,t < 1);
            if (t < 1)
            {
                HudMove(impact,ui.ScreenToUi(contact));
                float size = t < .46f ? Lerp(1.24f,1,t/.46f) : Lerp(1,.84f,(t-.46f)/.54f);
                HudZoom(impact,size);
                impact.style.opacity = Clamp01((1-t)/.54f);
            }
        }

        void HudVignette(float strength)
        {
            var edges = hud["danger-edges"];
            HudVisible(edges,strength > 0);
            edges.style.opacity = Clamp01(strength);
        }

        void Equipment(PlayerState player, bool mobile)
        {
            HudFill(hud["health"],player.maxHp > 0 ? player.hp/player.maxHp : 0);
            hud.Text("health-text").text = player.hp+" / "+player.maxHp+
                (player.shield > 0 ? " + "+player.shield+T(" щит"," shield") : "");
            string status = Status(player);
            HudVisible(hud["conditions"],status.Length > 0);
            var condition = hud.Text("condition-text");
            condition.text = status;
            condition.EnableInClassList("outside",player.outside);

            var mouse = ui.ScreenToUi(GameInput.Position);
            var hint = hud.Text("card-tip");
            bool hovering = false;
            for (int i=0; i<hud.Slots.Count; ++i)
            {
                var slot = hud.Slots[i];
                HudVisible(slot.box,i <= player.picks.Length);
                if (i > player.picks.Length) continue;
                var card = Cards.Get(i == 0 ? "bolt" : player.picks[i-1]);
                if (!mobile && CanControl && UnityEngine.Cursor.visible && hud.Bounds(slot.box).Contains(mouse))
                {
                    hovering = true;
                    hint.text = T(card.descRu,card.descEn);
                    float width = hint.resolvedStyle.width;
                    HudMove(hint,new Vector2(Clamp(mouse.x-width/2,0,W-width),0));
                }
                bool skill = i < 5;
                slot.box.EnableInClassList("engaged",mobile && skill && (touch.Cast==i || i==0 && touch.Firing));
                double cd = skill ? player.cd[i] : 0;
                slot.box.EnableInClassList("recharging",cd>0);
                slot.rim.style.backgroundColor = cd > 0 || i == 4 ? new StyleColor(StyleKeyword.Null) : Hex(card.color);
                slot.icon.style.backgroundImage = Icons.Card(card.id);
                HudVisible(slot.cd,cd > 0);
                if (cd > 0)
                    slot.cd.text = cd < 1 ? cd.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)
                        .Replace('.',english ? '.' : ',') : Math.Ceiling(cd).ToString();
                if (skill) slot.key.text = KeyLabel(i);
            }
            hint.style.visibility = hovering ? Visibility.Visible : Visibility.Hidden;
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
                HudMove(plate.box,pos);
                plate.name.text = PlayerName(q);
                HudFill(plate.hp,q.maxHp > 0 ? q.hp/q.maxHp : 0);
                plate.hp.EnableInClassList("team-blue",q.team==1);
                plate.hp.EnableInClassList("team-red",q.team==2);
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
                HudMove(label,pos);
                bool heal = e.kind == "heal", absorbed = e.blocked>0 && e.damage == 0;
                label.EnableInClassList("heal",heal);
                label.EnableInClassList("absorbed",!heal && absorbed);
                label.style.opacity = Clamp01(1-t*t);
                label.text = heal ? "+"+e.amount : absorbed ? T("Щит","Shield") : "−"+e.damage;
            }
            for (; n<hud.Numbers.Count; ++n) HudVisible(hud.Numbers[n],false);
        }

        void Overview()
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
            HudVisible(hud["people"],!teams);
            HudVisible(hud["red-team"],teams);
            var survivors = hud.Text("survivors");
            survivors.EnableInClassList("blue",teams);
            survivors.text = teams ? T("Синие ","Blue ")+blue : alive+" / "+frame.players.Length;
            hud.Text("red-team").text = red+T(" Красные"," Red");
            hud["zone-icon"].EnableInClassList("shrinking",frame.time>=90);
            hud.Text("zone-time").text = frame.time<90 ? T("До сужения ", "Shrinks in ")+Timer(90-frame.time)
                : T("Круг сужается","Shrinking");
            hud.Text("kills").text = Me.kills.ToString();
            var watching = hud.Text("watching");
            HudVisible(watching,!Me.alive);
            if (!Me.alive) watching.text = T("Вы выбыли · Наблюдаете за ", "Eliminated · Watching ")+PlayerName(Actor);

            for (int i=0; i<hud.Feed.Count; ++i)
            {
                var row = hud.Feed[i];
                HudVisible(row.box,i<feed.Count);
                if (i >= feed.Count) continue;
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
