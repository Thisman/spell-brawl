#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed class SpellGallery : Gallery
    {
        [SerializeField] WorldView world;
        [SerializeField, Min(.1f)] float orbitDistance;
        Vector3 pivot;
        float pitch;
        SpellDemo demo;
        MatchState frame;
        bool paused;
        float balance;
        float yaw, zoom = 1;
        int tab;
        readonly int[] first = { 0, Cards.UltimateStart, Cards.ItemStart, Cards.All.Length };
        int[] current = { Cards.IndexOf("fireball"), Cards.UltimateStart, Cards.ItemStart };
        protected override void BindView()
        {
            world.Bind(view, Maps.Default);
            pivot = view.transform.position + view.transform.forward * orbitDistance;
            pitch = view.transform.eulerAngles.x * Mathf.Deg2Rad;
            yaw = view.transform.eulerAngles.y * Mathf.Deg2Rad;
            Select(current[tab]);
        }
        void Select(int index)
        {
            ui.Audio.StopPreview();
            if (index < Cards.ItemStart) ui.Audio.PrepareSpell(Cards.All[index].id);
            world.Clear();
            balance = 0;
            paused = false;
            demo = new SpellDemo(index, skin, outfit);
            frame = demo.match.Snapshot();
            current[tab] = index;
        }
        void Next(int n)
        {
            int count = first[tab+1] - first[tab];
            Select(first[tab] + (demo.index - first[tab] + n + count) % count);
        }
        void Update()
        {
            if (Mode != Viewport.Play) return;
            if (GameInput.Down(Key.LeftArrow)) Next(-1);
            if (GameInput.Down(Key.RightArrow)) Next(1);
            if (GameInput.Down(Key.Space)) paused = !paused;
            if (GameInput.Down(Key.R)) Select(demo.index);
            if (GameInput.Holding && OnStage)
                yaw += GameInput.Delta.x * .004f * ui.Settings.Sensitivity;
            zoom = Mathf.Clamp(zoom - StageWheel*.03f*ui.Settings.ScrollSpeed, .68f, 1.65f);
            float dt = paused ? 0 : Mathf.Min(.12f, Time.deltaTime);
            balance += dt;
            while (balance >= Match.Tick)
            {
                balance -= (float)Match.Tick;
                demo.Step();
            }
            if (demo.Steps >= demo.length * 30) Select(demo.index);
            var rotation = Quaternion.Euler(pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0);
            // The slap peaks at 12 m. Frame the whole arc and the anvil's
            // starting height without pulling the camera back on other cards.
            var (lift, distance) = Cards.All[demo.index].id switch
            {
                "slap" => (5f, 22f),
                "anvil" => (.6f, orbitDistance),
                _ => (0f, orbitDistance)
            };
            var eye = pivot + Vector3.up*lift - rotation * Vector3.forward * (distance * zoom);
            frame = demo.match.Snapshot();
            if (demo.index < Cards.ItemStart)
                foreach (var e in frame.events) ui.Audio.PlayCombat(e,"p0",frame.players[0],Cards.All[demo.index].id);
            world.Render(frame, demo.Steps/30f, dt, "p0", "", eye, yaw, pitch, false, Vector3.zero, false);
        }

        // Rebind the catalog only on selection/language changes. Animation ticks
        // move the health bars and timeline without walking the entire grid.
        (VisualElement root, int index, bool english, bool paused) displayed;
        VisualElement panel, actors, progress;

        protected override void Draw(VisualElement root)
        {
            var state = (root,demo.index,english,paused);
            if (displayed != state)
            {
                panel = root.Q("trials");
                actors = root.Q("actors");
                progress = root.Q("progress");
                BindCatalog();
                if (displayed.root != root || displayed.index != demo.index)
                    RevealSelection(panel.Q("tiles")[demo.index-first[tab]]);
                var playback = root.Q("playback");
                ActionButton(playback,"previous","",Icon.ChevronLeft,() => Next(-1));
                ActionButton(playback,"pause",paused ? T("Продолжить","Resume") : T("Пауза","Pause"),null,() => paused = !paused);
                ActionButton(playback,"replay",T("Повторить","Replay"),null,() => Select(demo.index));
                ActionButton(playback,"next","",Icon.ChevronRight,() => Next(1));
                displayed = state;
            }
            progress.style.width = Length.Percent(100 * (float)(demo.Steps / (demo.length * 30)));
            DrawHealth();
        }

        void BindCatalog()
        {
            Text(panel,"title",T("Испытания магии","Spell trials"));
            var tabs = panel.Q("tabs");
            for (int i = 0; i < current.Length; ++i)
            {
                int target = i;
                string text = i == 0 ? T("Заклинания","Spells") : i == 1 ? T("Ульты","Ultimates") : T("Предметы","Items");
                tabs[i].EnableInClassList("primary",i == tab);
                ActionButton(tabs,tabs[i].name,text,null,() =>
                {
                    tab = target;
                    Select(current[tab]);
                });
            }

            var tiles = panel.Q("tiles");
            for (int i = 0; i < tiles.childCount; ++i)
            {
                int index = first[tab] + i;
                var tile = tiles[i];
                bool visible = index < first[tab+1];
                Show(tile,visible);
                tile.EnableInClassList("primary",demo.index == index);
                if (!visible) continue;
                var card = Cards.All[index];
                var button = ActionButton(tiles,tile.name,"",null,() => Select(index));
                button.tooltip = english ? card.nameEn : card.nameRu;
                var icon = button.Q("icon");
                Show(icon,true);
                Picture(icon,Icons.Card(card.id));
            }

            var c = Cards.All[demo.index];
            var preview = panel.Q("preview");
            Show(preview,tab > 0);
            if (tab > 0) Picture(preview.Q("art"),Icons.Card(c.id));
            var details = panel.Q("details");
            Text(details,"card-name",english ? c.nameEn : c.nameRu);
            string value = c.cd.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var cd = c.cd > 0 ? "   /   " + (english ? value : value.Replace('.', ',')) + T(" с", " s") : "";
            Text(details,"cooldown",(english ? c.typeEn : c.typeRu) + cd);
            Text(details,"description",english ? c.descEn : c.descRu);
        }

        void DrawHealth()
        {
            var origin = displayed.root.worldBound.position;
            var visibleArea = actors.worldBound;
            for (int i = 0; i < frame.players.Length; ++i)
            {
                var p = frame.players[i];
                var bar = actors[i];
                var screen = view.WorldToScreenPoint(WorldView.LabelPosition(p));
                Vector2 point = ui.ScreenToUi(screen) + origin;
                bool visible = p.alive && screen.z > 0 && visibleArea.Contains(point);
                Show(bar,visible);
                if (!visible) continue;
                bar.style.left = point.x - actors.worldBound.x;
                bar.style.top = point.y - actors.worldBound.y;
                bar.EnableInClassList("caster",i == 0);
                bar.Q("hp").style.width = Length.Percent(100 * (float)(p.hp / p.maxHp));
                bool showHealth = tab == 2 && i == 0;
                Show(bar.Q("value"),showHealth);
                if (showHealth) Text(bar,"value",Mathf.CeilToInt((float)p.hp) + "/" + p.maxHp);
            }
        }
    }
}
#endif
