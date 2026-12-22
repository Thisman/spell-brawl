#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed class SpellGallery : Gallery
    {
        WorldView world;
        SpellDemo demo;
        MatchState frame;
        bool paused;
        float balance;
        float yaw = -.53f, zoom = 1;
        int tab;
        readonly int[] first = { 0, Cards.UltimateStart, Cards.ItemStart, Cards.All.Length };
        int[] current = { Cards.IndexOf("fireball"), Cards.UltimateStart, Cards.ItemStart };
        protected override void CreateView()
        {
            world = new WorldView(view, Maps.Default);
            Select(current[tab]);
        }
        void Select(int index)
        {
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
            if (MenuActive())return;
            if (GameInput.Down(Key.LeftArrow)) Next(-1);
            if (GameInput.Down(Key.RightArrow)) Next(1);
            if (GameInput.Down(Key.Space)) paused = !paused;
            if (GameInput.Down(Key.R)) Select(demo.index);
            if (GameInput.Holding && GameInput.Position.x > Screen.width * .48f)
                yaw += GameInput.Delta.x * .004f * ui.Settings.Sensitivity;
            zoom = Mathf.Clamp(zoom - GameInput.Wheel*.03f*ui.Settings.ScrollSpeed, .68f, 1.65f);
            float dt = paused ? 0 : Mathf.Min(.12f, Time.deltaTime);
            balance += dt;
            while (balance >= Match.Tick)
            {
                balance -= (float)Match.Tick;
                demo.Step();
            }
            if (demo.Steps >= demo.length * 30) Select(demo.index);
            float pitch = .52f;
            Vector3 eye = new Vector3(0, 1, 0) - Quaternion.Euler(pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0) * Vector3.forward * (14 * zoom);
            var projection = Matrix4x4.Perspective(56, view.aspect, .1f, 330);
            projection.m02 = -.43f;
            view.projectionMatrix = projection;
            frame = demo.match.Snapshot();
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
            var tint = Hex(c.color);
            var preview = panel.Q("preview");
            Show(preview,tab > 0);
            if (tab > 0)
            {
                preview.EnableInClassList("item",tab == 2);
                preview.Q("rim").style.backgroundColor = tint;
                Picture(preview.Q("art"),Icons.Card(c.id));
            }
            progress.style.backgroundColor = tint;
            var details = panel.Q("details");
            details.Q("divider").style.backgroundColor = tint;
            Text(details,"card-name",english ? c.nameEn : c.nameRu);
            string value = c.cd.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var cd = c.cd > 0 ? "   /   " + (english ? value : value.Replace('.', ',')) + T(" с", " s") : "";
            Text(details,"cooldown",(english ? c.typeEn : c.typeRu) + cd).style.color = tint;
            Text(details,"description",english ? c.descEn : c.descRu);
        }

        void DrawHealth()
        {
            float leftLimit = panel.worldBound.xMax - actors.worldBound.xMin + 8;
            for (int i = 0; i < frame.players.Length; ++i)
            {
                var p = frame.players[i];
                var bar = actors[i];
                var screen = view.WorldToScreenPoint(WorldView.LabelPosition(p));
                float x = screen.x / ui.Scale - 31, y = ui.Height - screen.y / ui.Scale - 5;
                bool visible = p.alive && screen.z > 0 && x >= leftLimit && y >= 132 && y <= ui.Height - 117;
                Show(bar,visible);
                if (!visible) continue;
                Fit(bar,new Rect(x,y,62,9));
                bar.EnableInClassList("ally",p.team == 1);
                bar.Q("hp").style.width = Length.Percent(100 * (float)(p.hp / p.maxHp));
                bool showHealth = tab == 2 && p.team == 1;
                Show(bar.Q("value"),showHealth);
                if (showHealth) Text(bar,"value",Mathf.CeilToInt((float)p.hp) + "/" + p.maxHp);
            }
        }
        protected override void ReleaseView() => world?.Dispose();
    }
}
#endif
